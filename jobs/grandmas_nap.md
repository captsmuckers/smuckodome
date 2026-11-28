---
id: grandmas_nap
name: GRANDMA'S NAP
type: 1 vs All
quick: true
effort: M
status: designed
---
# Grandma's Nap (1 vs All, best of 3)

Inspired by Sneak 'n' Snore (MP1), made asymmetric. Use the idea only and make it our own: a suburban
living room, physics, and blaming your friends.

**The pitch.** One player is Grandma, dozing in her recliner in the middle of the house. Her screen is
**dark while she naps**. She hears creaks, sprinting feet, the cat and things crashing over, and each sound
shows up as a ping with a direction. When she opens her eyes, anyone she sees **moving** gets sent back to bed.
Everyone else is a grandkid: sneak from the bedroom to the kitchen, take a cookie from the jar, and carry it
back to the blanket fort. Freeze whenever Grandma stirs. The raiders win the round when they've snuck enough
cookies; Grandma wins if the clock runs out first.

Being Grandma is a listening game. You read the pings, guess where they are, swivel, and open your eyes at
the right moment. Snorting to fake a stir is a bluff. Being a raider is a nerve game: when do you move,
which route do you take, and who do you slap into the lamp?

Design decisions confirmed with the user (2026-11-28):
- **Grandma is blind while napping** and finds raiders by sound. Everything that does this lives inside
  `games/grandmas_nap/`; see "Client side".
- **With 7+ players the second IT is Grandpa**, in a second recliner at the end of the hallway, with the same
  powers.
- **A caught raider is sent back to bed and tries again.** The cookie goes back to the jar and the raider is
  grounded for 3 s. Grandma wins only on the clock.

Everything below is a starting value. The constants in "Tuning knobs" are what the builder and the labs
adjust.

---

## 1. Grandma (the IT)

### What she can do (controls)
Grandma sits in a recliner the whole round. She can't stand up or walk, and {use} doesn't get her out.

| Input | Action | Rules |
|---|---|---|
| camera (mouse / right stick) | **Turn**: the recliner swivels toward where her camera looks | 90°/s while napping (raiders see her toss and turn, which is a tell she can bluff with), 150°/s while stirring or looking |
| {use} | **Open your eyes** (press again to close early) | A 0.6 s *stir* (telegraph), then up to 2.5 s *looking*, then a cooldown of 1.0 s + 0.8 × seconds looked (max 3.0 s). Short peeks are cheap; long stares are expensive |
| {jump} | **Fake snort** | Looks and sounds exactly like a stir for 0.6 s, but her eyes stay shut. Then a 2.0 s cooldown (no looks, no snorts). Smart raiders learn that a fake buys them 2 s |
| {slap} | **Cane poke** | Reach 2.6 m, ±40° in front of the recliner, 1.5 s cooldown. **Eyes open: the raider is caught.** Eyes shut: knocked over for 1.0 s and drops their cookie |
| {grab}, (move) | nothing | Her movement input is ignored |

States (server, one per IT): `deep` (first 4 s of the round: can't look, can snort) → `nap` → `stir` (0.6 s)
→ `look` (≤ 2.5 s) → `cool` → `nap`. Also `snort` (0.6 s) → `cool` (2.0 s), and `startle` (below).
In the **last 15 s** she gets "restless": every cooldown × 0.6 and the announcement "Grandma is getting
restless...".

### How "seeing" is decided (server)
- **Cone:** horizontal, 70° wide (±35°) around the **recliner's** yaw (not the camera's, because the chair
  lags behind the camera). Range 16 m, which covers the whole house. Height is ignored.
- **Line of sight:** a ray from her eyes (seat + 1.3 m) to the raider's head (+0.7 m) and to their chest
  (+0.1 m), collision mask 1, ignoring Grandma, her recliner and the raider. **The raider is seen if either
  ray is clear.** So anything at least 1.9 m tall and 0.6 m wide hides you: walls, door frames, the
  grandfather clock, bookcases, the fridge, the tall plant, *and other players*. Standing behind your frozen
  cousin is legal.
- **Moving:** horizontal speed > 0.9 m/s, or vertical speed > 2.0 m/s (jumping). The player body wobbles, so
  standing still never reaches 0.9.
- **Caught:** while she's `look`ing, a seen raider who is moving adds to a *spotted* meter (+dt); a still
  raider's meter drains at 2 × dt. At **0.15 s → BUSTED.** Ragdolling counts as moving, so a friend slapping
  you in front of Grandma gets you caught (and the friend gets the blame; see Awards).
- **Physics check:** a player stops from walking speed in about 0.13 s (ACCEL 14) and from sprinting in about
  0.16 s, so the 0.6 s stir is fair warning on the ground. **Mid-jump you can't stop** (AIR_ACCEL 3,
  about 1 s of air time), so jumping is the gamble.

