# Boss fight: design (not built)

Status: design only, 2026-11-28. Nothing here is built. It's for the user to review.
Format: **Co-op** add-on game, `games/big_rick/` (kit format, docs/MINIGAMES.md). 2-12 players, about 3.5 minutes.

The user's brief: "Racoon King, but not a racoon. Let's make it actually over the top. Like a giant drunken fat
guy or something. We throw food or booze or whatever at it." This is a Mario-Party-style boss minigame: everyone
against one huge enemy.

---

## 1. Three concepts

### A. BIG RICK, the Cookout Kaiju (picked)
Uncle Rick (yes, the dance-charging guest from Bomb Squad) got into the "special" grill sauce and now he's
**30 feet tall**, sunburnt, in a stretched-out KISS THE COOK apron, swaying over the backyard grill. He's hungry,
he's loud, and he thinks you're all hilarious. **You win by feeding him into a food coma.** Throw burgers,
hot dogs and watermelons into his mouth, hose beer into him until he falls on his butt, and finish him off with
the birthday cake. He fights back with spatula swats, burps, stomps and by trying to eat you. If you lose, he goes
to the after-party.
- Why it wins: it's the user's own idea, the verb (THROW FOOD AT THE MOUTH) is obvious in one second, and every
  system it needs already exists (props, splat, charged throws with the arc preview, hoses, carrying heavy things
  together, knockdowns).

### B. HOA PRESIDENT DOLORES, 50 ft
The homeowners' association president, kaiju-sized, with a clipboard the size of a garage door. She stomps the cul-de-sac
handing out citations (paper airplanes that pin you to the ground). **You beat her by breaking the rules where she can
see it:** plant pink flamingos, leave the trash cans out, let the lawn grow. Every violation in her line of sight
makes her angrier, and when the anger bar fills, her head pops.
- Strong satire, but the goal is backwards ("do bad things in front of the boss"), and that's the kind of
  unclear objective that sank Bomb Squad. It would make a good 1 vs All later (one player is Dolores).

### C. SANTA-ZILLA, the inflatable lawn Santa gone rogue
A 12 m inflatable yard Santa broke off his tethers and is hopping down the street flattening mailboxes. **Pop
him**: throw lawn darts, rakes and the neighbor's cactus at the glowing patches; three teams stomp the air pumps
to stop him inflating again. When he's hurt he deflates, sags and flops (good floppy physics comedy).
- It looks great, but it's seasonal, and "throw pointy things at patches" is a thinner verb than feeding a
  drunk giant. Save it for a December event reskin of the same boss framework.

---

## 2. BIG RICK: the full design

### 2.1 The goal, in one line
**"Feed Big Rick until he passes out. Beat the clock or he goes to the after-party."**

His health bar is his **AWAKE** bar. Food in his mouth drains it. When it hits zero he keels over backwards
and snores, and everyone wins.

### 2.2 How a match runs: three courses
The kit's best-of-3 round machine becomes **three courses of one fight**. One AWAKE bar carries across all
three rounds, with notches at 66% and 33%.

| Round | Course | Rick | Clock | Ends early when |
|---|---|---|---|---|
| 1 | **APPETIZERS** | At the grill, mostly standing still. Teaches the core verb. | 60 s | the bar reaches the 66% notch |
| 2 | **MAIN COURSE** | Drunk, walking the yard. The kegs open. | 70 s | the bar reaches the 33% notch |
| 3 | **DESSERT: LAST CALL** | Angry and fast. Cannonballs. The cake finisher. | 75 s | the bar hits 0 (WIN) |

- If a course's clock runs out before its notch, **the leftover carries over**: the next course starts from
  wherever the bar is. Being behind is visible and fair, and nobody replays a course.
- **The only fail condition:** the DESSERT clock runs out while Rick is still awake. Rick "wins" and staggers
  off to the after-party (he walks off the edge of the map, waving).
- **Wipe** (everyone down at once): no round end. Rick does a victory chug (+8% AWAKE, shown as the bar
  refilling) and everyone gets up. It hurts, but nobody stares at a wall.
- Between courses the base class respawns everyone and runs its countdown. The intermission is "Rick goes
  inside for more beer". The banner reads `MAIN COURSE` instead of `ROUND 2`.

