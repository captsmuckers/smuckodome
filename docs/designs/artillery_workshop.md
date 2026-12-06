# Artillery workshop: a turn-based artillery mode, free-for-all and team battle (design only)

Written 2026-12-05 after the owner played Worms W.M.D with friends:

> "Let's workshop how to create this game mode with all the mechanics and amount of abilities (maybe considering
> new mechanics added by newer Worms games, but I haven't played anything other than Worms WMD)."

**Owner correction (same day):** move away from the suburban/yard/kids theme. This mode gets its **own adult
setting**, and its arsenal is built on **real-world weapon types** (generic designations, no brand names), plus
absurd, destructive super-weapons of our own.

**Owner feedback, round 2 (2026-12-05):** the names need a proper workshop (section 2, nothing picked); the
mode needs **several very different maps** (5.5); players **name their squad and every unit** before the match,
remembered between matches, no swear filter (4.4). **2-6 players play free-for-all** (last squad standing, one
round, no time limit). **8, 10 and 12 play a two-team battle** with planned team turns (4.2), with a host option to
**fill empty slots with bots**. The earlier tag-team design is dropped.

**Status: design only, nothing built.** This is in the genre of Worms (turn-based team artillery, destructible
terrain, a huge arsenal, rope swinging, crates, wind, water), but it's **our own game**. It has its own name,
setting, characters, specials and look. Nothing here uses Worms names, the worm characters, Worms' signature
weapons (no holy grenade, sheep, banana, donkey, old woman or anything like them), or its art, sound or levels.
Generic real weapons (a bazooka, a frag grenade, an airstrike) belong to every war game. The *specials* are ours.