### Startle (noise wakes her up for free)
A **loud** noise (crash, cat hiss) within 14 m of an IT who isn't already stirring or looking **startles**
her: a fast 0.35 s stir, the recliner snaps toward the noise at 300°/s for 0.5 s, then a 1.8 s look. It also
works during her cooldown, and it doesn't start a new one. Startle has its own 6 s cooldown so crashes
can't chain-catch people. Startle is how raiders weaponize noise: shove a friend into the lamp, or throw
the cat down the hallway so she looks *there* while you cross the living room.

### What she can't do
Leave the chair, see while napping, catch anyone who is standing still, see through walls or tall
furniture, look for longer than 2.5 s, turn instantly, reach past 2.6 m with the cane, or open her eyes in
the first 4 s.

### Why it's fun to be Grandma
- **You're a detective.** The pings ("*creak*, Hallway", "*CRASH*, Kitchen") and 3D sound give you a picture
  you have to trust. The cat creaks too, so some pings are red herrings.
- **You decide the timing.** Peek or stare, snort or wait. Every bluff costs you a look.
- **Ambush.** Raiders who cut through the living room pass within cane range. Poked cookies land by your
  chair as bait.
- **Round start:** the screen fades from black to "zzz..." and pings start arriving almost at once.

### Grandpa (7+ players)
`it_ids()[0]` is Grandma (living-room recliner), `it_ids()[1]` is Grandpa (hallway recliner at the east
end, facing west down the hallway). Each has the same powers, their own states and cooldowns, their own
dark screen and their own pings (filtered by distance from *their* chair). A catch by either counts for
both, and they win or lose together. Grandma watches the living-room route and Grandpa watches the hallway
route, so with a big crowd both routes are guarded.

---

## 2. Raiders (the crowd)

### Movement and noise
- Walking is silent **except on creaky boards** (marked darker planks: the hallway and the kitchen floor in
  front of the jar), which creak at walking speed (> 1.2 m/s). They're laid out as a zig-zag with a silent
  path through them, a bit of hopscotch for wobbly bodies.
- **Sprinting** ({sprint}, faster than 6 m/s) makes footsteps every 0.6 s. Fast, but she hears you.
- **Landing** after more than 0.5 s in the air makes a thump. Jumping over creaky boards is no cheaper than
  walking on them, just riskier.
- **Carrying a cookie means no sprint.** The engine already removes sprint while you hold something, and
  you move at 0.7 × speed. The trip home is the scary part.

### Cookies
- **Take one:** hold {grab} within 1.6 m of the cookie jar (kitchen counter) for 0.5 s. A cookie appears in
  front of you and the normal hold-to-grab picks it up. Taking one makes a quiet *clink* that reaches every
  IT. One cookie per pair of hands. The jar never runs out.
- **Deliver:** a cookie that isn't held, lying in the blanket fort (or held by someone standing in it), is
  counted: it disappears, the team gets +1, and `last_toucher` gets the credit (`add_points` + delivered).
  You can also **throw** a cookie into the fort ({slap} throws where you aim) or pass it along the hallway.
  A thrown cookie clatters when it lands.
- **Team score:** one shared count, `cookies / target`, which raiders win by reaching (`end_round(crowd_ids())`).
  Individual credit is only for awards.
- **Eat it:** {use} while holding a cookie eats it. It does nothing for the team; it's a shame award
  ("Ate the Evidence").

### Getting caught
Busted (seen moving, or poked while her eyes are open): big announce `BUSTED! Name → back to bed`, a poof
where they stood, any held cookie disappears (back to the jar), they respawn on a bed in the bedroom and are
knocked for 3.0 s (grounded). Grandma gets credit (+1 catch).

### Sabotage (physics comedy; all built from existing verbs)
- **{slap} a friend while Grandma looks:** they ragdoll, which counts as moving, so they're busted. The
  slapper gets the "Snitch" shame if a busted raider was slapped by them in the last 1.5 s.
- **Slap a cookie out of someone's hands**, or grab the cookie they're carrying. A cookie two people hold is
  a tug of war.
- **Shove someone into a noisy prop** (lamp, plate stack, coat rack, vase): the CRASH startles her toward it.
- **Use the cat:** bumping it makes it hiss (loud, startles). You can pick it up ({grab}, it hisses quietly)
  and throw it, and it hisses loudly where it lands. Throwing it into another room is a distraction; throwing
  it at a rival is just rude.
- **Human shield:** stand behind a frozen friend so Grandma can't see you.

---

## 3. Round flow (60 s; the base class runs countdown and post)

| t | What happens |
|---|---|
| −3…0 | Countdown. Raiders are in the bedroom. ITs are seated; their screen is already dark with "You're GRANDMA. Listen..." Raiders' prompt: "Grandma's asleep. Sneak!" |
| 0 | GO. ITs are in `deep` sleep: no looking for 4 s, snorts allowed. HUD line "Grandma is in a deep sleep (4)" |
| 4–8 | Fast raiders reach the living-room doors (about 6 m) or the hallway; first creaks; Grandma's first look |
| 8–15 | First cookies taken; the jar clink tells Grandma someone is in the kitchen |
| 15–45 | Main loop: Grandma looks about every 4–6 s, raiders move in bursts, first deliveries, first busts, the lamp goes over |
| 45 | "Grandma is getting restless...": cooldowns × 0.6 |
| any | `cookies >= target` → `end_round(crowd_ids())`, "The kids pulled it off!" |
| 60 | Timeout → Grandma wins (`timeout_winners()` returns `it_ids()`), "Grandma slept through... not." |
| +3 | Post, then the next round with a new IT (base class). All 3 rounds are always played |