**Kit wiring (important):** the base class treats an unknown format as Free-for-all and **ends the match once
anyone has 2 round wins**. So:
- Courses 1 and 2 call `end_round([])` (no winners).
- DESSERT calls `end_round(everyone())` for a win and `end_round([])` for a loss.
- Override `_match_decided()` to `round_n >= ROUNDS`, so all 3 courses are always played.
- Set `round_time` per course in `setup_round()`. The base reads it right after `setup_round`.

### 2.3 How you hurt him

| Source | Where | AWAKE damage (units) | Notes |
|---|---|---|---|
| Burger, hot dog, fries, donut, soda | **in the mouth** | 4 | the bread and butter; 0.5-1 kg, full throw reaches ~11 m high |
| Pie | in the mouth | 5 | also the "splat" prop |
| Watermelon | in the mouth | 10 | 6 kg: shorter, slower throws, the risky lob |
| Anything | body or face, not the mouth | 0.5 | a "boop": a splat fx and he grumbles; he still notices you (aggro) |
| **A friend** | in the mouth | 12 | **the human snack** (see Grab & Snack). He chews, says "BLEGH" and spits them out across the yard |
| Slap his face | only while he's on his butt (TIPPED) | 2 per slap | everyone runs in and slaps; peak physics comedy |
| Beer from a keg hose | in the mouth | 0, but it fills the **WOBBLE** bar | WOBBLE full = he TIPS OVER (6 s stun) |
| The birthday cake | delivered to his lap | the finishing blow | DESSERT only, at 10% AWAKE or less |