Sections: 1 research, 2 name and setting, 3 the 2D/3D question, 4 core loop, 5 terrain, 6 movement and utilities,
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
3. **Several people acting in the same turn** (ShellShock's team/all-shot): the base of our FFA pairs (4.1); team battle's planned turns (4.2) take the idea further.
4. **Classes** (Revolution): give each squad member a body that plays differently.
5. **Delay-priced supers** (GunBound): a big weapon pushes your next turn back, instead of the weapon just being rare.
6. **Physics junk** (Revolution, Angry Birds): loose props that tumble and crush, which our grid physics handles cheaply.

---

## 2. Name and setting (workshop: nothing picked yet)

The owner didn't like HOSTILE TAKEOVER or the other first-round names. The setting can change along with the name,
so this section offers a wide list of names first, then 4 setting directions with a shortlist for each. Until one is
picked, the doc says "squad" for a player's side and keeps the first draft's mercenary gags as placeholders
(the "client", the "dental plan"): they get rewritten once a setting is chosen.

### 2.1 Name candidates (15)
"Clash" = an existing, well-known game (or brand) with the same or a confusingly close name. The check was my own
knowledge plus quick web searches. The repo and its releases are public, so do a proper search before release.

| Name | Style | One-line pitch | Clash check |
|---|---|---|---|
| **CRATER** | punchy one-word | Every turn leaves one. | Low: an RPG called *Krater* (2012, different spelling) and a few tiny indies |
| **SALVO** | punchy one-word | Everyone gets one shot a turn: make it count. | Low: a common word, no notable game |
| **DUD** | cheeky one-word | Named after the grenade that didn't go off, and the guy who threw it. | Low |
| **FUBAR** | cheeky one-word | The army's favourite acronym for "everything went wrong", which it will. | Medium: a 2023 TV series of that name; no notable game |
| **BARRAGE** | serious one-word | Shells, a lot of them, from everyone. | Low-medium: a 2019 board game of that name |
| **FIRE MISSION** | dead-serious military | The real radio call for artillery: "Fire mission, over." | Low: no game found |
| **DANGER CLOSE** | dead-serious military | The call for a strike so close it might hit you, which is every turn here. | **Medium-high:** a delisted 2017 Steam game *Danger Close!*, and EA's former studio *Danger Close Games* |
| **COLLATERAL** | dead-serious, dry | The damage is the point. | Low for games (a 2004 film) |
| **BLAST RADIUS** | two-word | Know yours, stand outside it. | Medium: crowded (a 1998 PS1 shooter, a 2025 Steam casual game, mobile games, a card game) |
| **DIRT NAP** | cheeky two-word | Slang for being buried: half the map ends up as graves. | Low: no game found |
| **FRIENDLY FIRE** | cheeky two-word | A free-for-all where there are no friends, only fire. | Medium: generic, used by several small indies |
| **SHELL GAME** | wordplay | Artillery shells plus a con game: everyone's hustling everyone. | Low: no video game found under that exact name |
| **CRATER EXPECTATIONS** | wordplay | A Dickens joke for a game about holes. | Low: no game found |
| **TERMS & DETONATIONS** | wordplay | Read the small print, then blow it up. Fits the mercenary direction. | Low |
| **KABOOMERS** | cheeky wordplay | Old soldiers who never stopped. Fits the veterans direction. | Low |

**Rejected on clashes:** anything with *ShellShock* (ShellShock Live, the same genre), anything with *Scorched*
(Scorched Earth / Scorched 3D, the same genre), *Armed & Dangerous* (LucasArts, 2003), *Overkill* (the Payday
studio), *Shrapnel* (a 2024 shooter), *Incoming* (a 1998 game), *Ground Zero* (Metal Gear), *Last Man Standing*
(a TV sitcom), and anything Worms-derived (worm, wiggle, squirm, any annelid joke).

**My top 3:** **SHELL GAME** (the strongest double meaning; it suits any setting, and best of all direction D),
**DIRT NAP** (short, cheeky, adult) and **FIRE MISSION** (if the owner wants it played straight).

### 2.2 Setting directions

| Direction | The pitch | Tone | Names that fit |
|---|---|---|---|
| **A. Contractors** (the first draft) | Rival private military companies fight over a contract on disputed islands; the client watches from a yacht. | Corporate satire meets war | TERMS & DETONATIONS, COLLATERAL, SHELL GAME, DANGER CLOSE |
| **B. Grunts** | Played straight: a forgotten war over a chain of islands, every squad for itself after the chain of command collapsed. Mud, smoke, radio chatter. Comedy comes from the slapstick, not the writing. | Gritty, dry | FIRE MISSION, BARRAGE, SALVO, CRATER |
| **C. Old Soldiers** | Grumpy veterans from every war in history broke out of the retirement home and are settling old scores with surplus weapons. Zimmer frames, medals, dentures, hearing aids. | Cheeky, adult, very British-sitcom | KABOOMERS, DIRT NAP, DUD, FUBAR |
| **D. Blood Sport** | A shady pay-per-view war show: squads of contestants fight on purpose-built island sets for rich gamblers. A commentator, sponsor-branded crates, odds boards, ring names. | Loud, satirical, adult (The Running Man meets a casino) | SHELL GAME, CRATER EXPECTATIONS, BLAST RADIUS, FRIENDLY FIRE |

**Recommendation: D, Blood Sport, named SHELL GAME.** It fits free-for-all best (every squad is a contestant), it
explains why the maps are so varied (they're TV sets, so a frozen port and an orbital wreck can sit in the same
season), and it gives diegetic hooks for free: the odds board as the standings, a commentator for big moments,
sponsor crates. It's also the closest in spirit to SmuckoDome's casino without going back to the suburb.

### 2.3 How squads and units are named, by direction
Players can rename both (section 4.4). These are the defaults and the generator lists.

| Direction | Squad default | Unit defaults |
|---|---|---|
| A. Contractors | "<Player> Tactical Solutions", "<Player> Risk Partners" | Call signs: Padre, Two-Fingers, Dutch, The Accountant |
| B. Grunts | "<Player>'s Platoon", "3rd Shore Battery" | Rank and surname: Pvt. Kowalski, Cpl. Hendry, Sgt. Okafor |
| C. Old Soldiers | "The <Player> Irregulars", "<Player>'s Old Contemptibles" | Nicknames: Sarge, Major Tom (ret.), Dentures, Mad Arthur |
| D. Blood Sport | "Team <Player>", stage names: "<Player>'s Meat Grinders" | Ring names: The Butcher, Lady Shrapnel, Big Dave, The Intern |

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

## 4. Core loop: free-for-all for small groups, planned team turns for big ones

**Owner decision (2026-12-05):**

| Players | Mode |
|---|---|
| **2-6** | **Free-for-all.** Every player is their own side with their own squad. Last squad standing, one round, no time limit; the rising sea makes sure it ends |
| **8, 10, 12** | **Team battle, two teams.** Each team takes its turn together: everyone picks an action on a shared planning clock, the actions are queued, they play out one after another, then it's the other team's turn |
| **7, 9, 11** | Team battle, with **bots filling the empty slots** (the host's FILL WITH BOTS option, 4.2.7): 7 = 4v4, 9 = 5v5, 11 = 6v6. Without bots: uneven teams with a handicap (4.2.8) |
| **Any count, by choice** | With FILL WITH BOTS on, the host can also pick a team battle for a small group (e.g. 4 friends play 4v4 with 4 bots) |

Both modes have no time limit and one round per match, and end the same way (4.3).

### 4.1 Free-for-all (2-6 players)

| Players | Units each | Units on the field | Turn |
|---|---|---|---|
| 2-3 | 4 | 8-12 | one at a time |
| 4 | 3 | 12 | one at a time |
| 5-6 | 3 | 15-18 | **pairs** (below) |

- **One at a time** (the classic turn) is fine up to 4: you wait 3 turns, about 2 minutes.
- **At 5-6, two players share each turn** (a "pair"), so you still never wait more than 2 turns. Both move, use
  utilities and aim at the same time, each with their own clock. **Firing locks your shot in:** your unit freezes
  holding it, and when both have locked in (or the clock runs out) **both shots go off together**. There's no race to
  shoot first, and two players aiming at each other trade fairly. Pairs are a seeded shuffle each rotation:
  nobody goes first two rotations in a row, and the same pair isn't drawn twice in a row. When 4 or fewer squads
  are left, turns go back to one at a time on their own, so the endgame is the classic spotlight duel. (Scheme:
  "one at a time always".)
- 100 HP a unit (scheme 50-200). Each squad gets a **colour plus a flag pattern** so 6 sides are easy to tell apart.

**The FFA turn, step by step:**
1. **Start (2 s):** the camera flies to the active unit(s), supply drops may fall, the wind changes, the windsock
   swings.
2. **Your time (30 s default; scheme 15-60):** walk, jump, use utilities (most don't end your time), pick a weapon,
   aim, fire (with a pair: lock in).
3. **Retreat (3 s; 5 s after a placed explosive).**
4. **Settle:** the turn waits until everything is at rest and every fuse is spent (capped at 10 s). Damage then
   **pops up over heads all at once**, and the dead drop: a grave marker with the unit's name lands on the spot and
   stays as a bit of terrain until it's blown away. A unit that falls in the sea gets a shark fin circling it.

### 4.2 Team battle (8, 10, 12 players): the planned team turn
Two teams. Teams are made the way other SmuckoDome team modes make them (balanced, the host can swap people in the
pregame, the same teams on a replay).

| Players | Teams | Units each | Units per team |
|---|---|---|---|
| 8 | 4 v 4 | 3 | 12 |
| 10 | 5 v 5 | 2 | 10 |
| 12 | 6 v 6 | 2 | 12 |

Each player uses **one of their own units per team turn** (the next one in their rotation, or any one with Squad
Select). The team turn has three phases.

#### 4.2.1 Planning (a shared 45 s clock; scheme 30-90)
Everyone on the team plans at the same time. **Nothing moves in the real world yet.** Each player gets a **ghost**
of their chosen unit (see-through, in their colour) and plays their action with it, using the normal controls:
- **Movement is recorded, not live.** You walk, jump, rope and jump-pack your ghost as usual. The game records it
  as an **input track** (what you pressed, tick by tick), and your real unit stays put. The track is capped at 8 s
  of movement, then 3 s of retreat after the shot. You can scrub back and re-record.
- **Then you pick a weapon, aim and charge** as usual, and plant a **target marker**: you click where you mean to
  hit. Guns and melee set it from the aim automatically.
- **Lock in** (Enter, or A on a pad) when you're happy. You can unlock and change your plan until the clock ends.

**What you see while planning:**
- Your own ghost, its recorded path as a dotted trail, and the usual short aim dots (no more than in FFA, so the
  skill of aiming stays).
- **Your teammates' plans as they make them:** their ghosts, paths, the first few dots of their arcs, their target
  markers with a **blast ring** the size of the weapon's nominal crater, and their **order number** painted on the
  ghost's helmet. A teammate's ghost goes solid when they lock in.
- **The other team sees none of this.** Plans are sent only to the planning team, until they play out. The enemy
  just sees units standing still, with a radio crackle now and then.

**Actions can depend on each other.** The preview for each order slot is built on the world **as the plan intends it
to be by then**: the planner stamps the nominal crater of every earlier slot's target marker into a preview copy of
the terrain, and simulates your ghost's movement against that. So if Dave (slot 1) plants a marker on the wall, the
wall in your preview (slot 3) has a hole there, and you can plan a shot through it or walk your ghost through the gap.
The real outcome comes later: if Dave misses, your shot hits the wall. That's the comedy, and it keeps aiming a skill.
The preview never shows the exact physics result of anyone's shot (that would be perfect aim assist through
teammates).

#### 4.2.2 Execution order
- **Options:** fixed by player (simple, but nobody gets to set up a combo), simultaneous physics (unreadable with 6
  shots, and the "blow the wall, then shoot through it" combos stop working), or **chosen by the team**.
- **Recommended: the team chooses with order slots, first come first served.** During planning, each player clicks a
  free **order number** (1-6) on their ghost's bar. Unclaimed slots are filled at the end in the order people locked
  in. Swapping is a click on an empty slot. Voice chat does the rest ("I'll go first and open the wall").
- **Playback:** the actions play **one after another**, in slot order, each in full: the unit runs its input track,
  fires, the shot resolves and things settle (capped at 4 s per action; the next one starts at once if nothing is
  moving). The camera follows each action in turn. A 6-player team turn plays out in roughly 30-60 s.
- **Divergence is part of the game:** a recorded track is replayed against the **real** terrain. If slot 1 blows away
  the bridge your path crossed, your unit walks off the edge. If your unit was killed or knocked away by an earlier
  slot, your action is skipped (a dead unit plays nothing; a knocked unit replays its inputs from where it landed,
  which is usually hilarious). A teammate can kill you: friendly fire is on.

#### 4.2.3 The timer, and players who don't lock in
- The planning clock is a big **detonator timer** on each of the team's ghosts. Its beep speeds up for the last 5 s.
- **Everyone locked in early:** execution starts at once.
- **Clock runs out and you aren't locked in:** whatever you have is used. Your recorded path so far plays. If you
  picked a weapon and aimed, it fires at the current aim and charge (no charge = half power), aimed at your marker.
  With no weapon picked, your unit only moves (or holds position).
- **Nothing planned for 2 team turns in a row** (asleep, at the fridge): a bot plans for you until you press
  anything.

#### 4.2.4 Determinism and replay on the server
- Each player's plan goes to the server as a small record: `{unit, slot, input track (compressed per tick), weapon,
  aim, power, fuse, target marker}`. The server checks it (legal unit, weapon owned, track length) and never trusts
  the client's preview.
- **Execution is the server's simulation**, from the turn's start state (positions, HP, grid hash), in slot order,
  with the same fixed-step 2D integrator. Random things (a surplus grenade's fuse, The New Guy's wandering) draw from
  a seed the server picks **after** lock-in, so planning can't game them.
- **Clients replay the same plans** for smooth visuals, as they do with FFA launch events. After each action the
  server sends a small **checkpoint** (unit positions, HP and the terrain events so far), and any client that has
  drifted snaps to it. GDScript floats are 64-bit and the same build runs everywhere, so drift should be rare, but the
  server is the authority.
- **Free bonus: replays.** A match is its seed plus every turn's plans, so a full replay file is tiny. A "watch that
  turn again" button and match replays become cheap (phase 3).
- **Steered weapons** (FPV drone, cruise missile) can't be flown live in a planned turn, so in team battle you draw
  their flight path in planning (up to 3 waypoints).

#### 4.2.5 The waiting team pre-plans
While the other team plans and plays out (about 1.5 minutes), the waiting team can **pre-plan** against the world
as it is now. When their planning clock starts, every pre-plan is re-simulated in the changed world, so the ghost
might now walk into a new crater. It's kept, but drawn in red where it diverges, so you can tweak it rather than
start over. Waiting turns into thinking, and the planning phase usually finishes well before its clock.

#### 4.2.6 Team names
Each player still names their own squad and units (4.4). For the **team's name**, the recommendation is a **vote by
pennant**: every player has a saved **team name suggestion** in their profile (a third plate on their muster board
row). When teams form in the pregame, each team's suggestions hang as pennants on its banner pole on the board, and
everyone clicks the one they want. The most votes wins; a tie is broken at random among the tied names. With no
suggestions, a name is generated. The alternative is a random **captain** who names it: faster, but one person
decides. The vote takes no extra time because it happens during the pregame's existing 30 s.

In battle, the **team name** goes on the big flag in the backdrop. Each player's **squad name** is a small pennant
under it and on their units' tags, so "Dave's Meat Grinders" still exist inside the team.

#### 4.2.7 Filling empty slots with bots (host option, owner request)
- **FILL WITH BOTS** is a host option on the contract board (section 10). When it's on, every empty slot in a team
  battle gets a bot, so the two teams are always even. It covers the odd counts (7 = 4v4, 9 = 5v5, 11 = 6v6) and **small
  groups that want a team battle**: with fill on, the host can pick TEAMS at any player count and a team size from
  3v3 to 6v6 (4 friends = 2 people + 2 bots a side, or 3 + 1 in 4v4).
- **It follows the yard's global "Bots: on/off" setting** (being built by another agent) by default. The board has a
  three-way switch: **FOLLOW YARD** (default) / **ON** / **OFF**, so the host can override it for this game only. The
  same switch decides whether bots take over a disconnected player's units.
- **Bot units get generated names** from the setting's lists (2.3), with a generated squad name ("Hired Gun" style),
  and they never vote on the team name.
- **With bots OFF and an odd count**, the teams play uneven, with a handicap: the smaller team's players take turns
  getting **a second action** each team turn (with a second unit), so both teams queue the same number of actions.

**Bots in the planning phase.** A bot plans like a player, against the planned world (4.2.1), and coordinates
through the same ghosts and markers the humans see:
- It **claims a late slot** by default, so it can see the humans' markers first. If a human wants that slot, the bot
  moves to another one.
- **It complements the plan:** it prefers targets nobody has marked, finishes off a unit a teammate's blast ring will
  leave weak, and takes the shot through a wall a teammate's marker is about to open.
- **It avoids friendly fire:** it rejects any plan whose blast ring covers a teammate's ghost (where the ghost will be
  at that slot) or crosses a teammate's recorded path.
- **It re-plans when a human changes their plan** (until the clock's last 3 s), and it locks in quickly so it never
  holds the team up.

#### 4.2.8 Odd counts: 7, 9, 11
| Option | How it works | Verdict |
|---|---|---|
| **A bot fills the gap** (recommended, default) | FILL WITH BOTS (4.2.7): 7 = 4v4, 9 = 5v5, 11 = 6v6, with a medium bot on the smaller team | Even teams, no special rules, the same code as small-group team battles |
| Uneven teams with a handicap (what happens with bots OFF) | 4 v 3: the smaller team's players take turns getting a second action each team turn | Works, but one person does double work each turn. Fairness is harder to judge |
| FFA up to 7 | 7 players play FFA with pairs; 9 and 11 still need one of the other two | Fine for 7 only |

---

### 4.3 How a match always ends (both modes)
- **There's no clock.** A **tide gauge** (a striped post on the pier, front and centre of the backdrop) has a water
  mark that climbs one notch per **rotation**, with a red band at the sudden death notch. A rotation is: every living
  squad has had a turn (FFA), or both teams have had a turn (team battle).
- **Sudden death starts** after **6 rotations in FFA** (about 12-15 minutes) or **5 in team battle** (each one is
  about 3 minutes). Scheme 3-10.
- **In sudden death the sea rises every turn**, at a rate worked out from the map: it reaches the highest ground in at
  most **4 more rotations**. Every unit also takes 5 damage at the start of each rotation (scheme: off, or everyone
  drops to 1 HP when sudden death starts).
- **So every match ends** within about 10 rotations: once the sea is over the top of the map, ropes have nothing to
  hang on, jump packs run out of fuel and everyone ends up in the water. Skipping turns or digging in doesn't stall
  it, because the tide counts rotations, not shots.
- **Last one standing:** the last squad (FFA) or team with any unit alive wins. If the last units die in the same
  settle, they **share the win** (with a "Mutually Assured Destruction" award).
- **Knocked out:** in FFA, a player whose squad is dead watches with a free camera and can't affect play. In team
  battle, a player with no units left still helps plan (they can see the planning board and talk), but has no action.
  Phase 2 idea: Smuckbucks side bets on the winner for knocked-out FFA players (open question 5).

### 4.4 Naming your squad and your units
**Owner decision:** every player names their **squad and each of their units**. Names are **remembered between
matches** in their profile. There's **no swear filter** (friends only). Anyone who doesn't want to type gets good
defaults and a randomise button.

- **The muster board, in the lobby yard.** A big army roster board next to the vote area: one row per player in the
  lobby. Each row has the player's **squad flag plate**, **4 dog tags** (one per unit; a match uses the first 2-4,
  depending on player count) and a **team-name pennant** (the suggestion used in team battle, 4.2.6). Every name is
  painted on the board itself, so everyone can read everyone's.
  - **Rename:** aim at your own plate, tag or pennant and left click (a world button; only your own row lights up
    for you). A small text field opens on that plate, using the same input as chat, and the letters appear painted
    on the plate as you type. Enter saves, Esc cancels.
  - **RANDOMISE** (a button on your row) rolls a new squad name and new unit names from the setting's lists (2.3).
    Click it until something makes you laugh. A small dice on each tag rerolls just that one.
- **Before the match:** the pregame (fly-over, practice) has a **SQUAD page in the pause menu** with the same
  fields and RANDOMISE, for anyone who joined late or changes their mind on the way in. Names lock when the match
  starts.
- **Saved in your profile:** the names are stored in your local settings next to your player name and looks, and sent
  to the server when you join. Name your squad once and it's yours every match until you change it.
- **Defaults:** a new player gets a generated squad name built from their player name ("Team Smucko") and unit
  names from the setting's list, seeded by their player name, so they stay the same until changed. Bots get generated
  names from the same lists.
- **Limits** (the server checks them): squad and team names up to 24 characters, unit names up to 12 (they have to
  fit a name tag), printable characters only (emoji the font can't show are dropped), spaces trimmed. Duplicates are
  allowed, because colour and flag pattern tell squads apart.
- **Where the names show:** the squad (or team) name on its flag in the backdrop and on the muster board. Unit names
  on the tags above heads (with the HP number) and on grave markers. The winner's name goes on the victory flag
  raised at the end, and the results lines read "<squad> (<player>)".

### 4.5 Diegetic information (owner rule: no screen text lines)
- **Turn and planning clocks:** a mechanical **detonator timer** clipped to each active unit (or ghost): its dial
  counts down and its beep speeds up for the last 5 s. A locked-in unit's timer shows a green lamp.
- **Sudden death countdown:** the tide gauge (4.3).
- **Wind:** a windsock on a pole at the top of the map, flags, drifting smoke, sea spray. No arrows or numbers.
- **HP:** a number above each unit's head, under its name, in the squad's colour.
- **Standings:** each squad's (or team's) **flag on a pole** in the backdrop, with its name painted on the cloth.
  Its height is the share of HP left, so flags sink as units die. A wiped-out side's flag burns.
- **Whose turn:** the active units' name tags glow and a searchlight from the backdrop follows each one.
- **Weapon choice:** the **field locker** (RMB, or Y on a pad): your unit kicks open a weapons case and the weapons
  sit in its foam cut-outs as 3D models, with ammo as rounds or notches. Locked or empty slots are grey. No text list.

### 4.6 Controls (keyboard and mouse; pad in brackets)
- A/D walk (left stick). Space forward jump, Space twice backflip (A).
- **Aim with the mouse:** the angle from your unit to the cursor (right stick). **Hold LMB to charge power, release
  to fire** (RT), matching SmuckoDome's "hold to throw further". The power fill shows as your unit's arm winding
  back or the launcher's glow, plus an arc of a few dots just in front of the muzzle (scheme: no dots, or the full
  arc for a casual night).
- 1-5 sets a fuse, R flips bounce low/high (D-pad). RMB opens the locker (Y). E uses a utility (X).
- Team battle only: Enter locks in (A held on a pad), Backspace scrubs the recorded path back (B held), clicking a
  free order number claims it.
- **Off turn:** pan and zoom the camera freely (mouse edge or drag, the right stick). Pre-plan (team battle). Craft
  (section 8.1).

---

## 5. Terrain and destruction

### 5.1 The approach: a 2D density grid, drawn in 3D
- **The level is a 2D grid** of bytes in the x-y plane: 0.25 m cells. A 4-squad map is about 180 m x 70 m,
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

### 5.4 The generator (procgen fits very well here)
Following `docs/designs/procgen.md`: the host picks a seed, every peer builds the same map from it, and **seed 0
is each map's hand-built classic layout.** The shared generator does the following, and each generated map in 5.5 is
a **theme** for it (materials, stamps, island shapes, hazards, backdrop):
1. **The land:** a 1D height profile (a few octaves of noise) plus 2D noise for caves and overhangs, cut into
   islands with gaps between them. The theme sets the island count, how hilly it is and the cave density. The map
   gets wider with more players (about 140 m for 2-3, up to about 240 m for 12).
2. **Stamps:** hand-made shapes pressed into the grid at good spots (each theme has its own set).
3. **Validate, then place.** Find standable spots (flat-ish surfaces with headroom) and pick spawns spread out: a
   minimum distance between squads, not next to the water, a similar height for everyone, and about the same
   "exposure" for every squad (how many enemies can hit it with a straight shot). That's what fairness means in FFA:
   nobody starts in a better spot. Put mines and drums. Reroll a part if it fails, and fall back to the classic
   layout after N attempts. Scheme option: "place your units", where players take turns dropping their units before
   the first turn. In team battle, a scheme option generates **half the map and mirrors it** (`Seeded.mirror_x`), with one
   team on each side, for a perfectly fair map.

### 5.5 The maps (10)
The owner wants real variety, Mario Kart style: each map is its own place with its own look and its own way of
playing, not one theme with different seeds. They're picked with the existing pregame **MAP VOTE**
(`scripts/map_vote.gd`), with RANDOM. A generated map gets a fresh seed every match.

| # | Map | Look | How it plays | Built |
|---|---|---|---|---|
| 1 | **Volcanic Atoll** | Black rock, jungle, a smoking crater in the middle, a sunny tropical sea | The all-rounder. Medium height, lava-tube caves, 2-4 islands. A **lava vent**: a unit that touches it takes 25 and bounces out. Nothing indestructible except the seabed | **Procgen** (the default theme) |
| 2 | **The Rig** | A rusting oil platform in a grey storm, gas flare burning, waves far below | **Very vertical.** Steel decks are **indestructible**, rusty walkways and stairs aren't. Falls are long and the sea is far down, so knockback kills. The **flare stack** blasts fire sideways every other rotation. A crane arm swings when it's hit. A grappling map | **Hand-built** |
| 3 | **Frozen Port** | An icebreaker stuck in pack ice, container stacks, snow, orange sodium lights | **Slippery ice** everywhere (units slide after landing). **Ice floes** float on the water and tip when units stand on the edge or shots hit them. Containers are tough metal. Freezing water kills | **Procgen** |
| 4 | **Canyon Dam** | A red desert canyon with a concrete dam across it, a dry riverbed below | High ground on the dam, sandstone cliffs with caves, a long dry valley floor. The dam's core is indestructible, but its **spillway** can be blown open: then the valley **floods** (one big map event, the water level jumps). Whoever's down there had better climb | **Hand-built** |
| 5 | **Drowned City** | The tops of sunken office towers poking out of a flooded city at dusk, neon signs flickering | Islands that are **buildings**: floors are horizontal tunnels, windows shatter, the **steel frames are indestructible** so they never collapse completely. Wide gaps between towers, so ropes, jump packs and plates matter | **Procgen** (tower stamps) |
| 6 | **Jungle Temple** | An overgrown stepped temple, vines, waterfalls, mist | **Caves everywhere.** Vines hang from overhangs. **Booby traps:** spike pits, and a **boulder** (a physics prop) that rolls when a blast knocks it loose. A river (water) splits it | **Procgen** |
| 7 | **Scrapyard Island** | Mountains of crushed cars, a magnet crane, oil puddles, gulls | Lots of **fuel drums and cars**: chain explosions. The **magnet crane** swings over each rotation, picks up a random prop (sometimes a unit) and drops it somewhere else (random, so the same for everyone). Soft junk piles collapse easily | **Procgen** |
| 8 | **The Carrier** | A burning aircraft carrier at sea, wrecked jets on deck, the island tower | A flat, **exposed flight deck** (nowhere to hide), a **hangar deck below** (one long tunnel with lifts), and the **island tower** (the high ground). The hull's bottom is indestructible. Wrecked jets are fuel bombs | **Hand-built** |
| 9 | **Alpine Pass** | Snowy cliffs, a ski lodge, a cable car, pine trees | Tall cliffs and narrow ledges. **Avalanches:** a big blast high on the mountain sends snow sliding down, which **fills craters and buries units** (they take damage and are stuck until dug out or the snow is blasted). The cable car moves along its line each turn: a moving platform | **Procgen** |
| 10 | **Orbital Wreck** (the wild card) | A broken space station over the Earth, sun glare, stars | **Low gravity** (40%) for everything: huge jumps, long lobs. **No wind.** The kill plane is falling off the bottom into the atmosphere (units burn up). Floating debris chunks drift slowly. The "Rainbow Road" of the list | **Hand-built** |

**Hand-built vs generated:** the four set-piece maps with scripted events or special physics (The Rig, Canyon Dam,
The Carrier, Orbital Wreck) are **hand-built**, with fixed layouts and 12+ spawn spots that are picked to suit the
player count. The other six are **themes on the generator**, each with its own hand-built seed 0.

**MVP maps (3, plus 1 if there's time):** **Volcanic Atoll** (the generator's base theme), **Drowned City** (a
second theme, mostly new stamps and backdrop: proves the theme system and looks completely different), **The Rig**
(hand-built, very vertical, introduces indestructible steel). If there's time, **Scrapyard Island** (cheap: the
same generator with junk stamps and lots of drums; the crane can wait).

---

## 6. Movement and utilities

Starter items are in every squad's locker at the start; crate items only come from supply drops. Counts are
defaults.

| Ours | Mechanic | Gag | Tag |
|---|---|---|---|
| Walk, forward jump, backflip | Step up 0.4 m, slide on steep slopes, fall damage over 4 m | Backflips are combat rolls; units land in a cool pose, mostly | built in |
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
| **Dig In** (freeze) | Your whole squad can't be hurt until your next turn, but you skip this one | Everyone in a foxhole with helmets over their faces | crate |
| **Hold Position** (skip turn) | End your turn | Someone lights a cigarette | starter (inf) |
| **White Flag** (surrender) | Your squad gives up and is out | A white flag, then a resignation letter | starter |

---

## 7. The arsenal (68 items)

Tags: **S** = starter (in every locker from turn 1, possibly locked for the first N turns), **C** = crate only,
**R** = super-rare (low crate odds, usually one per match). Real weapon types use generic, descriptive names. Damage
is the maximum at the centre of the blast; radii are in metres. All numbers are first guesses for the bots' tuning labs.

### 7.1 Launched (wind, charge power)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Rocket Launcher** | Backblast warning ignored, as always | The bread-and-butter launched shot: wind, 45 dmg, 2.5 m. Its **backblast** shoves anyone 2 m behind you (watch your own squad) | S |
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
| **Sidearm** | The boss's gold-plated one | 6 shots, 8 dmg each; aim between shots | C |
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
| **Golden Parachute** | Everyone has a price | Pay off one enemy unit with 50 HP or less: it **switches to your squad** | R |
| **Arbitration** | Lawyers settle it | Every squad's total HP is evened out across all squads still alive | R |
| **Shark Bait** | The client's yacht keeps pets | 3 sharks leap from the sea and drag in anyone standing within 3 m of the water | R |

---

## 8. Crafting, vehicles, buildings, mounted guns

### 8.1 Crafting: yes, small, in phase 2
The off-turn engagement is worth it for 12-player matches. **Our version: the Armourer's Bench.** Supply drops
sometimes hold **salvage** (a battery, thermite, a spring, scrap, a scope). Off turn, your camera can go to **your
squad's armoury tent**, a small 3D room beside the map, where you click world buttons on the bench to combine a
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
A squad's units can get roles (your avatar is always the leader):

| Role | Like | What's different |
|---|---|---|
| Leader (you) | Soldier | Normal |
| Recon | Scout | Small, fast, jumps far, takes 20% more knockback |
| Gunner | Heavy | Slow, barely moved by knockback, his melee hits twice as far |
| Medic | Scientist | While the Medic is alive the squad heals 5 HP a turn; weak in a fight |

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
theme, mirrored map. Mode switches: **MODE** (AUTO = FFA up to 6, teams from 7 / FFA / TEAMS), **TEAM SIZE** (AUTO,
3v3-6v6) and **FILL WITH BOTS** (FOLLOW YARD / ON / OFF, 4.2.7). The vote-card default and the pregame MAP VOTE row work as for other modes.

| Scheme | What it is | From |
|---|---|---|
| **Standard Contract** (default) | Everything as above | the W.M.D default |
| **Rockets & Frags** | Only the Rocket Launcher, Frag Grenade, Entrenching Shovel and Steel Plate; units can't walk | BnG |
| **Scavenger** | Start with only the Grappling Hook and the Rifle Butt; the map is indestructible; lots of supply drops | Shopper |
| **Fortress** | Each squad gets its own island and a concrete bunker; no crossing (a player-only wall over the sea) | Forts |
| **Blitz** | 10-second turns, 60 HP, the tide comes after 3 rotations | Elite and the "very short turn" schemes |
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
- **FFA pairs:** a bot locks in like a player. In FFA bots never team up; each picks targets on its own (with a
  small preference for whoever is leading, as people do).
- **Team battle:** bots plan against the planned world and coordinate through the ghosts and markers (4.2.7).
- **Labs:** a sweep of bots vs bots on 50 seeds checks match length, that someone always wins, and that no seed
  starts a squad under water or boxed in.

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
  like any other event, so it's fair, but the settle logic has to accept blasts from outside the active turn.
- **Terrain:** ordered stamp events, plus the per-turn hash check (section 5.2).
- **FFA pairs:** two active players at once is just two input streams, as in any other SmuckoDome mode. The server
  holds each locked-in shot and launches both on the same tick.
- **Team battle:** plans go only to the planning team; execution is the server's replay with per-action checkpoints
  (4.2.4). Plans are tiny, so it's cheap.
- **Late joiners:** seed + compressed grid + unit states. They join as spectators until the next match.
- **A disconnect:** the squad turns into a bot (its name stays).
- **Bandwidth is tiny:** usually one moving unit and one projectile.
- **Not on the network:** debris, splashes, smoke.

---

## 13. Scope and phasing

**The split: FFA ships first (MVP, 2-6 players), team battle is phase 2.** FFA is the core game everything else
stands on (terrain, units, weapons, bots, the tide). The planned team turn adds the most new systems (ghosts,
recorded input tracks, the planned-world preview, order slots, server replay with checkpoints, planning bots), and it
only matters at 7+ players. Until phase 2 lands, the vote card greys the mode out above 6 players, like other modes
that don't fit the lobby.

### MVP: FFA, fun in about 1-2 weeks of agent work (about 11 agent-days)
- **Terrain:** grid, marching-squares chunks, crater stamps and sync, the hash check; the generator with **two
  themes** (Volcanic Atoll, Drowned City) and **one hand-built map** (The Rig). Scrapyard Island if there's time.
- **Units:** the grid-physics controller (walk, jump, backflip, falls, knockback, drowning), avatars with name tags
  and HP numbers.
- **FFA turns, 2-6 players:** one at a time, and pairs with locked-in volleys at 5-6. Retreat, settling, rotations,
  the tide gauge and sudden death, last squad standing, the shared win.
- **Naming:** the muster board in the lobby yard (squad and unit names, RANDOMISE), the pause-menu SQUAD page, names
  saved in the profile, names on flags, tags and graves.
- **Camera, controls, wind, the sea**, the detonator timer, the flagpole standings, the field locker.
- **Supply drops** (weapon, medkit, utility), land mines, fuel drums.
- **16 weapons:** Rocket Launcher, Homing Missile, Field Mortar, Grenade Launcher, Frag Grenade, Cluster Grenade,
  Concussion Grenade, Satchel Charge, Land Mine, Tracked Demo Charge, Combat Shotgun, SMG, Rifle Butt, Entrenching
  Shovel, Airstrike, plus one special: the **Pocket Nuke** (so there's a big moment in every match).
- **8 utilities:** Grappling Hook, Jump Pack, Parachute, Steel Plate, Helo Insertion, Squad Select, Hold Position,
  White Flag.
- **Bots:** shot search with wind and skill levels, walking, retreat, steel plate and parachute, locking in inside a
  pair.
- **Labs:** crater determinism (same events, same hash on 2 peers), every weapon's damage and knockback table, a
  grappling test, pair building (no back-to-back firsts), the locked-in volley (two players who aim at each other both
  fire), sudden death always ending within 10 rotations on every map, name limits and persistence, 2 / 4 / 6-bot FFA
  matches, the 50-seed sweep per theme.

### Phase 2: team battle plus breadth (about 2-2.5 weeks)
- **Team battle (about 5 agent-days):** two teams. The planning phase with ghosts, recorded input tracks, target
  markers and the planned-world preview. Order slots, sequential execution, the server replay with checkpoints,
  pre-planning while waiting, the lock-in rules and AFK bot takeover. **FILL WITH BOTS** (following the yard's Bots
  setting, with a per-match override), bots that plan and coordinate, the team-name vote by pennant. Labs: a replayed
  team turn matches on 2 peers, a "blow the wall, shoot through" combo, an unlocked player's fallback, 4v4 / 6v6 bot
  matches, a 7-player bot fill.
- About 25 more weapons (the rest of the C tags in 7.1-7.8), fire and poison status.
- The Armourer's Bench (crafting, for off-turn players), mounted guns, classes.
- The schemes on the contract board: Rockets & Frags, Scavenger, Fortress, Blitz.
- Four more maps: Frozen Port, Jungle Temple, Canyon Dam, The Carrier (and Scrapyard's crane if it was skipped).
- Bots use the helo insertion, jump pack and supply drops.
- Knocked-out players' side bets, if the owner wants them.

### Phase 3: about 2 weeks
- The rest of the specials (7.9), the steered weapons (FPV, Cruise Missile, with waypoints in team battle).
- The vehicles (tank, helicopter), cutaway bunkers.
- The last two maps: Alpine Pass (avalanches) and Orbital Wreck (low gravity).
- Dynamic water (a cellular water sim on the grid).
- Match replays and "watch that turn again" (cheap thanks to the planned-turn records), Free Fire (real time), Hook
  Run.
- Grappling bots, the GunBound delay-order option, maybe the "build your own" shell.

---

## 14. Open questions for the owner

1. **Name and setting:** which direction (2.2) and name (2.1)? My pick is Blood Sport, named SHELL GAME, and the
   other shortlists are in the table.
2. **7, 9 and 11 players:** with FILL WITH BOTS on (it follows the yard's Bots setting unless the host overrides it),
   a bot evens the teams. Is that the default you want? And with bots OFF, should odd counts play uneven teams with
   a handicap (one player on the small team gets a second action each turn), or should 7 play as a 7-squad FFA?
3. **Team name:** a pennant vote among the players' saved suggestions (recommended), or a random captain who picks?
4. **FFA at 5-6 players:** two players share a turn and their shots go off together (4.1). OK, or strict one at a
   time (waits of about 3 minutes at 6)?
5. **Knocked-out FFA players:** just watch, or side bets on the winner with Smuckbucks?
6. **Sudden death timing:** the tide starts after 6 rotations in FFA (about 12-15 minutes) and 5 in team battle
   (about 15 minutes). Shorter or longer?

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