**Timeout rule.** The kit's 1-vs-All default gives the timeout to the crowd. This game **overrides
`timeout_winners()` to return `it_ids()`**: Grandma's job is to keep the cookies safe, and she does it by
catching people. The builder should say so in the header comment for the maintainer.

**Edge cases:** if every IT has left mid-round → `end_round(crowd_ids())`. If every raider has left → just let
the clock run out (Grandma wins). If a player joins mid-round, they spawn in the bedroom as a raider.

### Numbers for 2–12 players

| Players | ITs | Raiders | Cookie target | Cats | Notes |
|---|---|---|---|---|---|
| 2 | 1 | 1 | 3 | 1 | duel: about 15 s per trip |
| 3 | 1 | 2 | 4 | 1 | |
| 4 | 1 | 3 | 5 | 1 | smoke-test size |
| 5 | 1 | 4 | 6 | 1 | |
| 6 | 1 | 5 | 7 | 1 | |
| 7 | 2 | 5 | 6 | 1 | Grandpa appears |
| 8 | 2 | 6 | 7 | 1 | |
| 9 | 2 | 7 | 8 | 2 | second cat lives in the hallway |
| 10 | 2 | 8 | 9 | 2 | |
| 11 | 2 | 9 | 10 | 2 | |
| 12 | 2 | 10 | 11 | 2 | |

Formula: `target = raiders + (2 if its == 1 else 1)`, at least 3. A single uncaught raider manages about
3 cookies per 60 s; the lab `gn_run` checks this and tunes it. Round time is 60 s at every count (raise to 70
if labs show 10-raider rounds running out of space at the jar).

Note for the orchestrator: with 7–12 players, 3 rounds × 2 ITs = 6 turns, so not everyone gets to be
Grandma. That's a limit of the base class, not something this game changes.

---

## 4. The level: Grandma's house

A single-story house with **no roof** (a dollhouse; the orbit cameras look in from above). Interior walls are
2.6 m high and solid, because they *are* the sightlines. Coordinates in metres; Godot −Z = north. Floor top at
y = 0. Footprint x −11…11, z −8…4. Grass yard all around, with `Build.surround(self, Vector3(0,0,-2),
Vector2(15, 12), 7)` for neighbours outside.

```
 z=-8 +-----------------+-------------------+--------------------+
      | BEDROOM         |   [TV]            |  counter [JAR] ##  |
      |  [FORT]  bed    |  bookcase    clock|  stove  fridge     |
      |   (start)       |                   |   ##creaky##       |
 -5.0 |               door(W)   lane   door(E)                   |
 -3.5 |               ===               ===          table+plates|
      |  bed  wardrobe  |  plant  (GRANDMA) |   chair  chair     |
      |                 |  lamp   recliner  |                    |
      |                 |       sofa        |                    |
 z=+1 +--door-----------+-----arch----------+---door-------------+
      |  HALLWAY   coat rack  ##creaky##  ##creaky##  (GRANDPA)->|
 z=+4 +---------------------------------------------------------+
     x=-11            x=-4                x=4                  x=11
```

### Rooms (AABBs, also used to name pings)

| Room | x | z | Contents |
|---|---|---|---|
| Bedroom (start + fort) | −11…−4 | −8…1 | Blanket fort zone x −10.5…−7.5, z −7.5…−4.5 (blanket = tilted thin boxes, label "BLANKET FORT"). Two `furniture/bedSingle` at (−5.5, −7.0) and (−10.0, −1.0) (respawn spots for busted raiders). Wardrobe `furniture/bookcaseClosedWide` (tall cover) at (−5.0, −1.5) |
| Living room (Grandma) | −4…4 | −8…1 | Recliner at (0, −1.5), facing north at the start. `televisionVintage` on `cabinetTelevision` at (0, −7.5). `rugRectangle` under the chair. Grandfather clock (box 0.7 × 2.2 × 0.5 + label "tick") at (−2.6, −4.2), **cover**. `bookcaseClosedWide` at (2.6, −6.6), **cover**. Tall `pottedPlant` (fit to 1.9 m) at (2.3, −3.0), **cover**. `sideTable` + **lamp** (noisy prop) at (−1.6, −1.2), right next to her. `loungeSofaLong` at (0, 0.2) behind her (low: no cover) |
| Kitchen (jar) | 4…11 | −8…1 | Counter box x 7…11, z −8…−6.8, h 0.95. **Cookie jar** (static: glass cylinder r 0.25 h 0.4, translucent, with a lid, plus decorative cookies) at (9.8, 0.95, −7.2), label "COOKIES". `kitchenStove` (7.5, −7.4), `kitchenFridge` (fit 2.0 m tall) at (10.4, −5.5), **cover**. `table` + 2 `chair` at (7, −2.5); **plate stack** (noisy prop) on the table edge |
| Hallway (long route) | −11…11 | 1…4 | **Coat rack** (noisy prop) at (−3, 3.5). Creaky boards (below). Umbrella stand (`survival/bucket`, noisy, light) at (8, 3.4). Grandpa's recliner at (10, 2.5) facing west (7+ only; otherwise a `sideTable` there) |