- **The mouth is always a little open** (he's always eating), so a mouth hit counts at any time. Hitbox radius:
  1.1 m. **WIDE OPEN windows** (laughing, roaring, tipped over) grow it to 2.0 m and **double** the damage. The
  mouth glows warm yellow (an emissive inner-mouth sphere) during those windows.
- **Mouth height** is the key tuning knob. Hunched over the grill in APPETIZERS it's about 6.5 m. When he laughs,
  it's 5 m. Tipped over, 2 m. The deck by the house is 2.5 m up, the "pro thrower" spot.
- **Soft aim assist** (same idea as Biscuit in Paintball): a thrown food prop whose predicted path passes within
  1.5 m of the mouth gets its velocity nudged toward the mouth, done in the mode's tick right after release. It
  fixes the "throwing 7 m up at a moving target" problem without making it automatic.
- HP scales with the crew: `TOTAL = 30 + 22 * n^0.85` burger-equivalents, n = 2..12 (2p ≈ 70, 4p ≈ 105,
  12p ≈ 230). The `boss_run` / `boss_scale` labs tune it. Target: a decent crew finishes DESSERT with 10-25 s left.

**Ammo supply (food comes from the boss):** Rick is a messy cook. Every 6-8 s he flips 3-6 patties and dogs off
the grill. They arc into the yard, each with a landing ring (and they knock you over 0.4 s if they land on your
head). Two picnic tables, east and west, also restock 6 food each every 10 s (capped). A watermelon cooler
holds 2 melons, refilled each course. Total loose food is capped at `8 + 2n` so the server stays happy.

### 2.4 Attacks and tells
Every attack has **three tells**, in this order:
1. a **sound and voice line** (his voice: a pitched-down "OHHH-HO!" etc.);
2. a **windup pose held for at least 1.0 s** (0.75 s in DESSERT);
3. a **red ground decal** showing exactly where it lands (the same kind of glow as Elevator's lava floor).

The first time each attack shows up in a match, its name shows once as a small callout ("BELLY FLOP!"). Never
again after that, so no popup spam.

**Aggro:** Rick targets whoever did the most damage in the last 8 s (ties: nearest). That's a small "Rick's
mad at: NAME" line on the HUD. Players who boop him (a body hit) or slap his ankle pull aggro to themselves:
that's the **decoy** job, and the blame engine.

#### APPETIZERS (at the grill, turning to face his target)
| Attack | Tell | Effect | Counter |
|---|---|---|---|
| **Spatula Swat** | raises a 3 m spatula over his shoulder (`attack-swing`); a 100° wedge glows in front of the grill for 1.2 s | knock 2.0 s and a launch at 9 m/s: people fly | get out of the wedge, or jump behind the grill |
| **Burp Blast** | inhales: his belly sphere swells 30% and there's a long suck sound, 1.0 s; a 60° cone, 14 m long, glows | pushes everyone in the cone back 10 m/s (no down) **and reverses all food flying in the cone back at you** | don't throw while he inhales |
| **Burger Flip** | grill sizzle, "ORDER UP!" | the ammo supply (above) | catch it |
| **LAUGH** (a window) | any time a player goes down: `emote-yes`, head forward, belly jiggle | mouth WIDE OPEN for 2.5 s, at 5 m | everyone throws |

#### MAIN COURSE (adds walking; he's drunk)
He leaves the grill and staggers around the yard toward his target (walk speed 2.2 m/s, swaying, with a big
hiccup hop every ~6 s that does nothing but look funny).

| Attack | Tell | Effect | Counter |
|---|---|---|---|
| **Stomp** | lifts a foot (`attack-kick-right`, held); a 2.5 m red circle under it at the target, 1.0 s | knock DOWN within 2.5 m, shove 4 m/s out to 5 m, camera shake | step out of the circle |
| **Grab & Snack** | bends down, hand open (`pick-up`); a 1.5 m hand-shadow circle on the nearest cluster, 1.2 s | grabs one player and slowly lifts them to his mouth over 3.5 s. The victim mashes {jump} to wriggle (each press slows the lift). **3 food hits anywhere on his face, or 1 in the mouth, make him drop them.** If they don't: he eats them, chews 2 s (cheeks bulge, muffled voice, see 2.10), spits them out 15-20 m (DOWN, landing inside the fence) and takes the 12-unit "human snack" damage | feed his face, fast |
| **Keg Chug** | he reaches for a keg when none is manned (`holding-both`) | heals 1 unit/s until someone hoses him or boops his face | man the kegs |
| **LAUGH** | as before | as before | as before |

**Kegs and the WOBBLE bar (the booze part):** two beer kegs at the yard's far corners, each with a hose (the
Fire Wars hose tool, refit). **The hose only flows while a teammate works the pump**: hold {use} on the pump
handle and the stream runs. With 3 or fewer players it self-pumps at half pressure. The beer stream hitting his
mouth fills the yellow WOBBLE bar under his AWAKE bar. It decays slowly (3%/s). **WOBBLE full = TIPPED OVER:**
he wobbles, says "whoa whoa whoa", falls on his butt (`sit`, ground shake), and his head is down at 2 m with the
mouth WIDE OPEN for 6 s. Run in, feed him point-blank and slap his face. This is the "needs two" moment.

#### DESSERT: LAST CALL (everything faster, plus)
| Attack | Tell | Effect | Counter |
|---|---|---|---|
| **Belly Flop** | arms out, leans, a 4 x 10 m rectangle glows in front of him, 1.4 s | knock DOWN in the rectangle, big shake. **Then he lies face-down 3 s with his mouth at ground level** (WIDE OPEN): risk and reward | dodge sideways, then punish |
| **Cannonball** (once per course, ~35 s in) | runs to the above-ground pool shouting "CANNONBAAALL!", jumps, a huge shadow | a ring wave of water (0.8 m tall) expands from the pool across the yard; it knocks you down unless you jump it. Then he sits in the pool 5 s (window, mouth at 3 m) | jump the wave |
| **Double Stomp** (7+ players) | both feet, two circles on two targets | as Stomp | |

**THE FINISHER, the cake.** At 10% AWAKE or less he sits down for good ("one... more... bite...") and a huge
birthday cake rolls out on the deck. It weighs `40 + 15 * carriers needed` kg: 2 carriers below 6 players, 3 at
6-9, 4 at 10-12. Carry it the 12 m to his lap. He still burps every 4 s to blow carriers off, so the rest of the
crew should feed him or body-block. Cake within 2 m of his lap means he grabs it, eats it in one bite, and the
win cinematic plays: his eyes roll, he falls back (`die`, slowed down), the ground shakes, giant "Z"s float up,
and a snore loops. **Food in the mouth can still drain the last 10%.** The cake is the stylish way, worth a
fame award, not the only way, so a crew short on time can still win.

### 2.5 Arena: Rick's backyard (44 x 34 m, fenced)
```
 N   [ HOUSE  -----  DECK (2.5 m, stairs both ends, CAKE spawns here) ]
     KEG A (pump)                                         KEG B (pump)
            PICNIC TABLE W     [  GIANT GRILL  ]    PICNIC TABLE E
                                  RICK (APPETIZERS)
                     open lawn: the main throwing floor
       TRAMPOLINE                                     ABOVE-GROUND POOL
     (bounce to 5 m)                                  (cannonball, DESSERT)
 S   [ MELON COOLER ]  --------  fence line + Build.surround houses  --------
```
- **Grill:** 6 x 2.5 m, waist height, a solid collider. It's cover against the Spatula Swat and Rick's anchor in
  APPETIZERS. It smokes the whole fight.
- **Deck:** the high ground for throwing, but it's a dead end when he stomps over in MAIN COURSE.
- **Trampoline** (a bounce static, like Yoga Ball Sumo's trampoline arena): bounce up to ~5 m and throw food
  point-blank into his face. It's the hero play, and the place you get swatted out of the sky.
- **Pool:** decoration and a splash-down spot until DESSERT.
- **Fence wall** all round, plus a mode-side **out-of-bounds respawn** (the Bomb Squad lesson): outside the
  fence, or below y -1.5 for 1.5 s, puts you back on the lawn. Spat-out players are aimed inside the fence.
- Kenney dressing: `suburban/building-type-*` house, `furniture/table` + `furniture/chair` picnic sets,
  `survival/barrel` kegs, `furniture/loungeChair`, `holiday/lights-colored` string lights on the deck,
  `food/*` everywhere.

### 2.6 Co-op roles (nobody assigned, everyone has something)
| Role | What | Comes from |
|---|---|---|
| **Feeder** | the default: grab food, wind up, arc it into his mouth | everyone |
| **Caterer** | fetch food from the tables and the grill flips; toss it to a feeder on the deck (catching exists) | spare hands |
| **Bartender** | hold a keg hose (1 per keg) or work the pump (1 per keg): 4 jobs | MAIN COURSE on |
| **Medic** | slap downed friends awake | whoever's close |
| **Decoy** | boop him or slap his ankle to pull aggro off the MVP | the brave or the bored |
| **Snack rescuer** | feed his face when he grabs someone | whoever's free |
| **Cake crew** | 2-4 carriers plus blockers | the finale |

Scaling: 2 players means smaller HP, self-pumping kegs and a 2-person cake. 12 players means 2 kegs x 2 jobs,
Double Stomp, more grill flips (food cap `8 + 2n`), a 4-person cake, and HP on a curve that grows slower than
the player count. That stops a crowd from trivialising it, and the trampoline and deck crowd up anyway.

### 2.7 Downs and revives
- **Knocked** (swat, burp, a falling patty): the normal `knock()` for 0.4-2 s, then you get up on your own.
- **DOWN** (stomp, belly flop, wave, being spat out): you lie there with a little dizzy-stars ring, for up to
  **10 s** (8 s in DESSERT). You can mash {jump} to shave off 0.5 s per press. **A friend slaps you twice to get
  you up instantly** (slapping already exists; reviving costs nothing new), and they get a Medic tally.
- Downed players still talk (with a woozy voice effect, see 2.10) and still count as targets for LAUGH.
- Nobody is ever eliminated. Worst case, you wait 10 s. A wipe makes him chug (+8%) and everyone stands up.

### 2.8 Co-op or competitive? Pure co-op win, competitive blame
The win and the loss are shared (the brief is "everyone vs one big enemy"). The results screen is where friends
compete. Damage is tracked per player (`round_points` = damage dealt).

**Fame:** Head Chef (most damage), Bartender (most WOBBLE poured), Medic (most slap-revives), Cake Boss (the
cake carrier closest to his mouth at the bite), Pro Feeder (longest mouth hit, over 12 m), Hero Play (a
mouth hit while airborne off the trampoline).

**Shame:** Appetizer (downed the most), Fed to Rick (eaten the most), Fed a Friend to Rick (threw a player
into his mouth: also secretly fame), Rick's Favourite (most time with aggro), Friendly Fire (most food that hit
teammates), Burp Victim (most of your own food burped back at you).

Coins (if the wallet system wants it; the orchestrator owns wallets): a win pays everyone a flat amount plus a
small share by damage. A loss pays a small consolation by damage.

### 2.9 Spectacle
- **Size:** 9 m tall standing, about 5.3 players. The camera pulls out (`cam_dist` ~16, `cam_pitch` lower) so
  you see your character and his head.
- **Body from simple parts:** the Kenney Animated Characters scale up fine. Use `character-male-c` (farmerA:
  tan skin, overalls-ish) placed with `Models.place(..., stretch)` at **1.0 h : 1.6 w**, so he's wide, not just
  tall. Then attach parts to bones with `BoneAttachment3D`, all toon-shaded and inked:
  - a **belly**: a sphere, shirt-coloured, about 1.4 x the torso width, on the spine bone. It swells for Burp and
    jiggles (a spring on its scale) on hits and laughs;
  - the **apron**: a flat box with KISS THE COOK painted on it (`Build.paint`);
  - a **red nose** and **sunburn cheeks** (spheres) that bulge when he chews;
  - the **mouth**: a dark sphere plus a glowing inner sphere (WIDE OPEN windows);
  - the **spatula**: box handle plus a flat box blade, on the right hand bone;
  - a **backwards cap**.
- **Animation:** the kit's clips fit well. `idle` + `walk` (played at 0.6x speed for weight), `attack-swing`
  (Swat), `attack-kick-right` (Stomp foot lift), `pick-up` (Grab), `holding-both` (Chug), `emote-yes` (Laugh),
  `sit` (Tipped, and the finale), `jump` (Cannonball), `die` slowed to 0.4x (passing out), `fall` (Belly Flop).
  On top of that, a **procedural drunk sway**: the root rotates ±4° on two out-of-phase sines, plus the hiccup
  hop.
- **Camera shake:** none exists in the engine yet. Do it game-folder-only: in the mode's client `_process`,
  jitter the active `Camera3D.h_offset` / `v_offset` with a decaying trauma value (stomp 0.35, flop 0.6, cannonball
  0.5, finale 0.8), fading with distance. Keep it short (under 0.4 s) for motion-sick friends. If a "screen shake"
  setting ever lands, respect it.
- **Sound:** reuse pitched events until add-on audio works (see the risks). Stomp = `impact_heavy` at 0.5 pitch.
  Burp = `steam` low. Mouth hit = `splat` + `oof` at low pitch ("MMPH"). Cannonball = `splash` at 0.6 + `boom`.
  Tipped over = `impact_heavy` + `boom`. Snore = `steam` in a slow loop. Wanted as real `.ogg` files: burp, hiccup,
  belly laugh, chew, "BLEGH", snore, sizzle, "ORDER UP", "CANNONBAAALL".

### 2.10 Voice effects (with the voice-effects work that's landing)
1. **Swallowed:** while you're in his mouth (the 2 s chew), your voice is **heavily low-passed and muffled**,
   **and everyone hears it**, wherever they are. Screaming from inside Rick is the clip of the night.
2. **In his hand:** the lift to his mouth makes you **louder for everyone** (proximity ignored) so the panic
   carries.
3. **DOWN:** a slight pitch-down and wobble ("woozy") until you're up.
4. **Finale:** for 3 s after the cake bite, everyone gets a party-horn **reverb** so the victory yell sounds huge.

Each one is a simple per-speaker flag the mode sets on the server ("effect X on speaker Y for T s"). Ask the
voice session to expose that hook; until then the game works fine without it.

### 2.11 The HUD
The kit's HUD lines are text only, so the boss bar is a small **mode-owned CanvasLayer** (built in the game
folder, client side, fed by a synced state dict). The text-line version below is the fallback.
- **Top centre, wide:** `BIG RICK` and a thick orange **AWAKE** bar with notch marks at 66% and 33%. When the bar
  passes a notch, the notch flashes. Course label on the right: `APPETIZERS 1/3`. A refill (chug or wipe) shows as
  a green sliver growing back.
