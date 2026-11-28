---
id: cookout_line
name: COOKOUT LINE
type: Teams
quick: true
effort: L
status: designed
---
# Cookout Line (Teams, best of 3)

Inspired by: Cake Factory (MP2). Only the idea is borrowed. This version is a suburban backyard cookout: one shared
grill, wobbly taped burger towers, theft, and burnt patties used as ammo.

**Pitch.** RED and BLUE each run a burger station in the same backyard. Your conveyor brings buns and toppings
and raw patties. The patties cook on **one big grill in the middle that both teams share**. Stack burgers on a
tray to match the **order board**, then carry them (or throw them) through your team's **serving window** in the
fence, where the neighbours are waiting. Any burger that goes through your window counts for you, including one
you just stole. Most points when the clock runs out wins the round. Best of 3.

Design decisions (the user chose these; don't re-litigate them):
1. **Stacking = snap + wobbly tape.** Hold an ingredient over a tray and press {use}: it snaps on top and is
   taped to the layer below with some flex. The tower wobbles. A hard hit, a slap or too much lean topples it
   from that layer up.
2. **One shared grill** in the middle of the yard. All patty stealing and shoving happens there.
3. **Ticket strictness: buns exact, middle loose.** The bottom bun must be first and the top bun last. Right
   fillings in the exact order = 2 points; right fillings in the wrong order = 1 point. A raw or burnt patty, or a
   missing or extra item, gets the burger rejected.
4. **Theft is legal.** Any tray at any window scores for the window's team. To make that work, the **order board
   is shared** by both teams (see Orders).

---

## Done means
- `games/cookout_line/game.gd` built with the kit (docs/MINIGAMES.md); only `games/cookout_line/` changed.
- Every format rule for "Teams" in docs/MINIGAMES.md is followed. It plays with 2 to 12 players (1v1 to 6v6).
- `bot_input()` makes the bots actually build and serve burgers, so the smoke match is a real test.
- The labs in "Labs" below are in `META.labs` and pass (at least `cookout_judge` and `cookout_bots`).
- `LAB_PORT=<yours> tools/check_game.sh cookout_line --no-shot` ends with `READY FOR REVIEW`.
- A short note at the top of game.gd: what to tune (the constants table below) and anything unfinished.

---

## 1. Core loop

```
belt ──(bun, cheese, lettuce, tomato, pickle)──────────────► TRAY on your prep table ──► YOUR WINDOW (+1 / +2)
belt ──(raw patty)──► SHARED GRILL ──(5 s: cooked)─────────►   ({use} stacks a layer)      (carry or throw it in)
                            └──(12 s: BURNT, now a throwable puck)
```

1. **Fetch.** Grab ingredients off your conveyor's end pile ({grab}).
2. **Cook.** Raw patties go on the shared grill. Put one down on the grate and let go. After 5 s it's cooked
   (brown). After 7 more it's burnt (black). Anyone can take any patty off the grill.
3. **Stack.** Hold an ingredient over a tray and press {use}. It snaps onto the top of that tray's tower.
4. **Serve.** Get the tray into your window's hatch by carrying, sliding or throwing it. The window judges the
   tower against the open orders the moment the tray's centre enters the hatch.
5. **Wreck theirs.** Slap their tower, knock its top layer off, take patties off the grill before they do, throw
   burnt patties at them, or walk off with their finished tray and serve it yourself.

### 1.1 Ingredients (all physics props, primitive shapes)
`models/food/` has no separate bun or patty pieces, only a whole `burger`. So ingredients are coloured
primitive discs, which suit the physics shapes anyway. Extra visual-only parts use `"nocol": true`.
Every ingredient gets `"fragility": 0.0` (it never shatters), `"adamp": 1.5`, `"friction": 0.9` and
`"bounce": 0.05`, plus the custom data keys `"kind"` and `"h"` (stack height). Custom keys are sent to clients
with the spawn data, so `prompt_for` can read them.

| kind | name (prompt shows it) | physics shape | h (m) | mass | colour / look |
|---|---|---|---|---|---|
| `bun_b` | Bottom bun | cyl r 0.32, h 0.10 | 0.10 | 0.4 | tan (0.86, 0.62, 0.32), lighter cut face on top (nocol thin cyl) |
| `bun_t` | Top bun | cyl r 0.32, h 0.10 + nocol cyl r 0.25 h 0.06 above it | 0.16 | 0.4 | tan dome, a few white nocol sesame boxes |
| `patty` | Raw patty / Patty / BURNT patty | cyl r 0.30, h 0.09 | 0.09 | 0.6 | raw pink (0.95, 0.55, 0.6) → cooked (0.45, 0.26, 0.12) → burnt (0.1, 0.08, 0.07) |
| `cheese` | Cheese | box 0.58 × 0.05 × 0.58, yaw 45° | 0.05 | 0.2 | yellow (1.0, 0.8, 0.15); square on a round bun looks right |
| `lettuce` | Lettuce | cyl r 0.37, h 0.05 | 0.05 | 0.15 | green (0.4, 0.8, 0.25) |
| `tomato` | Tomato | cyl r 0.26, h 0.05 | 0.05 | 0.2 | red (0.9, 0.2, 0.15) |
| `pickle` | Pickles | cyl r 0.22, h 0.05 | 0.05 | 0.15 | dark green (0.3, 0.5, 0.15) |
| `tray` | Tray | box 0.95 × 0.06 × 0.95 + 4 nocol rim boxes (h 0.05) | (0.03 base) | 2.0 | white plate, rim in the home team's colour; data `"team": t` |

Keep everything at least 0.05 m thick, because thinner discs tunnel at throw speeds (7 m/s ≈ 0.12 m per tick).
The tray also gets `"friction": 1.0` and `"lock_tilt": false`. Patty looks change by **swapping the prop**
(see 1.4).

### 1.2 Stacking (snap + wobbly tape)
The mode sets `allow_tape = true`, `tape_flex_deg = 4.0` and `tape_snap_load = 0.0`. The engine's cantilever
check stays off, because stacks have their own topple rule. The mode implements
`on_use_held(p, held) -> bool`, which `player.gd` calls when someone presses {use} while holding something. It
**always returns true**, so nothing ever gets generic-taped in this game.

`on_use_held(p, held)`:
- **held is an ingredient and not stacked:** find the best tray. That is the nearest tray whose stack-top point
  is within 0.75 m of `held` horizontally and between −0.4 m and +1.0 m of it vertically. The tray must also be
  roughly upright (tilt < 50°) and have fewer than 8 layers.
  - Found: call `snap(tray, held, p.peer_id)`.
  - Not found: announce to that player only if it's cheap; otherwise do nothing. The prompt already says
    "get closer to a tray".
- **held is a tray:** do nothing (return true).

`snap(tray, piece, by)` follows the Tape Bridge `place()` precedent (`scripts/modes/tape_bridge.gd:306`):
1. Release every player holding `piece`: `q._release(); q.grab_lock = true`. Without the grab lock, the
   still-held {grab} button would instantly grab the tray.
2. Teleport: `piece.global_transform = Transform3D(tray.global_basis, tray.to_global(Vector3(0, 0.03 + top_h +
   piece.h/2, 0)))`, where `top_h` is the sum of the `h` of the layers already on the tray. Zero its linear and
   angular velocity and its `last_v`.
3. `game.tape(piece, below)`, where `below` = the previous top layer, or the tray itself for the first layer.
   That makes a **chain**, not a star. Each joint flexes 4°, so a tall tower sways more at the top. The engine
   plays the "tape" fx and sound, which is fine as the "thwap" of a layer going down.
4. Bookkeeping: `stacks[tray.eid].append(piece.eid)`, `piece.set_meta("on_tray", tray.eid)`,
   `piece.set_meta("nograb", true)`, `tray.state = stacks[tray.eid].size()` (so clients can show prompts), and
   `piece.state |= 4` (stacked bit, see 1.4).

**Why stacked pieces are `nograb`:** the player's grab candidate is scored on *horizontal* distance plus angle.
That gives every layer of a tower the same score as its tray, so without `nograb` {grab} would pick a random
layer. With it, **grabbing a tower always grabs the tray**, and the whole tower comes with it.

**Swipe (take the top layer off):** {use} with empty hands, within 1.2 m of a tower and facing it (aim within
60°). The mode reads this itself in `round_tick`: `game.inputs[pid].b & 8`, edge-detected, only when
`p.grab_target == null`. MINIGAMES.md sanctions this pattern. Effect: untape the **top** layer, clear its
`nograb`, and fling it toward the swiper (`(to_swiper * 2.5 + UP * 3.0) * mass`), so it lands at their feet ready
to grab. The same move fixes your own mistake or steals the cheese off theirs. It has a 0.5 s cooldown per player.

### 1.3 Topple rule (the physics comedy)
A tower is a list of layers `stacks[tray]`, bottom first. Index 0 is the first layer above the tray. Two things
topple it **from layer k upward**:
- **Jolt.** `on_prop_jolt(prop, dv)` (the engine calls it when dv > 1.2 m/s in one tick):
  - a stacked layer with `dv > JOLT_TOPPLE` (4.0) topples from that layer;
  - the tray with `dv > TRAY_JOLT` (5.0) topples everything.

  A slap gives every prop within 0.75 m about 5 m/s, so **a slap knocks a tower over**. A tray dropped from carry
  height onto grass lands at about 5 m/s and topples too. Setting a tray down on a table, a 0.4 m fall at about
  2.8 m/s, doesn't.
- **Lean.** Each tick, for each layer i, compute its horizontal offset from the tray's up axis. If it's more than
  `LEAN_MAX + 0.02*i` (0.22 m + …) for more than `LEAN_TIME` (0.3 s), topple from i. Fast turns while carrying
  a tall tower, or a tray tipped over, set this off.

`topple(tray, k, by)`:
- For every layer j ≥ k (top first): `game.untape(layer)`, clear `nograb` and `on_tray`, clear the stacked
  bit, and give it a random scatter of `(rand_h * 1.8 + UP * 2.2) * mass`.
- Truncate the list. One `game.fx("poof", …)` and one `Audio.at("impact_light", …)` per topple, not per layer.
- If it was 3 or more layers, announce it: `"BLUE's tower went over! (Name)"`. `by` is the
  `last_toucher` of the jolted prop.
- Credit: if `by` is on the other team, add to `wrecks[by]`; if on the tray's own team (or 0 = physics), add to
  `drops[by]` (Butterfingers).

**Dropped food stays food.** Toppled layers are ordinary loose ingredients: pick them up and stack them again.
There's no dirt penalty, because it's a cookout. Loose ingredients nobody has touched for `LOOSE_LIFE` (25 s),
and that aren't on a belt or the grill, poof away so the prop count stays bounded.

### 1.4 The grill (shared, middle of the yard)
- **Grate zone** (world AABB): x −1.5..1.5, y 0.95..1.30, z −0.7..0.7. That's a 3.0 × 1.4 m grate, enough for
  about 12 patties.
- Each tick, every `patty` inside the zone with `grabbers == 0` and not stacked builds up heat:
  `cook[eid] += dt`. Holding a patty over the grill doesn't cook it. Heat is kept when the patty leaves the grill,
  so a half-cooked patty finishes later.
- **Stage 0 → 1 (cooked)** at `COOK_T` (5.0 s); **1 → 2 (burnt)** at `COOK_T + BURN_T` (5 + 7 = 12 s).
- **The look changes by swapping the prop.** Despawn it, then spawn a new patty at the same transform with the
  new colour and `name`, keeping `cook`, `from` (the team whose belt it came from) and `placed_by`. This is safe
  because only resting, unheld, unstacked patties cook. **Don't pass `"vel"`**, because spawning with `vel` arms
  splat.
- **Cooking cues:** a small `game.fx("steam", pos, 0.35)` every 1.2 s per cooking patty (it sizzles; "steam"
  plays its own sound). At cooked, `Audio.at("click", pos)`. At burnt, `game.fx("fire", pos, 0.4)` and status text
  `BURNT!`.
- **State encoding** (shown to clients through `prop.state`): bits 0-1 = stage (0 raw, 1 cooked, 2 burnt), bit 2
  = stacked. The patty's `"status"` array is
  `["", "", "BURNT!", "", "", "", "BURNT!", ""]`, so only burnt patties carry a floating label. Ingredients that
  aren't patties only use bit 2.
- **Burnt patties are pucks.** The burnt prop is spawned with `"splat": true`. The engine arms it only after
  someone has held it and thrown it (`prop.gd` `_on_splat`). A thrown burnt patty knocks a player down for 0.7 s
  and is gone. A burnt patty on a burger gets it rejected.
- **Round 3 flare-ups:** every 10-14 s (random, server), `game.fx("fire", grill, 1.2)` and announce
  `"FLARE-UP!"`. Every patty on the grate gets `(rand_h * 2.5 + UP * 5.0)` m/s. Patties rain over the yard, and
  whoever's standing there gets them.

### 1.5 Orders (shared board) and the window check
**One order board, shared by both teams.** It holds `N_ORDERS` open orders (3, or 4 with 9+ players). Any window
can fill any order. Filling one removes it for both teams; a new order replaces it 1.5 s later. Because orders
are shared, a stolen tower always fits *someone's* order, which is what makes theft (decision 4) work. It also
makes the board a race.

Orders are labelled A, B, C (D). Each has a name and a **middle** list. Every order is implicitly
`bun_b + middle + bun_t`. Orders are drawn on the server in `setup_round` / `round_tick` from the tier for this
round, and no two open orders are the same:

| Tier | Round | Orders (middle, bottom → top) |
|---|---|---|
| 1 | 1 | PLAIN (patty) · CHEESY (patty, cheese) · GREEN ONE (lettuce, patty) · RED ONE (patty, tomato) |
| 2 | 2 | CLASSIC (lettuce, tomato, patty) · BACKYARD (patty, cheese, pickle) · SALAD DAYS (patty, lettuce, tomato) · PICKLE PARTY (pickle, patty, pickle) |
| 3 | 3 | DOUBLE TROUBLE (patty, cheese, patty) · THE HOA (patty, cheese, lettuce, tomato) · BLOCK PARTY (lettuce, patty, cheese, pickle) · plus tier-2 orders, 1 in 3 |

**Judging** happens when a tray's centre enters a window's hatch volume, whether it's carried, sliding or in the
air:
1. Release anyone holding the tray. Read the tower: `kinds` = `stacks[tray]` mapped to kind, plus the patty
   stages. Drop any listed layer that is no longer within 0.6 m horizontally of the tray (paranoia).
2. Empty tray: ignore it. It just sits on the counter.
3. Any raw patty → **REJECTED: "FOOD POISONING!"**. Any burnt patty → **REJECTED: "BURNT!"**.
4. Otherwise compare against every open order. **Perfect** = `kinds == [bun_b] + middle + [bun_t]` → 2 points.
   **Sloppy** = `kinds[0] == bun_b` and `kinds[-1] == bun_t` and the middle is the same multiset in another
   order → 1 point. Take the best match; on a tie, take the oldest order.
5. No match → **REJECTED: "Nobody ordered that."**
6. **Scored:** `team_pts[window_team] += pts`. Credit `add_points(who, pts)` to `who` = the tray's
   `last_toucher` if they're on the window's team (that's the thrower on an alley-oop). Remove the order. Despawn
   the layers (untape first) and the tray. `game.fx("poof")` and `Audio.at("jingle")` for perfect, `"click"` for
   sloppy. Announce `"RED: CHEESY, perfect! (+2)  Name"` / `"BLUE: CLASSIC, sloppy (+1)"`. If the tray's home team
   isn't the window team, append `"  STOLEN from BLUE!"` and count it in `thefts[who]`.
7. **Rejected:** the neighbours throw it back. Topple the whole tower and fling the layers and the tray back into
   the yard (`+x` for RED's window: `(INTO_YARD * 4 + UP * 3)` m/s, random spread). Everything can be reused
   except the bad patty, which is just loose again. Play `Audio.at("splat")`.
8. A tray is respawned 1.0 s after it's despawned, at its **home** team's prep-table slot. A stolen tray goes
   home, too.

### 1.6 Scoring, timeout and the round winner
- Points: perfect 2, sloppy 1. The HUD shows points and the burger count.
- **No early end.** The round always runs the full `round_time` (70 s).
- `timeout_winners()` (override): the team with more points; if tied, more perfect burgers; if still tied, the
  team that reached the tied score first (track `t_reached[team]` = time of that team's last scoring serve);
  if still tied (e.g. 0-0), `[]` (nobody wins). Return `team_ids(t)`.
- Match: best of 3, from the base class (first team to 2 round wins).

---

## 2. Roles and team sizes

Nothing is assigned. These roles show up on their own:
- **Runner**: belt → prep table, buns and toppings. Always busy.
- **Griller**: guards the shared grill, takes patties off at brown, and defends them from thieves. The most
  contested job in the yard.
- **Stacker**: stands at the prep table and snaps layers on. Reads the board and calls the order.
- **Server**: carries trays to the window. The long carry (no sprint while holding) is when theft happens.
- **Saboteur / thief**: goes over to their station to slap towers, swipe top layers, steal patties off the grill,
  throw burnt pucks, and walk off with a finished tray.

Scaling (`n` = players on that team, from `team_players(t).size()` at `setup_round`):

| | 1v1 | 2v2 | 3v3 | 4v4 | 5v5-6v6 |
|---|---|---|---|---|---|
| Trays per team | 1 | 1 | 2 | 2 | 3 |
| Belt interval `BELT_DT` | 1.9 s | 1.7 s | 1.45 s | 1.2 s | 1.0 s |
| Belt cap (items on belt) | 8 | 9 | 10 | 12 | 14 |
| Open orders | 3 | 3 | 3 | 3 | 4 (9+ players) |

`BELT_DT = clamp(2.15 - 0.25 * n, 1.0, 1.9)`; trays = `clamp(ceil(n / 2.0), 1, 3)`. With uneven teams the
smaller team is still `n`-scaled, so it gets the slower belt but no fewer trays than `ceil`. That's fine, because
the bottleneck is hands, not food.
- **1v1:** one player does it all. It's a tidy solo puzzle with some sabotage on the side. Tier-1 orders are
  small enough to finish one every 18-22 s.
- **6v6:** 12 people around one 3 m grill and two 2.8 m tables. It's chaos by design. The grill is big enough
  that it's crowded, not jammed.

---

## 3. Round flow (70 s)

| t (s) | What happens |
|---|---|
| −3..0 | Countdown (base class). Players respawn at their station. Trays sit on the prep tables, the belts are empty, and **the board already shows its orders**, so teams can plan. |
| 0 | `GO!` Belts start. The first item drops 0.5 s later, then one every `BELT_DT`. The belt's deck is built from the open orders (see 4.2), so the first items are useful. |
| 0-6 | Runners carry the first raw patties to the grill (11 m, about 3 s while carrying). Stackers lay the bottom buns. |
| ~8-11 | The first patties turn brown. The first grill fights start. |
| ~14-20 | The first burgers are served. Orders get refilled. |
| 20-55 | Steady state: steals, toppled towers, the first burnt pucks from forgotten patties, alley-oop serves. Round 3 adds flare-ups. |
| 55 (15 s left) | **LAST CALL!** (`game.announce(…, true)`): the belt interval halves, and the round's HUD line turns into `LAST CALL`. |
| 65-70 | The base timer counts down. Throwing a tray at the window from across the yard becomes a good idea. |
| 70 | Timeout → `timeout_winners()` → `"Round n: RED"` (base) → 3 s post → next round, or results. |

Round 1 / 2 / 3: order tiers 1 / 2 / 3. Pickles only show up on the belt in rounds 2-3, except as a spare. Flare-ups
come only in round 3.

---

## 4. The level

Coordinates in metres: y up, ground at y = 0. RED (team 0) is on −x and BLUE (team 1) on +x, an exact mirror.
For team t, `s = -1 if t == 0 else 1`. Every station position below is given for RED (negative x); build it
with a helper that takes `s` and uses `x = s * |x|` for BLUE.

```
                         z = -10  (back fence)
   ┌──────────────────────────────────────────────────────────────────┐
   │  [KITCHEN HUT]                                     [KITCHEN HUT] │
   │      belt ↓ (x=∓11, z -9 → -3)              belt ↓               │
   │      │                                         │                 │
   │      ▼ end stop (z -2.9)          ORDER BOARD  ▼                 │
   │   ┌───────────┐                  ┌──────────┐ ┌───────────┐      │
   │   │ PREP TABLE│                  │  GRILL   │ │ PREP TABLE│      │
   │   │ x=∓9.5    │                  │ 3.0×1.4  │ │ x=±9.5    │      │
   │   └───────────┘                  │ (0,0,0)  │ └───────────┘      │
   │                                  └──────────┘                    │
 ══╡ RED WINDOW (fence x=-15, z 4.1-5.9)           BLUE WINDOW (x=+15)╞══
   │        RED spawns (x≈-8, z 2..5)     BLUE spawns (x≈+8, z 2..5)  │
   └──────────────────────────────────────────────────────────────────┘
                         z = +10  (front fence; camera side)
```

`build_static()` (deterministic, no randomness, no player data):
- **Ground:** `Build.box(Vector3(32, 1, 22), Vector3(0, -0.5, 0), GRASS)`, plus a patio slab under the grill
  (`Build.box(Vector3(6, 0.04, 4), Vector3(0, 0.02, 0), concrete grey)`).
  `Build.surround(self, Vector3.ZERO, Vector2(16, 11), <seed>)` adds the neighbours' houses.
- **Fences:** `Build.fence_wall` at z = ±10 (30 m long) and at x = ±15, leaving a 1.8 m gap at z 4.1..5.9 for
  each window. A lintel box over each gap (y 2.0..2.4) gets a team-coloured awning box sticking 0.6 m into the
  yard, with `Build.label("RED WINDOW", …)` above it.
- **Window counter** (RED): `Build.box(Vector3(1.0, 1.0, 1.8), Vector3(-14.9, 0.5, 5.0), WOOD)` (top at y 1.0).
  An invisible `Build.collider(Vector3(0.2, 2.4, 1.8), Vector3(-15.6, 1.2, 5.0))` behind it catches thrown trays.
  **Hatch volume** (judging AABB): x −15.4..−14.4, y 1.0..2.1, z 4.1..5.9. Outside the fence, 2-3 neighbours
  wait: `Build.model(self, "characters/character-male-b", Vector3(-16.4, 0, 4.6), Vector3(0, 1.7, 0), 90)`,
  and so on. Pick different characters per side.
- **Conveyor** (RED): the belt is a static `Build.box(Vector3(1.0, 0.9, 6.0), Vector3(-11, 0.45, -6.0), dark
  grey)`, top at 0.9. Side rails: `Build.box(Vector3(0.08, 0.15, 6.0), Vector3(-11 ± 0.54, 0.975, -6.0), …)`.
  An end stop `Build.box(Vector3(1.0, 0.3, 0.1), Vector3(-11, 1.05, -2.95), …)`. Optional light stripes across
  the belt as decoration. At the far end there's the **kitchen hut**:
  `Build.box(Vector3(2.0, 2.2, 1.2), Vector3(-11, 1.1, -9.6), WALL)` with a dark hatch box and
  `Build.label("KITCHEN")`. Items spawn at `(-11, 1.25, -8.6)`.
- **Belt motion (server, `round_tick`)**: for every loose ingredient inside the belt AABB (x −11.5..−10.5, y
  0.85..1.7, z −9.1..−3.0) with `grabbers == 0`, set `lv.z = move_toward(lv.z, BELT_V, 8*dt)` and damp `lv.x`
  toward 0. `BELT_V` = 1.3 m/s. Items pile against the end stop. That end pile, right next to the prep table, is
  what the team grabs from. Optional: instead set `constant_linear_velocity` on the belt's StaticBody in
  `build_static`. It's deterministic, also moves players, and Jolt supports it. Use whichever feels better.
- **Prep table** (RED): `Build.box(Vector3(2.8, 0.9, 1.2), Vector3(-9.5, 0.45, 0.5), WOOD)` (top at 0.9) with
  `Build.model("furniture/table", …)` on top for looks, if it fits. Tray slots: `(-9.5 + (k - 1) * 0.9, 0.95,
  0.5)` for k = 0..trays-1, centred.
- **Grill** (shared, centre): a brick base, `Build.box(Vector3(3.2, 0.85, 1.6), Vector3(0, 0.425, 0), brick
  red)`, and a grate, `Build.box(Vector3(3.0, 0.1, 1.4), Vector3(0, 0.9, 0), near black)` (top at 0.95). Add
  thin nocol bar boxes for the grate look, a chimney box at one end, and decoration only:
  `food/bottle-ketchup` and `food/soda-can` on side shelves (`Build.box(Vector3(0.6, 0.05, 1.0), Vector3(±1.9,
  0.85, 0))`).
- **Order board** (decoration): a sign on two posts behind the grill at `(0, 0, -5)`: board box 4 × 1.6 at y
  2.8 and `Build.label("ORDERS", Vector3(0, 3.9, -5), 72)`. The live orders are in the HUD. Optionally
  (milestone 4) show them on the board too, with a frozen `nograb` prop whose `"status"` = `[orders text]`,
  re-spawned whenever the board changes (a few times a round).
- **Dressing:** `holiday/lights-colored` strung over the yard, `holiday/lantern`, `food/burger` models on the
  window counters (static, decoration), `furniture/table` picnic tables near the front fence, a
  `furniture/trashcan` by each prep table. These are static decoration without colliders, or with simple
  `Build.collider`s if they're in the way.

**Distances that set the pace:** belt end → prep table 2.5 m. Belt end → grill 11 m (about 3 s while carrying at
3.85 m/s). Grill → prep table 9.5 m. Prep table → own window 6 m (1.6 s). **Prep table → enemy window 25 m
(about 6.5 s while carrying, no sprinting with a tray).** That's the theft risk.

**Spawns** (`round_spawn`): team t at `(s * (8 + (i % 2) * 0.8), 1, 2.0 + (i / 2) * 0.9)`.
**Camera** (`_init`): `round_time = 70.0`, `cam_dist = 12.0`, `cam_pitch = -38.0`,
`spawn_center = Vector3(0, 1, 6)`. `shot_cam = "0,19,17,0,0,-1"`; tune it with a screenshot run.

### 4.1 Prop budget
At 12 players: 6 trays + up to 28 on belts + about 12 on the grill + towers (6 × 7) + loose ≈ 100. Hard rule: at
most **90 ingredient props** at once. Past that, the oldest *loose* ones (not on a belt, the grill or a tower)
poof first. A belt that's at its cap doesn't spawn.

### 4.2 The belt deck
Each team has a **deck**, a shuffled list of kinds. The belt drops `deck.pop_back()` every `BELT_DT`. When the
deck is empty, refill it with: for each open order, `bun_b`, `bun_t` and its middle; plus 1 spare (random from
cheese, lettuce, tomato, and pickle in rounds 2-3). Then shuffle. Every belt-spawned item gets meta `from = t`
(that's how theft is counted).

### 4.3 setup_round(n)
Untape and despawn every ingredient, then the trays. Untape before despawning: without `tape_snap_load`, the
engine never cleans up joints of freed bodies. Clear `stacks`, `cook`, the decks and the loose timers. Draw the
board from tier n. Compute the per-team scaling. Spawn the trays at their slots. Reset `team_pts`,
`perfect_n[t]` and `t_reached[t]`.

---

## 5. HUD, prompts, card, audio, awards

### 5.1 HUD (`round_lines()`)
The base already shows `ROUND n of 3` and `RED x BLUE y` (round wins). Add:
```
RED 6 pts (3 burgers)    BLUE 4 pts (2 burgers)
ORDERS (bottom to top):
 A  CHEESY        bun  patty  cheese  bun
 B  GREEN ONE     bun  lettuce  patty  bun
 C  PLAIN         bun  patty  bun
LAST CALL!                                    (only in the last 15 s)
```
A slot that's being refilled shows `B  ...`.

### 5.2 Prompts (`prompt_for(player)`, client side)
The client knows: `p.net_flags & 1` (holding), `p.net_flags >> 8` (the eid of the thing held or about to be
grabbed) → `game.entities[eid]`, with its `data.kind`, `data.team` and `state` (from `net_flags >> 8` on puppet
props: patty stage bits 0-1, stacked bit 2; for trays, the layer count). Trays are found by scanning
`game.entities` for `data.kind == "tray"`, which is cheap enough for 6 trays. All prompts use placeholders.

| Situation | Prompt |
|---|---|
| Holding a raw patty, away from the grill | `Raw! Put it on the GRILL (middle)` |
| Holding a raw patty over the grill | `Let go of {grab} to cook it` |
| Holding a cooked or burnt patty or any other ingredient, a tray top within reach | `{use} Stack it` |
| Holding an ingredient, no tray near | `Bring it to a tray, then {use} to stack` |
| Holding a burnt patty (prepend) | `BURNT: {slap} throw it at someone` |
| Holding a tray with layers | `=Take it to your WINDOW (or throw it in!)   {slap} Throw   let go of {grab} to drop` (the "=" replaces the default "Tape it…" line) |
| Holding an empty tray | `=Put it on a table and stack on it   {slap} Throw` |
| Empty hands, next to a tower | `{use} Knock the top layer off   {slap} Knock the tower over` |

### 5.3 How-to-play card (META.card)
```gdscript
"card": {
	"goal": "Make the burgers on the order board and serve them at your window. Most points when time runs out wins the round. Best of 3.",
	"how": [
		"Grab buns and toppings off your conveyor ({grab}). Raw patties go on the grill in the middle until they're brown, not black.",
		"Hold an ingredient over your tray and press {use} to stack it: bottom bun first, top bun last. {use} empty-handed knocks a tower's top layer off.",
		"Carry the tray (or throw it with {slap}) into your WINDOW. Exact order = 2 points, right stuff in the wrong order = 1.",
	],
	"tip": "Any burger in your window is your burger. Slap their tower, take their patties, throw the burnt ones at their heads.",
	"team": "Teams",
},
```

### 5.4 Audio (existing events only; see engine ask 2)
| Moment | Call |
|---|---|
| Layer snaps | (automatic `tape` fx/sound from `game.tape`) |
| Patty sizzling | `game.fx("steam", pos, 0.35)` every 1.2 s per patty on the grate |
| Patty cooked | `Audio.at("click", pos)` |
| Patty burnt | `game.fx("fire", pos, 0.4)` |
| Tower topples | `game.fx("poof", pos, 0.6)` + `Audio.at("impact_light", pos)` (layers also make their own impact sounds) |
| Perfect serve | `Audio.at("jingle", hatch)` + `game.fx("poof", hatch, 0.5)` |
| Sloppy serve | `Audio.at("click", hatch)` |
| Rejected | `Audio.at("splat", hatch)` |
| Burnt puck hits someone | (automatic: splat fx; the player says `oof` when knocked) |
| Flare-up | `game.fx("fire", Vector3(0, 1, 0), 1.2)` + `Audio.at("boom", …, 0.5)` |
| Last call, round start | `game.announce(…, true)` (big announce sound) |

### 5.5 Awards (`extra_results()`)
Track these as dicts of peer → count. Each award uses `award(lines, d, "Title: %s (%d ...)", kind)`.

| Dict | Line | Kind |
|---|---|---|
| `served` | `Head Chef: %s (%d burgers served)` | fame |
| `cooked` | `Grill Master: %s (%d patties cooked)` (credit = `placed_by`, the last one to put it on the grill) | fame |
| `thefts` | `Five-Finger Discount: %s (%d stolen burgers served)` | fame |
| `wrecks` | `Wrecking Ball: %s (%d enemy towers knocked over)` | fame |
| `alleyoops` | `Alley-Oop: %s (%d burgers thrown into the window)` (tray not held, speed > 3 m/s on entry) | fame |
| `drops` | `Butterfingers: %s (dropped %d of their own towers)` | shame |
| `burnt` | `Arsonist: %s (%d patties burnt)` (`placed_by`) | shame |
| `poisoned` | `Health Inspector's Nightmare: %s (%d raw burgers served)` | shame |

Wins: the base class calls `note_all(winners, "Cookout line winner")` for you.

---

## 6. Bots (`bot_input(pid, t)`)
The smoke test is the host plus 3 bots (2v2), all driven by `bot_input`. The bots have to actually make burgers.
Keep per-bot memory in a mode dict `_bm[pid]` = `{goal_eid, tries, use_prev, slap_t}`. Button presses that need
an edge ({use}, {slap}) are pressed for one call, then released. {grab} (bit 2) is held continuously while
carrying. Always send `"a"` toward the current target (3D, for throws) and `"m"` = flat direction, limited to
1.

Each call:
1. `tray` = this bot's tray (own team's trays[(pid) % trays]). `order` = the best-fitting open order for its
   tower. That's the order whose `[bun_b] + middle + [bun_t]` has the current tower as a prefix (any order if
   the tower is empty). `need` = the next kind in that order, or `null` if the tower is complete.
2. **If the tower fits no order** (wrong layer on top): walk to the tray and press {use} with empty hands (swipe).
3. **Holding the tray:** if the tower is complete, walk to its own window's hatch centre `(s*14.9, _, 5)`. The
   carried tray sits 0.9 m ahead at about 1.3 m high, so walking into the counter puts it in the hatch. If the
   tower isn't complete, release.
4. **Holding an ingredient:**
   - A raw patty: walk to the nearest free grate spot, and release when it's over the grate zone.
   - The `need` kind (a cooked patty counts): walk to the tray; when the held piece is within 0.6 m horizontally
     of the tray's top, press {use}.
   - A burnt patty: throw it ({slap}) at the nearest enemy within 6 m, otherwise release.
   - Anything else: release it.
5. **Empty hands:**
   - Tower complete → go grab the tray: approach until it's within 0.7 m horizontally and aimed at, then hold {grab}.
   - `need == patty` → if a cooked, unstacked patty exists (on the grill or loose, nearest), fetch it. Otherwise,
     if fewer than 2 of its team's (`from`) raw patties are cooking, fetch a raw patty from its own belt pile.
     Otherwise wait at the grill edge nearest home (and grab the moment one turns brown).
   - Otherwise → the nearest loose `need` item (belt pile first).
   - **Grabbing a specific item:** approach to within 0.5 m with aim on it, then hold {grab}. If it grabbed the
     wrong thing, release, `tries += 1`, and after 3 tries pick another target. Bots will grab the wrong
     ingredient off a pile sometimes, just like people.
6. **A bit of sabotage:** a bot with `pid % 4 == 3` spends 5 s out of every 25 s walking to the nearest enemy tower and
   pressing {slap}. That keeps the topple path covered in smoke runs.

Bots that get stuck (no progress for 8 s) drop what they hold and pick a fresh goal.

---

## 7. Labs (`META.labs`)
Write `"labs": ["cookout_judge", "cookout_grill", "cookout_topple", "cookout_window", "cookout_bots", "cookout_crowd"]`
**on one line** (check_game.sh parses that line with sed). Each lab runs inside `round_tick` behind
`if Net.lab == "...":`, fills `lab_m`, and ends with `lab_report()`. Print `FAIL` in a value (e.g.
`lab_m.result = "FAIL: ..."`) when a check fails. Labs spawn their own bots if they need players (copy the
base's `_spawn_bots` pattern; the base only spawns bots for `smoke`).

| Lab | Script | Pass when | Tunes |
|---|---|---|---|
| `cookout_judge` (M1) | Spawn a tray on the RED table; `snap()` layers directly (no players); call the judge function on 6 hand-made towers against a fixed board (CHEESY, GREEN ONE, PLAIN). | perfect CHEESY = 2; GREEN ONE in reverse middle order = 1; raw patty = rejected "poison"; no top bun = rejected; extra pickle = rejected; empty = ignored. Report every result. | the judge logic |
| `cookout_grill` (M2) | Put 3 raw patties on the grate; hold a 4th in a scripted grab above the grate. | Patty 1 is cooked at 5.0 ± 0.2 s and burnt at 12.0 ± 0.2 s; the held one is still raw; swapped patties keep `from` and `cook`; no SCRIPT ERROR on the swaps. | `COOK_T`, `BURN_T` |
| `cookout_topple` (M2) | Build a 6-layer tower. (a) A host bot carries the tray 10 m at full speed with two 90° turns; (b) a bot slaps the tower; (c) the tray is dropped from 1.5 m; (d) the tray is set down on the table from carry height. | (a) the tower survives (6 layers); (b) it topples; (c) it topples completely; (d) it survives. Report the max lean and dv seen. | `JOLT_TOPPLE`, `TRAY_JOLT`, `LEAN_MAX`, `LEAN_TIME`, `tape_flex_deg` |
| `cookout_window` (M1) | (a) A RED tray with a perfect tower carried into the RED hatch; (b) a BLUE tray carried into the RED hatch; (c) an empty tray; (d) a perfect tray thrown from 4 m; (e) a rejected tower. | (a) RED +2; (b) RED +2 and `thefts` += 1, and the BLUE tray respawns on the BLUE table; (c) nothing; (d) scored, alley-oop counted; (e) 0 points, layers end up back in the yard (x > −14). | the hatch AABB, throw-in feel |
| `cookout_bots` (M1, then each milestone) | 2v2 bots, one full 70 s round (no short rounds). | Each team serves ≥ 1 burger (target ≥ 2); a round winner is decided; report burgers, points, topples, rejects and stuck-bot resets per team. | bot logic, `BELT_DT`, pacing |
| `cookout_crowd` (M3) | 6v6 bots for 40 s. | Ingredient props never exceed 90; nothing ends up below kill_y in a loop; server tick never takes over 30 ms (report the max); at least 1 burger served. | prop budget, `LOOSE_LIFE` |

---

## 8. Constants to tune (put these at the top of game.gd)

| Name | Start value | What it does |
|---|---|---|
| `round_time` | 70.0 | seconds per round |
| `COOK_T` / `BURN_T` | 5.0 / 7.0 | raw → cooked / cooked → burnt (s on the grill) |
| `BELT_V` | 1.3 | belt speed (m/s) |
| `BELT_DT` | `clamp(2.15 - 0.25*n, 1.0, 1.9)` | seconds between belt items; halved during LAST CALL |
| `tape_flex_deg` | 4.0 | wobble per layer |
| `JOLT_TOPPLE` / `TRAY_JOLT` | 4.0 / 5.0 | dv (m/s) that topples from a layer / the whole tower |
| `LEAN_MAX` / `LEAN_TIME` | 0.22 m (+0.02/layer) / 0.3 s | lean topple |
| `SNAP_R` / `SNAP_UP` | 0.75 / −0.4..+1.0 | how close a held piece must be to the tower top |
| `SWIPE_R` | 1.2 | reach for the empty-hands top-layer swipe |
| `LOOSE_LIFE` | 25.0 | untouched loose ingredients poof |
| `MAX_ING` | 90 | prop budget |
| `N_ORDERS` | 3 (4 at 9+ players) | open orders on the board |
| `PTS_PERFECT` / `PTS_SLOPPY` | 2 / 1 | |
| `LAST_CALL` | 15.0 | seconds left when last call starts |

---

## 9. Engine asks (outside `games/cookout_line/`, for the maintainer)
The builder must **not** make these changes (check_game.sh fails if files outside the folder change). None of
them blocks the game; each has a workaround inside the folder.

1. **Prop tint by state** (nice to have). `prop.gd` can only recolour through the price-tag damage tint, so
   cooking swaps the prop. Smallest change: in `prop.gd` `_update_visual()`, if `data.has("state_colors")` and
   the state changed, set every mesh's `material_override.albedo_color = data.state_colors[st & 3]` (duplicate
   the materials once in `setup`). That's about 10 lines. It lets a patty brown in place, even while it's held.
   Workaround: swap the prop (only resting patties cook, so nothing is lost).
2. **Sounds from the game folder** (nice to have). `Audio.at(event)` only reads `audio/<event>/*.ogg`. MINIGAMES.md
   says games may ship their own `.ogg`, but nothing can play them. Smallest change: in `audio.gd`, when an
   event isn't found, also look in `res://games/<current mode id>/audio/<event>/`. Cookout Line would add `ding`
   (the serve bell) and `sizzle`. Workaround: `jingle` / `click` / `steam`.
3. **Quiet tape** (optional). `game.tape()` always plays the tape fx and sound. If seven thwaps per burger gets
   too much: `tape(a, b, by := 0, quiet := false)`. Workaround: accept it, because it reads as feedback.
4. **Public grab helpers** (tidiness). The mode calls `p._release()` and sets `p.grab_lock` to snap a held piece,
   just like `tape_bridge.gd` does. A public `player.drop_held()` would make that official. It isn't needed.
5. **Ingredient models** (content, optional). If Kenney's full Food Kit has separate bun, patty or cheese pieces,
   add them to `models/food/`, and the props can use `"model": "food/…"` over their primitive shapes. Primitives
   are fine for first playable.

Checked, and **not** needed from the engine: conveyors (the mode sets velocities), snapping (`allow_tape` +
`on_use_held`), empty-handed {use} (the mode reads `game.inputs`), the prompt replacement (a `"="` prefix
already exists), team HUD lines, splat pucks (`"splat": true`), and the status labels (`"status"` + `state`).

---

## 10. Build plan (milestones)

Run `LAB_PORT=<yours> tools/check_game.sh cookout_line --no-shot` at the end of every milestone, and commit at
each one.

### M1: Stack & serve (the first playable, kept small)
Scaffold with `tools/new_game.sh cookout_line "COOKOUT LINE" "Teams" "<you>"`, then:
- A blockout level: ground, fences with the two window gaps and counters, two belts (with the mode velocity
  nudge), two prep tables, a grill box (no cooking yet), spawns, camera.
- **Patties come off the belt already cooked** (no grill logic yet). Ingredient props from the table in 1.1.
- Trays, `on_use_held` → `snap()`, `nograb` on stacked layers, the hatch check, `judge()` (perfect / sloppy /
  reject, no raw or burnt yet), the shared board with tier 1 only, scoring, `timeout_winners()` with the
  tiebreak, the HUD lines.
- Bots: fetch → stack → serve (no grill).
- Labs: `cookout_judge`, `cookout_window`, `cookout_bots`.
- **Accept:** READY FOR REVIEW. In `cookout_bots`, each team serves ≥ 1 burger. A muted screenshot shows both
  stations, the grill and the windows.

### M2: Grill and topple (the physics comedy)
- Raw patties from the belt, grill heat, cooked/burnt swaps, steam/click/fire cues, burnt = splat puck,
  rejections for raw and burnt.
- Tape flex, the jolt and lean topple rules, the empty-handed swipe, `LOOSE_LIFE` cleanup.
- Bots: the patty path via the grill; swiping their own wrong top layer.
- Labs: `cookout_grill`, `cookout_topple`, and re-tune `cookout_bots` (≥ 1 burger per team still holds).
- **Accept:** all labs pass. A tower carried normally survives, and a slapped one falls. In `cookout_bots`,
  burnt patties exist only if bots neglect the grill.

### M3: Rivals, theft and scaling
- Theft scoring (`from`, home-team tray respawn), the alley-oop tracking, all awards, every prompt from 5.2,
  the final META.card.
- Tiers 2-3 by round, pickles. Scaling table (trays, belt interval, belt cap, 4 orders at 9+). The prop budget.
- Bot sabotage (`pid % 4 == 3`).
- Lab: `cookout_crowd`.
- **Accept:** all labs pass, including 6v6. The results screen shows awards after the smoke match.

### M4: Juice
- LAST CALL, round-3 flare-ups, the neighbours queuing at the windows, lights, picnic tables, ketchup/soda
  dressing, an optional live order board prop, `shot_cam` tuning and `level.png`.
- The note at the top of game.gd (tuning knobs, anything unfinished).
- **Accept:** READY FOR REVIEW with `level.png`. A human plays a 2v2 and laughs at least once.

### Stretch ideas (only after M4, and only if the maintainer wants them)
- **The neighbour's dog**: a `"chase"` AI prop that targets the nearest loose cooked patty and runs off with it
  (respawn the patty elsewhere).
- **Ketchup bottle tool**: a held prop with meta `tool` (`on_tool`) that squirts a slippery puddle.
- **Grill lid**: a hinged prop. Close it to cook 1.5× faster; it also hides patties from thieves.

---

## 11. Gotchas found while reading the code
- `on_use_held` is only called when `allow_tape` is true (`player.gd:231`). Set it in `_init`, and always
  return true.
- After snapping, set `grab_lock = true` on whoever held the piece, or their still-held {grab} grabs the tray at
  once.
- `game.despawn()` doesn't remove tape joints when `tape_snap_load == 0`. Always `game.untape(piece)` before
  despawning a stacked piece (judging, round reset, the prop budget).
- Spawning a prop with `"vel"` arms `"splat"` immediately. Never pass `vel` when swapping a burnt patty.
- The player can't sprint while holding anything. That's intended here: carrying a tray across the yard is slow.
- Grab candidates are scored on horizontal distance + angle only, which is why stacked layers must be `nograb`.
- A slap hits **every** rigid body within 0.75 m, including all the layers of a tower, which is why "a slap
  knocks a tower over" comes for free.
- check_game.sh reads `"labs": [...]` from one line of game.gd. Keep it on one line.
- `build_static()` is deterministic. Station layout depends only on the team (±x), never on the player count.
  Tray counts and belt rates are decided in `setup_round` (server).