### Doors (gaps in the walls)
- Bedroom ↔ Living: wall x = −4, gap z −5.0…−3.5 (1.5 m).
- Living ↔ Kitchen: wall x = 4, gap z −5.0…−3.5 (1.5 m).
- Bedroom ↔ Hallway: wall z = 1, gap x −9.0…−7.5.
- Living ↔ Hallway: **arch** in wall z = 1, gap x −1.0…1.0 (2 m).
- Kitchen ↔ Hallway: wall z = 1, gap x 5.0…6.5 (kept 3.5 m away from Grandpa's cane).
- Outer walls: 2.6 m, tinted see-through (like `WALL_SEE` in Moving Day) so cameras outside can see in.
  They still block line of sight (they're colliders).

### Routes and sightlines
1. **Through the living room (short, about 15 m from fort to jar):** bedroom door → in front of Grandma →
   kitchen door. The crossing lane (z ≈ −4.25) is 2.75 m in front of her chair. Facing north (her start
   facing), her cone covers the middle 3.9 m of the lane. The clock and bookcase are stepping stones for
   cover. This is the fast route and the dangerous one.
2. **The hallway (long, about 26 m):** bedroom south door → hallway east → kitchen south door. Out of her
   sight **except through the arch**: facing south, her cone sees x −2.5…2.5 of the hallway. Creaky boards
   sit right there. With 7+ players, Grandpa looks straight down it.
3. **Mixed:** go one way, come back the other. Throw the cookie through the arch to a friend.

### Creaky boards (static visuals in `build_static`; the same rectangles as constants for the server)
- Hallway, zig-zag tiles 1.0 × 1.0 at z 1.2…3.8, covering x −6…6 at about 50% density, leaving a silent
  path one tile wide that switches sides every 2 m. Tiles are visibly darker planks
  (`DARK_WOOD`, collide false).
- Kitchen: 4 tiles in front of the jar (x 8.5…11, z −6.8…−5.8) with one safe tile.
- The cat creaks on them too.

### Noisy props (server, spawned in `setup_round`, reset every round)

| Prop | Where | Data |
|---|---|---|
| Lamp | (−1.6, 0, −1.2) | `"model": "furniture/lampRoundFloor"`, a tall thin cylinder r 0.18 h 1.6, mass 6, fragility 2, value 80, name "Lamp" |
| Plate stack | kitchen table edge | `"model": "food/plate-dinner"`, 3 stacked cylinders, mass 3, fragility 4, value 40, name "Plates" |
| Coat rack | (−3, 0, 3.5) | `"model": "furniture/coatRackStanding"`, r 0.2 h 1.8, mass 8, top-heavy, name "Coat rack" |
| Vase | bedroom door, on a `sideTable` | `"model": "furniture/plantSmall1"`, mass 2, fragility 5, name "Vase" |
| Umbrella stand | (8, 0, 3.4) | `"model": "survival/bucket"`, mass 3, name "Umbrellas" |
| Cat "Biscuit" (+ "Pickles" at 9+) | home (0, 0, −3.5) (Pickles: (−2, 0, 2.5)) | parts: orange box body 0.5 × 0.3 × 0.25, sphere head, nocol box ears and cylinder tail; mass 4; `"ai": "wander"`, `"home": ...`; name "Biscuit"; bounce 0.3 |

There's no cookie model in `models/food`, so cookies are parts: a cylinder r 0.22 h 0.07 colored
(0.78, 0.55, 0.3) with 3 nocol dark-brown spheres r 0.04 on top, mass 0.5, fragility 0, name "Cookie",
meta `cookie`. Cap: 30 loose cookies (despawn the oldest).

### Camera
`cam_dist = 11.0`, `cam_pitch = -55.0`, `spawn_center` = bedroom (−7.5, 0.5, −2.5). Raiders' cameras look down
over the 2.6 m walls. Grandma's camera while her eyes are open is set low (see Client side), so what she
sees matches the line-of-sight rule. `shot_cam`: `"0,24,12,0,0,-2"`.

---

## 5. Client side (all inside `games/grandmas_nap/game.gd`, no engine change)

The mode node is `World/Mode` on every peer, so the game can define `@rpc` methods the way
`kart_race.gd` (`_c_me`) and `paintball.gd` (`_fx_all`, `_c_state`) do. On a dedicated server
(`Net.dedicated`) skip all visuals.

RPCs (send to the host locally with a direct call, to everyone else with `rpc_id`, following `_fx_all`):
- `_c_state(d)`, to everyone at 10 Hz, unreliable_ordered:
  `{"its": [pid...], "st": ["nap"|"deep"|"stir"|"look"|"cool"|"snort"|"startle"...], "yaw": [float...],
  "seat": [Vector3...], "cookies": n, "target": x, "restless": bool}`.
- `_c_ping(kind, pos, loud, room)`, reliable, **only to the IT who hears it** (filtered by distance per IT).
- `_c_sound(event, pos, size, pitch)`, unreliable, to everyone: `Audio.at` without the visual puff that
  `game.fx` would add.

Client visuals:
1. **Grandma's eyelids** (only on an IT's own machine): a `CanvasLayer` (layer below the HUD so the timer and
   lines stay visible) with a full-screen `ColorRect` (`mouse_filter = IGNORE`!), almost black (0.03, 0.03,
   0.06, 1.0), some floating "z z z", and a **ping ring**: a 180 px circle in the middle of the screen. Each
   ping draws an arrow on the ring at (noise direction from her seat) − (`game.rig.yaw`), sized by loudness,
   with the text "*creak* · Hallway", fading over 2.5 s. A small tick on the ring shows where the recliner
   faces. During `stir` the overlay fades out over the 0.6 s (eyes opening); during `look` it's gone
   except two dark side bands outside her ±35° cone (drawn relative to camera yaw vs recliner yaw); in `cool`
   it fades back in. A `snort` doesn't open the overlay. When she catches someone: a flash of "BUSTED Name!".
2. **Grandma's eye-level camera:** on her own machine during `stir`/`look`/`startle`, set `game.rig.pitch`
   to −6 and `game.rig.dist` to 2.2 (save the values and restore them on close). The rig's spring arm already
   excludes her and her recliner. This makes "what I see" match "what counts" (no seeing over walls).
3. **Vision wedge for everyone:** while an IT is in `look`/`startle`, a translucent yellow floor wedge (5 thin
   `BoxMesh` slices fanned ±35°, 8 m long, y 0.03, unshaded, alpha 0.25) at the IT's seat, rotated to `yaw`.
   During `stir`, the wedge flickers at alpha 0.1 as the warning.
4. **Status label** above each IT's head: "zzz" / "HM?!" (stir and snort, identical) / "EYES OPEN" /
   "...zzz" (cool). Built with `Label3D`, `no_depth_test`, following the IT's player position.

### Prompts (`{use}` `{grab}` `{slap}` `{sprint}` `{jump}` placeholders; client state from `_c_state`)
Raiders, `prompt_for(p)`:
- Any IT stirring or looking: `"=FREEZE! Grandma's looking"` (the `=` replaces the default prompt).
- Grounded (knocked and in the bedroom right after a bust): `"=Grounded! Back to bed..."`.
- Holding a cookie (`net_flags & 1`, and the held entity's `pname == "Cookie"`):
  `"Sneak it to the BLANKET FORT  ·  {slap} throw  ·  {use} eat it"`.
- Within 1.6 m of the jar, empty hands: `"=Hold {grab} to sneak a cookie"`.
- Near a recliner: `"="` (hides the engine's "Hop in").
- Otherwise: `"Sneak to the kitchen. Don't {sprint} near Grandma"` for the first 6 s, then `""`.

Grandma: she's seated, so the engine calls **`drive_prompt_for(p)`** (not `prompt_for`):
- `deep`: `"Deep sleep... (3)   {jump} Snort"`
- `nap`: `"{use} Open your eyes   {jump} Fake snort   {slap} Cane   (turn with the camera)"`
- `stir`/`look`: `"Catch anyone who MOVES   {use} Close your eyes   {slap} Cane"`
- `cool`/after a snort: `"Dozing... (2)   {slap} Cane"`

### HUD (`round_lines()`, the same for everyone)
- `"COOKIES 4 / 7"`
- `"Grandma: zzz"`, or with two ITs `"Grandma: EYES OPEN   Grandpa: zzz"`
- In the last 15 s: `"Grandma is restless!"`

### META
```gdscript
const META := {
	"id": "grandmas_nap",
	"name": "GRANDMA'S NAP",
	"type": "1 vs All",
	"quick": true,
	"players": [2, 12],
	"author": "<builder>",
	"card": {
		"goal": "Kids: sneak cookies from the kitchen to the blanket fort. Grandma: catch them moving before the clock runs out.",
		"how": [
			"Grandma naps blind and hears creaks, sprints and crashes. {use} opens her eyes, {jump} fakes a snort, {slap} pokes with her cane.",
			"Kids: hold {grab} at the jar and carry cookies home. When she stirs, FREEZE. Moving in her sight sends you to bed.",
			"Creaky boards, the cat and anything you knock over wake her. Hide behind tall things. Or your cousin.",
		],
		"tip": "Standing perfectly still in front of Grandma is legal. Being slapped into motion by your cousin is not your fault.",
		"team": "1 vs All",
	},
	"shot_cam": "0,24,12,0,0,-2",
	"labs": ["gn_seat", "gn_catch", "gn_noise", "gn_run", "gn_win", "gn_scale"],
}
```

---

## 6. Audio (existing `audio/` events only)

`Audio.at` only reads `res://audio/<event>/` (see Engine asks), so reuse events with pitch:

| Cue | Event | pitch / size |
|---|---|---|
| Creak | `impact` (plank) | 0.55 / 0.5 |
| Sprint footsteps, landing thump | `impact_light` | 0.7 / 0.4 |
| Jar clink | `impact_light` (plate) | 1.6 / 0.4 |
| Cookie clatter | `impact_light` | 1.3 / 0.5 |
| Crash (noisy prop falls or breaks) | `impact_heavy` | 1.0 / 1.2 (+ the engine's own break sound) |
| Cat hiss | `steam` | 1.9 / 0.8 |
| Grandma stir and fake snort (identical!) | `oof` | 0.5 / 1.0 |
| Eyes open | `hover` | 0.6 / 0.8 |
| Busted | `jingle` + `poof` | 1.0 |
| Cane poke | `slap` | 0.8 |
| Cookie delivered | `grab` | 1.2, plus `Audio.ui("announce")` for everyone |
| Restless (45 s) | `announce_big` | — |

---

## 7. Awards (`extra_results`, kept across all 3 rounds)

| Award | Kind | Dict |
|---|---|---|
| `"Cookie Monster: %s (%d cookies)"` | fame | cookies delivered |
| `"Eagle-Eyed Granny: %s (%d busted)"` | fame | catches while IT |
| `"Hiding in Plain Sight: %s (%d s)"` | fame | seconds in an IT's cone, in sight, standing still, never busted that look |
| `"Cat Wrangler: %s (%d)"` | fame | times you threw the cat and startled an IT |
| `"Sent to Bed: %s (%d times)"` | shame | times busted |
| `"Snitch: %s (%d)"` | shame | friends busted within 1.5 s of your slap |
| `"Ate the Evidence: %s (%d)"` | shame | cookies eaten |
| `"Clumsy: %s (%d crashes)"` | shame | noisy props knocked over (`last_toucher`) |

Call `award(lines, dict, fmt, kind)` for each one that isn't empty.

---

## 8. Bots (`bot_input(pid, t)`; the smoke test is 4 players, all bots)

Keep a per-bot state dict in the mode. Button presses are pulses: set the bit for one tick, then clear it,
because the mode looks for presses (`b & ~prev`).

**Raider bot:**
- Route: a waypoint list picked per bot (`pid % 2`: living room or hallway). Waypoints are door centres:
  `fort → bedroom east door (−4, −4.25) → (0, −4.25) → kitchen west door (4, −4.25) → jar (9.3, −6.3)` or
  `fort → (−8.25, 0.5) → hallway (−8, 2.5) → (5.75, 2.5) → (5.75, 0.5) → jar`. Steer `m` toward the next
  waypoint and switch at 0.8 m.
- At the jar: hold `b |= 2` until holding (`p.grab_target` is a cookie), then follow the route back. At the fort
  centre, release (`b = 0`) so the cookie drops in.
- **Freeze:** if any IT is `stir`/`look`/`startle`, `m = 0`. One bot in four (`pid % 4 == 3`) is *reckless*
  and freezes only half the time, so the smoke test sees busts.
- Sprint (`16`) when not carrying and every IT is in `nap`/`cool`/`deep`, so noise pings happen.
- 5% per second, slap (`4`) a raider within 1.2 m (sabotage happens).
- Stuck guard: if the bot moved less than 0.3 m in 2 s, jump once and skip to the next waypoint.

**Grandma bot (IT):**
- Keep the server-side `_heard[pid]` (last pings with time and position). Aim `a` toward the newest ping
  (or slowly sweep north → east → south → west if there's none).
- In `nap`: if a ping in the last 2 s and the recliner is within 30° of it → press {use} (8). Otherwise every
  4–6 s press {use} anyway; 15% of the time press {jump} (fake snort) instead.
- In `look`: hold about 1.5 s, then press {use} to close.
- Any raider within 2.4 m in front → press {slap} (4).

---

## 9. Labs (`META.labs`; each prints `LAB <name> {...}` and includes `FAIL` when it fails)

Labs run with only the host, so each lab spawns its own bots (the same pattern as `round_mode._spawn_bots`:
`game.spawn("player", ...)` with pids 900+, appended to `_bots`) and **forces the host to be IT** by overriding
`_pick_its()` (call super, then `if Net.lab.begins_with("gn_"): _its = [1]`). Scripted inputs are written to
`game.inputs[pid]` in `round_tick`.

| Lab | Script | Measures / passes when |
|---|---|---|
| `gn_seat` | Host is Grandma. Feed camera aims turning 180° in 1 s, press use, slap, jump, and move input for 8 s | `drift_m` (seat movement) < 0.15; `swivel_degps` ≤ 155; still seated at the end; no eject |
| `gn_catch` | 3 bots in the living room: A walks across the lane in front of her, B stands still in the cone, C walks behind the grandfather clock. Host opens her eyes facing north at t = 1 s | `caught_moving == 1`, `caught_still == 0`, `caught_hidden == 0`; also D slaps B during the look → B busted, D credited `snitch == 1` |
| `gn_noise` | Bot E sprints across the hallway tiles, bot F walks the silent path, bot G is pushed into the lamp | `pings_sprint >= 2`, `pings_silent == 0`, `crash == 1`, `startled == 1`, recliner within 20° of the lamp 0.6 s after the crash |
| `gn_run` | One raider bot, Grandma never looks. Run the living route, then the hallway route, for 60 s each | `trip_s_living`, `trip_s_hallway`, `cookies_60s` (expect about 3–4 on the living route). Use it to tune the target table |
| `gn_win` | Round 1: 3 raider bots, Grandma never looks → raiders reach target before 60 s. Round 2: raiders never move → Grandma wins on timeout | `r1_winner == "crowd"`, `r1_t < 60`, `r2_winner == "it"` |
| `gn_scale` | Spawn 11 bots (12 players) and play one round with bots | `its == 2`, Grandpa recliner spawned, `target == 11`, both ITs got pings, no SCRIPT ERROR, ended in ≤ 63 s |

The smoke test (base class) must also end cleanly with 4 bot players, with at least one cookie delivered and one
bust over the match. Put those counts in `lab_m` for smoke too, if it's cheap.

---

## 10. Implementation notes for the builder (grounded in the current code)

- **Seating Grandma without engine changes:** in `setup_round`, despawn last round's recliners, then for each
  IT: `var v = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, yaw), seat), {"kind": "chair",
  "no_exit": true, "model": "furniture/loungeChair", "color": p.color}); v.freeze_mode =
  RigidBody3D.FREEZE_MODE_KINEMATIC; v.freeze = true; v.enter(p)`. (`vehicle.gd` reads `no_exit` and `model`
  from the spawn data. The player's `seat_in` freezes them and shows them seated. While seated, the engine's
  {slap} calls `vehicle.action()`, a harmless impulse and puff on a frozen body. {jump} is a boost that does
  nothing.) The base `respawn()` unseats them at the next round. Swivel by setting the frozen recliner's
  `global_transform` basis each tick; snapshots carry it to clients.
- **Her aim:** `p.aim_flat` is updated from input `a` even while seated (it's read before the vehicle branch
  in `_server_step`). Read buttons from `game.inputs[pid].b` and keep your own `prev` per pid for presses.
- **Raider speed:** `Vector2(p.linear_velocity.x, p.linear_velocity.z).length()`; carrying is
  `p.grab_target != null`; sprinting is `inputs.b & 16` and the speed check.
- **Line of sight:** `get_world_3d().direct_space_state.intersect_ray(...)` with `exclude = [it_rid,
  recliner_rid, raider_rid]`, `collision_mask = 1`. 2 rays × raiders × ITs every tick is at most 40 rays,
  which is fine. Only do it in `look`/`startle`.
- **Slap blame:** `on_slap(a, b)` → `_slapped_by[b.peer_id] = [a.peer_id, now]`.
- **Noise from props:** `on_prop_jolt(prop, dv)` (dv > 3 → clatter, 0.5 s gap per prop). A crash is
  `on_prop_damaged` with dollars > 0, *or* a noisy prop tipping over (`prop.global_basis.y.dot(UP) < 0.4`,
  once until it's stood back up). Call `super.on_prop_damaged(...)` so the damage tally still works. Cat: hiss
  if a player within 0.8 m moves faster than 2 m/s (1.5 s gap), when grabbed (`grabbers > 0`, quiet), and on
  `on_prop_jolt` dv > 4 (loud: thrown).
- **Cookie take:** spawn the cookie at `p.global_position + p.aim_flat * 0.7 + Vector3.UP * 0.1` while the
  player holds grab; the engine's hold-to-grab picks it up next tick (`_grab_candidate` searches 0.6 m ahead).
  The jar is static (built in `build_static`), so it's never a grab candidate.
- **Grounded:** `respawn(p, bed_spot)` then `p.knock(3.0)`.
- `build_static()` must not use `randf()`. Creaky tiles, walls and decor come from constants. The cat and
  noisy props are spawned by the server in `setup_round` (the cat's `wander` uses randomness server-side,
  which is fine).

---

## 11. Engine asks (nothing is **required**; the whole game fits in `games/grandmas_nap/`)

1. *(nice to have)* **Add-on sounds.** `scripts/audio.gd: load_event()` only reads `res://audio/<event>/`, but
   docs/MINIGAMES.md says games can ship their own `.ogg`. Smallest fix: in `load_event`, if `event`
   contains `/`, read `res://games/<event>/` (for example `Audio.at("grandmas_nap/creak", pos)`). That would
   allow real creak, snore and meow sounds later. Until then, use the reused events in section 6. *(Doc/engine
   mismatch: worth fixing for every add-on.)*
2. *(nice to have)* **A sanctioned camera override.** Grandma's eye-level camera works by writing
   `game.rig.pitch`/`dist` from client-side mode code. If the maintainer prefers a hook: read optional
   `mode.cam_override() -> Dictionary` (`{"dist", "pitch"}`) in `camera_rig.gd:_process`.
3. *(watch)* **Frozen vehicle as a seat.** If a frozen `chair` vehicle misbehaves (chase cam fighting the
   swivel, or the driver prompt), the smallest engine fix is a `"seat_only": true` vehicle flag that skips
   driving and `action()`. Try it the mode-only way first; `gn_seat` catches problems.
4. *(note, no change)* With 7+ players only 6 of them get to be IT over 3 rounds (base class).

---

## 12. Build plan (milestones and acceptance checks)

Scaffold: `tools/new_game.sh grandmas_nap "GRANDMA'S NAP" "1 vs All" "<you>"`. Set `LAB_PORT` to your own
port (7800–7999). Commit after each milestone.

1. **House.** Write `build_static`: floor, walls with door gaps, the arch, decor models, cover pieces, the jar,
   the fort and the creaky tiles. Write `_init` camera values and `round_spawn` (raiders on a grid in the
   bedroom; ITs at their seat).
   *Accept:* a muted screenshot with `--cam=0,24,12,0,0,-2` shows every room and the doors are walkable
   (screenshot from inside: `--cam=-3,1.6,-4.25,4,1.2,-4.25`). The smoke test runs (template rules removed).
2. **Grandma's seat and states.** Recliner vehicle, swivel, `deep/nap/stir/look/cool/snort` with timers,
   `drive_prompt_for`.
   *Accept:* `gn_seat` passes.
3. **Seeing and busting.** Cone, line of sight, spotted meter, bust → bed + knock 3 s, cane poke, slap blame.
   *Accept:* `gn_catch` passes.
4. **Cookies and rounds.** Jar take, cookie props, fort delivery, target table, `timeout_winners` override,
   eat, early win, IT-left edge case.
   *Accept:* `gn_run` reports numbers and `gn_win` passes. Adjust the target table from `gn_run`.
5. **Noise.** Creak tiles, sprint footsteps, landing thumps, jar clink, clatter and crash, the cat, `_heard`
   per IT with distance filter, startle.
   *Accept:* `gn_noise` passes.
6. **Client side.** `_c_state`/`_c_ping`/`_c_sound`, eyelid overlay with the ping ring, eye-level camera,
   vision wedge, status labels, raider prompts, HUD lines.
   *Accept:* muted screenshot runs as Grandma (add a mode-only debug arg such as `--gn-host-it` read from
   `OS.get_cmdline_user_args()` to force the host to be IT outside labs): one at `--shot-delay=3` (dark with
   a ping), one during a look (wedge visible, low camera). Check from a raider's view that the overlay is
   *not* there.
7. **Bots, scale, awards, card.** `bot_input` for both roles, the second IT and recliner, the second cat at
   9+, awards, the card, `level.png`.
   *Accept:* `gn_scale` passes; the smoke test reports ≥ 1 delivery and ≥ 1 bust;
   `LAB_PORT=<port> tools/check_game.sh grandmas_nap` ends with **READY FOR REVIEW**.
8. **Header note** at the top of `game.gd`: what to tune (the knobs below), what's unfinished, and that
   `timeout_winners` is deliberately overridden.

---

## 13. Tuning knobs (constants at the top of game.gd)

```
ROUND_TIME 60.0       DEEP_SLEEP 4.0        STIR 0.6          LOOK_MAX 2.5
COOL_BASE 1.0         COOL_PER_S 0.8        COOL_MAX 3.0      SNORT_COOL 2.0
RESTLESS_AT 15.0      RESTLESS_MULT 0.6     CONE_HALF 35.0    SIGHT_RANGE 16.0
MOVE_SPEED 0.9        MOVE_VY 2.0           SPOT_TIME 0.15    GROUNDED 3.0
SWIVEL_NAP 90.0       SWIVEL_AWAKE 150.0    CANE_REACH 2.6    CANE_ARC 40.0   CANE_CD 1.5
STARTLE_STIR 0.35     STARTLE_LOOK 1.8      STARTLE_CD 6.0    STARTLE_R 14.0
CREAK_SPEED 1.2       SPRINT_NOISE 6.0      HEAR_CREAK 10.0   HEAR_STEP 8.0
JAR_R 1.6             JAR_HOLD 0.5          TARGET_BONUS_1IT 2   TARGET_BONUS_2IT 1
```

## Done means
- `games/grandmas_nap/game.gd` built with the kit (docs/MINIGAMES.md); only `games/grandmas_nap/` changed.
- Every format rule for "1 vs All" in docs/MINIGAMES.md is followed (the deliberate `timeout_winners`
  override is explained in the header); it plays with 2 to 12 players (Grandpa at 7+).
- `bot_input()` makes the bots actually try to play (raiders run routes and freeze; bot Grandma listens and
  looks), so the smoke match is a real test.
- The labs in section 9 are in META.labs and pass.
- `tools/check_game.sh grandmas_nap --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