- **Under it, thin and yellow, from MAIN COURSE:** `WOBBLE`. It pulses when nearly full.
- **Small, top left:** `Rick's mad at: {name}`.
- **Bottom right, personal:** `Your damage: 23`.
- **In the world, not the HUD:** a mouth hit plays a crunch and a little burst of crumbs at the mouth. No
  floating numbers (no popup spam). WIDE OPEN = the glowing mouth.

**Prompts (placeholders only):**
- near food: `{grab} Pick up`
- holding food: `Hold {slap} to wind up, aim for his MOUTH`
- next to a downed friend: `{slap} Slap {name} awake`
- yourself downed: `DOWN. Mash {jump}, or wait for a slap`
- in Rick's hand: `Mash {jump} to wriggle!`
- at a keg hose: `{grab} Take the beer hose`
- holding a keg hose: `Hold {slap} to spray`
- at a keg pump: `Hold {use} to pump`
- near the cake: `{grab} Lift the cake (needs friends)`
- in the throwing zone with nothing in hand (first course only): `Grab food from the grill or the tables`

**How-to-play card:**
- goal: "Feed Big Rick until he passes out, before the after-party."
- how:
  - "Grab food with {grab}, hold {slap} to wind up, and throw it in his MOUTH. A glowing mouth = double."
  - "Red on the ground = he's about to hit there. Get out. A friend {slap}s you up if you go down."
  - "Main course: pump the kegs and hose beer in his mouth until he falls over. Dessert: bring him the cake."
- tip: "If he grabs your friend, you could save them. Or you could throw another friend in. It's 12 damage."

### 2.12 Bots (`bot_input`, scripted path)
Bots are crew; Rick is server AI, not a bot. Each bot picks a job every 2 s:
1. If it's inside a red decal: move straight away from the decal centre (they *should* sometimes fail: the
   reaction delay is random, 0.2-0.9 s).
2. If a downed friend is within 8 m: walk over and slap.
3. MAIN COURSE: if a keg job is free and it's the closest bot, take the hose (aim with `a` at the mouth) or hold
   {use} on the pump.
4. Cake out: go carry it.
5. Otherwise feed: nearest food, grab it, walk to 6-9 m from Rick, `p.throw_at(mouth + noise)` with noise of
   0.4-1.5 m (better aim during WIDE OPEN windows).
That's enough for the smoke test to reach every course and both win and loss.

### 2.13 Labs (four)
1. **`boss_mouth`:** a scripted feeder throws 20 burgers with `throw_at` from 5, 8 and 12 m, and 10 from the
   deck. Report the mouth hit rate per range with and without aim assist, and the damage dealt. Pass: 6-9 m with
   assist hits at least 70%, 12 m at least 35%, and the body boop doesn't count as the mouth.
2. **`boss_tells`:** fire each attack (Swat, Burp, Stomp, Grab, Belly Flop, Cannonball wave) at bots standing
   still in the decal, and at bots that start walking out when the tell starts. Pass: every still bot is hit,
   every walker is safe, and nobody outside a decal is hit. Also reports each tell's length.
3. **`boss_snack`:** Rick grabs a bot. Case A: 2 bots feed his face, so he drops it within the lift time. Case B:
   nobody helps, so it's eaten, spat out and lands inside the fence, DOWN. Case C: a bot throws another bot into
   the mouth, for 12 damage and the "Fed a Friend" tally.
4. **`boss_run`** (+ `boss_scale` variants for 2 / 4 / 12 bots): a full 3-course match. Report the time each notch
   was hit, wipes, whether the cake or food finished him, the result, and the food count (it must stay under the
   cap). Pass: no SCRIPT ERROR, results printed, and the 4-bot crew wins in at least 1 of 3 seeds (tune HP until the
   bots win about half the time; humans are better than bots).

### 2.14 Build plan
| Milestone | Builds | Playable as | Lab |
|---|---|---|---|
| **M1: Feed the giant** | the backyard, fence, out-of-bounds respawn; Rick as a **static** scaled, stretched character plus belly/apron/mouth parts; the mouth hitbox, aim assist, food props, the grill flips and table restock; the AWAKE bar (text line first); the 3-course flow (`_match_decided`, per-course `round_time`, banners); win/lose; the card | a target gallery with a timer | `boss_mouth` |
| **M2: He hits back** | Rick's server state machine plus a ~15 Hz state sync to clients (position, yaw, anim, attack, decal); APPETIZERS attacks (Swat, Burp + food reversal, Laugh window); decals; knock/DOWN/slap revives; wipe chug; aggro | APPETIZERS complete | `boss_tells` |
| **M3: Main course** | walking and sway, Stomp, Grab & Snack (attach the player to the hand bone, wriggle, rescue, eat, spit), the human snack; kegs (hose tool refit + pump), WOBBLE, TIPPED OVER + face slaps; Keg Chug | 2 of 3 courses | `boss_snack` |
| **M4: Dessert** | Belly Flop, Cannonball + wave, Double Stomp, the cake finisher and finale; awards and results; bots; `level.png` | the full game | `boss_run`, `boss_scale` |
| **M5: Juice** | the CanvasLayer boss bar, camera shake, procedural jiggle, hiccups, sounds, voice-effect hooks, the snore ending | polished | rerun all |

Ship after M4 for a playtest. M5 can follow the playtest's feedback.

### 2.15 Risks and open questions (each with my recommended answer)
1. **Can people reliably throw 6-7 m up into a mouth?** Charged throws reach about 11 m straight up, so it's
   physically fine, but it's a moving target. **Recommendation:** a generous hitbox (1.1 / 2.0 m), mouth height kept
   at 6.5 m or below outside windows, the deck and trampoline for height, and soft aim assist. The `boss_mouth`
   lab sets the numbers before anything else is built.
2. **How do we sync and animate a 9 m NPC?** A `prop` only plays walk/idle and is a physics body.
   **Recommendation:** Rick is a mode-built `Node3D` on every peer (in `build_static`, no randomness), driven by a
   small state dict the server RPCs at about 15 Hz (pos, yaw, anim, attack id, decal, mouth state), like Grandma's
   Nap's `_fx_all`. His only collider is an `AnimatableBody3D` capsule for the body (plus the grill). Stomps, swats
   and waves are scripted area checks, not physics contacts, so nobody gets jittered by moving limbs.
3. **The round machine ends the match at 2 round wins.** **Recommendation:** courses 1-2 call `end_round([])`,
   and `_match_decided()` is overridden to `round_n >= ROUNDS`, all inside the game folder. Ask the orchestrator to
   make "Co-op" a real format in `round_mode.gd` later (always 3 rounds, a shared result).
4. **Add-on audio:** Grandma's Nap found that `audio.gd` only reads `res://audio/`. **Recommendation:** ship M1-M4
   on pitched existing events, and ask the orchestrator for add-on `.ogg` support (Rick's burp and laugh carry
   half the comedy).
5. **Is it too long?** 3 courses at 60/70/75 s plus countdowns is about 3.7 min, a bit longer than other games.
   **Recommendation:** fine for a "boss" slot, since courses end early at the notch and good crews finish in
   about 2.5 min. Tag it **not** quick. If playtests drag, cut DESSERT's clock to 60 s.
6. **Too many systems (the Bomb Squad trap)?** **Recommendation:** strict layering. APPETIZERS is only "throw
   food at the mouth" plus two attacks. Kegs and WOBBLE arrive in MAIN COURSE with one callout. The cake arrives
   in DESSERT with one callout. The core verb never changes, and the bar always says how you're doing.
7. **Should a player be Rick (1 vs All)?** It would be fun with the voice pitched down. **Recommendation:** not
   now. NPC Rick keeps the tells readable and fair. Revisit as "BIG RICK: GUEST STAR" once the co-op version plays
   well.
8. **Throwing friends into his mouth: too strong or too griefy?** **Recommendation:** keep it. It's 12 damage, the
   victim gets spat 15-20 m and downed, and friends will absolutely farm it. Cap it at one "human snack" per
   player per 15 s so it stays a highlight, not the strategy.
9. **Is the Uncle Rick tie-in confusing now that Bomb Squad is cut?** **Recommendation:** keep the name. It's an
   in-joke for the people who played Bomb Squad and invisible to those who didn't. If the user prefers a fresh
   name, "BIG BARRY" drops in.
10. **Performance with 12 players and lots of food:** **Recommendation:** the loose-food cap `8 + 2n`, the oldest
    uneaten food despawns with a poof, and splatted food despawns after 4 s.
11. **Camera shake without touching core files:** **Recommendation:** use the mode-local `h_offset`/`v_offset`
    jitter as described. If the look-lighting/camera owners object, ask the orchestrator for a tiny `game.shake(amount, pos)`
    hook instead.
12. **The cake path:** what if the cake gets knocked off the deck or into the pool? **Recommendation:** the cake
    is sturdy (no fragility) and respawns on the deck after 8 s in the pool or out of bounds. Food can always
    finish him anyway.

---

## 3. Phone pitch (5 lines)
**BIG RICK.** Uncle Rick is 30 ft tall, drunk, and swaying over the grill.
Everyone throws burgers, hot dogs and watermelons into his mouth until he passes out.
He swats, burps your food back at you, stomps, and grabs people to eat them. Slap your friends awake.
Main course: hose beer in until he falls on his butt. Dessert: carry him the cake. Or throw him a friend.
Three courses, one health bar, one clock. If time runs out, he goes to the after-party.
