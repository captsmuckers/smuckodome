---
id: lawn_chairs
name: LAWN CHAIRS
type: Free-for-all
quick: true
effort: M
status: designed
---
# Lawn Chairs (Free-for-all, best of 3)

Musical chairs at a backyard cookout, with physics. The radio on the patio table plays. When it
cuts out, sit down ({use}). If you're standing when the "SIT!" window closes, you're out. You don't
leave: you stay on the patio as a **heckler** and ruin it for everyone still in. Each stop has fewer
chairs. The last one sitting wins the round. Pulling people off chairs takes real effort (a tug), so
fights over a chair last a second or two. Chairs stay wherever the chaos leaves them. The radio
sometimes fakes a stop, and Biscuit the dog steals chairs.

Inspired by the "music stops, grab a seat" party-game idea. Everything here (names, the dog, the
neighbours, the yard) is our own. Don't use any other game's names or art.

> **Builder:** you only touch `games/lawn_chairs/`. Read docs/MINIGAMES.md, `games/_template/game.gd`
> and this whole file first. Everything below works inside the kit except the items under
> **Engine asks**, which are optional polish with a working fallback. Numbers in `CAPS` are
> constants at the top of game.gd, so they're easy to tune.

---

## 1. Decisions already made (by the designer, 2026-11-28)

| Fork | Decision |
|---|---|
| Out players | **Hecklers.** They can't sit, but they can grab, slap and throw people and chairs. Exception: from the moment the music stops until the check, they can't hold a chair (see 4.6). |
| Seat grip | **Tug to unseat.** One slap only wobbles a sitter. You unseat someone by hauling them away against their grip, yanking the chair out from under them, landing 3 slaps fast, or throwing them after a real tug. |
| Chairs between stops | **Chaos stays.** Chairs stay where they lie, and one or more are taken away. A chair thrown over the fence is gone. A neighbour lobs chairs back in when the yard runs short. |
| 2-3 players | **Chair points.** Nobody is knocked out. Each stop, everyone seated scores 1. First to 3 wins the round. |

---

## 2. One round, second by second

### 2.1 The stop cycle (the core loop)

A round is a series of **stops**. Each stop goes through these stages (the server's `stage` variable):

| Stage | Length | What's happening | Radio state (synced) |
|---|---|---|---|
| `music` | stop 1: `MUSIC_FIRST` 6-9 s; later stops: `MUSIC_NEXT` 4-7 s; round 3: `MUSIC_R3` 3-6 s (random each time) | Music plays. Everyone wanders. You can't sit. Hecklers throw chairs and Biscuit may run (4.8). | 1 |
| `hush` | `HUSH` 0.7 s | **The music cuts out.** Nobody knows yet whether it's real. Chairs are open: {use} sits. | 2 |
| `fake` | `FAKE_LEN` 0.9-1.4 s (instead of `hush`) | Looks exactly like `hush`, but then the music comes back ("PSYCH!"). Anyone who tried to sit is bounced (4.7). Then back to `music` with 2-4 s left. | 2 |
| `sit` | `SIT_WINDOW` 3.0 s | Big **SIT!** announcement and a countdown. You can still sit, and everyone fights over chairs. | 3 |
| `check` | instant | Seated = safe (+1 point). Standing and still in = **OUT** (or no point, in chair-points mode). | - |
| `reveal` | `REVEAL` 1.5 s | Shows "OUT: Ann, Bob". Sitters stay put so everyone can see. At the end, everyone stands up (a little hop), tipped chairs are stood up where they lie, extra chairs are folded away or missing ones are lobbed in (4.5), and the next music starts. | 0 |

The gamble: a real stop announces **SIT!** only after `HUSH` (0.7 s). Sitting during the silence
gets you a seat early, but if it's a fake you're bounced. Waiting costs you 0.7 s.

An average stop takes about 5.5 (music) + 0.7 + 3.0 + 1.5 ≈ **10.7 s**, plus about 1.2 s for each fake.

### 2.2 How many chairs (4+ players: elimination)

`alive` = players still in. Before each stop the yard should have `wanted(alive)` chairs:

```
out_per_stop(n) = 1                if n <= 5
                = ceil(n / 3)      if n >= 6
wanted(n)       = n - out_per_stop(n)
```

| Players | Stops (alive after each) | Chairs at stop 1 | About |
|---|---|---|---|
| 12 | 12→8→5→4→3→2→1 (6 stops) | 8 | 66-72 s |
| 10 | 10→6→4→3→2→1 (5) | 6 | 56-62 s |
| 8 | 8→5→4→3→2→1 (5) | 5 | 55-60 s |
| 6 | 6→4→3→2→1 (4) | 4 | 45-50 s |
| 5 | 5→4→3→2→1 (4) | 4 | 45 s |
| 4 | 4→3→2→1 (3) | 3 | 35-38 s (short, but it's a quick game) |

That's the **intended** pace. Because chaos stays, the actual number of chairs can be lower (thrown
out, or stolen by the dog), and then more people go out at once. That's fine: it makes the round
shorter, never longer.

**The check (4+ players):** everyone still in and standing goes out. Special cases:
- **Nobody** is seated (everybody brawled): nobody goes out. Announce "Nobody sat down?! Again." and run another stop.
- One player left after the check: `end_round([them])`.
- Everyone who sat gets `add_points(pid, 1)`, which feeds `timeout_winners` and the awards.

### 2.3 Chair points (2-3 players)

`small_mode = players().size() < 4` at `setup_round`.
- `wanted = players - 1` every stop (2 players: 1 chair; 3 players: 2 chairs). Nobody is ever out, and there are no hecklers.
- At the check, every sitter gets +1 point. When anyone reaches `POINTS_TO_WIN` = 3, `end_round(everyone with >= 3)`. A tie means both win the round; the base class handles several winners.
- 2 players: 3-5 stops, about 32-55 s.
- The same fakes and dog apply, and the dog matters more here.

### 2.4 Round flow and the clock

- `round_time = 95.0` is only a safety cap. Rounds normally end by elimination or points.
- `timeout_winners()`: among players still in, the ones with the most `round_points`. If nobody has points, everyone still in.
- **Round 1:** plain, to learn it. Fakes possible from stop 2 (`FAKE_P` 15%).
- **Round 2:** fakes 30%, and Biscuit makes one chair run.
- **Round 3 "Last Call":** shorter music (`MUSIC_R3`), fakes 40%, Biscuit runs once (twice with 6+ players still in at that stop).
- Fake rules: never on the first stop of a round, never two in a row, at most `FAKE_MAX` = 2 per round.
- The base class shows its 3 s countdown before each round. The music starts on the first `round_tick` (stage `music`).
- Use `_finish(ids)` (a wrapper around `end_round`) so it also sets the radio to 0, unseats everyone and clears collision exceptions.

---

## 3. The level: a backyard patio

All of this is in `build_static()`, deterministic (no `randf()`). Y is up. The camera looks north (-Z).

```
            N  (z = -9)  white fence, string lights, "LAWN CHAIRS" sign
   +-------------------------------------------------+
   | doghouse                                  grill |
   | (-7,-7)    +-------- patio 12x12 --------+(4.5,-4.5)
   |            | lantern              lantern|      |
   |  sofa      |       o  o  o               |      |
   | "NOT A     |     o   (table)  o          |      |
   |  CHAIR"    |       o  radio o            |      |   x = +9
   | (-7,0,3)   |         o  o                |      |
   |            | lantern              lantern|      |
   |            +-----------------------------+      |
   |              players spawn on a ring              |
   +-------------------------------------------------+
            S  (z = +9)   camera side
```

| Thing | Spec |
|---|---|
| Ground | `Build.box(Vector3(30,1,30), Vector3(0,-0.5,0), GRASS)` |
| Yard fence | Four `Build.fence_wall` sides, 18 x 18 m (half `YARD` = 9.0), 1.2 m tall. Low enough that a thrown chair clears it, high enough that walking doesn't. |
| Outside | `Build.surround(self, Vector3.ZERO, Vector2(9, 9), 11)`: neighbours' houses and trees. |
| Patio | `Build.box(Vector3(12, 0.1, 12), Vector3(0, 0, 0), Color(0.78, 0.74, 0.68))`: pale paving, top at y = 0.05. |
| Centre table | `Build.model(self, "furniture/tableRound", Vector3(0,0,0), Vector3(1.2,0.75,1.2))` + `Build.collider(self, Vector3(1.0,0.75,1.0), Vector3(0,0.375,0))` |
| Radio | Server-spawned frozen `nograb` prop on the table: `"model": "furniture/radio"`, box 0.4 x 0.25 x 0.2 at (0, 0.9, 0). It is also the **sync channel** (4.9). In build_static, add a `Build.label` named `Notes` with text `♪ ♫ ♪` at (0, 1.6, 0); clients show it while the music plays. |
| Grill | Decoration that blocks: `Build.cyl` r 0.35 h 0.9 dark grey at (4.5, 0.45, -4.5), plus a lid cyl. |
| Lanterns | `holiday/lantern` fit (0.4, 1.6, 0.4) at (±5.5, 0, ±5.5), each with a `Build.collider` 0.3 box. |
| String lights | `holiday/lights-colored` along the north fence (2-3 copies), looks only. |
| "Not a chair" sofa | `furniture/loungeSofa` at (-7, 0, 3), yaw 90, with a collider and `Build.label("NOT A CHAIR", ...)` above it. {use} does nothing there. It's a joke, and somewhere to hide from hecklers. |
| Doghouse | Built from boxes at (-7, 0, -7): body 1.0 x 0.8 x 1.0 `WOOD`, roof a rotated box `DARK_WOOD`, dark door decal box, label "BISCUIT". Biscuit starts and ends his runs here. |
| Plants | `furniture/pottedPlant` at (±5.8, 0, 0), looks only (no collider: they're at the patio edge, out of the way). |
| Sign | `Build.label(self, "LAWN CHAIRS", Vector3(0, 3.2, -9.2), 96)` |

Camera, in `_init`: `cam_dist = 13.0`, `cam_pitch = -48.0`, `spawn_center = Vector3(0, 1, 5)`.
`META.shot_cam = "0,15,14,0,0,0"`.

### 3.1 Chairs (physics props, server-spawned)

All chairs are the same type, so it's fair and easy to read:
```gdscript
const CHAIR := {"name": "Chair", "model": "furniture/chair", "mass": 8.0, "fragility": 0.0,
	"friction": 0.9, "label_h": 1.4, "parts": [
	{"shape": "box", "size": Vector3(0.56, 0.46, 0.56), "offset": Vector3(0, 0.23, 0), "color": Color.WHITE},   # seat block
	{"shape": "box", "size": Vector3(0.56, 0.50, 0.08), "offset": Vector3(0, 0.71, 0.26), "color": Color.WHITE}]}  # backrest at +Z
const SEAT_LOCAL := Vector3(0, 0.9, -0.04)   # where a sitter's body centre is held (feet ~ on the ground)
```
- The front of the chair faces local -Z. Check `model_yaw` with one screenshot, so the Kenney chair's back sits on the backrest box.
- `fragility 0`: chairs never break. They're furniture to throw, not loot.
- **Not anchored.** Anyone can grab, carry, drag or throw a chair. Carrying keeps it level (player.gd `_carry`), so picking up a tipped chair and setting it down stands it up.
- **Ring placement** (setup_round only): `c = wanted(start)` chairs, radius `R = 2.2 + max(0, c - 4) * 0.2` (8 chairs means 3.0 m), angle `a_i = TAU * i / c + round_offset`, chair fronts facing **outward**: `yaw = atan2(-cos(a), -sin(a))` (the same maths as `player._yaw_of`).
- **Spawns** (`round_spawn`): a ring at `R + 2.2`, offset by half a chair step, so everyone starts between chairs.
- A chair is **upright** when `chair.global_basis.y.dot(Vector3.UP) > 0.75`. You can only sit in upright chairs.
- `chair.state` (synced to clients via prop `net_flags`): 0 free, 1 occupied. Clients use it for prompts.

Most at once: 8 chairs, 12 players, 1 dog. That's light for the physics engine.

---

## 4. Rules in detail

### 4.1 Sitting ({use})

The server reads `game.inputs[pid].b` in `round_tick` and keeps its own `prev_b[pid]` to catch the
moment a button is pressed. (The player's own Use does `_try_enter_vehicle`, which does nothing
here because the level has no vehicles. Keep `allow_tape = false`, the default.)

When Use is pressed, a player sits if **all** of these hold:
- the stage is `hush`, `fake` or `sit` (in `fake` it's a jump-the-gun instead, see 4.7);
- the player is still in, not seated, `knocked <= 0`, and holding nothing (`grab_target == null`);
- the nearest chair within `SIT_R` = 1.4 m (flat distance from the player to the chair's seat point) is upright and has nobody in it.

Two people pressing Use in the same tick: handle the presses in order of distance, so the closer one wins.
A chair being carried or dragged by the dog can be sat in. If the dog has it, Biscuit lets go. If a
player is carrying it, they can now drag you off by walking away, which is a perfectly good play.

**Plop:** `p.global_position = chair.to_global(SEAT_LOCAL)`, `p.linear_velocity = chair.linear_velocity`,
`p.add_collision_exception_with(chair)` (so the capsule doesn't stand *on* the seat),
`chair.state = 1`, `seat_of[pid] = chair`, `sitter_of[chair.eid] = pid`, `game.fx("poof", pos, 0.3)`.

### 4.2 Holding on (the "grip")

Every server tick, for each sitter, push the **player only** (the chair gets no reaction force):
```
target = chair.to_global(SEAT_LOCAL)
F = (target - p.pos) * K_SEAT * p.mass - (p.vel - chair.vel) * D_SEAT * p.mass
F = F.limit_length(GRIP_N)          # K_SEAT 60, D_SEAT 12, GRIP_N 330 N
p.apply_central_force(F);  p.facing = chair forward (-chair.basis.z flattened)
```
Why 330 N: one grab pulls with at most 420 N (player.gd `STRENGTH`; 840 N in a solo test), so one
person wins a tug slowly (about 1-1.5 s) and two people win fast (about 0.4 s).
A grabbed player has `knocked = 0.25`, so their own walking force is off and only the grip resists.
A sitter who isn't being grabbed also has their normal standing damping, which makes them steady.

### 4.3 Getting unseated

A sitter stands up (remove the collision exception, set `chair.state = 0`, clear both maps) when any of these happens:

| Cause | Test | Credit (for "Chair Thief") |
|---|---|---|
| **Tug** | `p.pos.distance_to(target) > UNSEAT_DIST` (0.75 m) | the player currently grabbing them |
| **Chair yanked** | the same distance test: whoever drags the chair moves the seat point away from the sitter | the chair's `last_toucher` (if not the sitter) |
| **Chair tipped** | `chair.basis.y · UP < 0.6` | the chair's `last_toucher` |
| **Slapped silly** | `SLAPS_TO_UNSEAT` = 3 slaps on them within `SLAP_WINDOW` 2.5 s (count them in `on_slap`) | the third slapper |
| **Thrown** | a throw after a real tug (4.4) | the thrower |
| Hit by a flying chair or player | just the distance test (big hits throw them off) | the chair's or player's `last_toucher` |
| **Stood up** | pressing {jump}, or walking off with the stick (the distance test catches it) | none |
| Round machine | they went out, it's the end of `reveal`, or the round ended | none |

**One slap only wobbles a sitter.** In `on_slap(a, b)`: if `b` is seated, set
`b.linear_velocity = chair.vel + (b.linear_velocity - chair.vel) * 0.2` and `b.knocked = 0.0`, then
count it toward the 3-slap rule. `game.fx("poof", b.pos, 0.3)` so you can see the wobble.
Sitters can slap back. Slapping someone who is grabbing you knocks them, which makes them let go
(`player.knock()` releases the grab). That's the main defence.

### 4.4 Throw guard (keeps "grab then throw at once" from skipping the tug)

player.gd throws on the first {slap} press while holding, and that would unseat a sitter instantly.
The game blocks it without touching core files:
- Each tick, for each sitter, record `held_since[pid]`: when someone started grabbing them (any player whose `grab_target == p`). Clear it when nobody holds them.
- A throw sets `knocked = 1.5`. Slaps (0.8) and hard hits (1.0) stay below 1.2. If a sitter shows `p.knocked >= 1.2` while `now - held_since < TUG_MIN` (0.8 s), **cancel** it: `p.linear_velocity = chair.vel`, `p.knocked = 0`, small announce "%s holds on!".
- After 0.8 s of hauling, a throw is allowed and counts as a steal.
- (Engine ask 3 would replace this with one meta check.)

### 4.5 Chairs between stops ("chaos stays")

At the end of `reveal`, compute `w = wanted(alive)` (chair-points mode: `players - 1`) and count the chairs still in the yard:
- **Too many:** fold away the extras. Pick free chairs farthest from the table first, `game.fx("poof")`, despawn, announce "Folded a chair." (Never fold an occupied chair; everyone is stood up at this point anyway.)
- **Too few:** **Mrs. Okafor next door lobs chairs back**: up to `REFILL_MAX` = 2 per stop. Spawn each at a random point on the inside of the fence line at y = 2.6, with `"vel"` aimed at the patio (about 5 m/s, arcing). Announce "Mrs. Okafor threw a chair back!" They land during the music. Flying chairs hit people, and that's intended.
- Everything else stays where it lies. Tipped chairs are stood up **in place** (`reset_prop` at the same x/z, keeping the yaw) at the start of the music.
- **Over the fence:** each tick, a chair outside `|x| > YARD + 0.3` or `|z| > YARD + 0.3`, or with `y < -3`, is despawned. Announce "Chair lost to the neighbours!" and add 1 to `fence_throws[last_toucher]` (if a player threw it). This can happen **during the scramble**, and it's the best play in the game.

### 4.6 Hecklers (out players)

- Set `p.eliminated = true` (the name tag shows "(out)" for free). Their {use} never sits.
- They can grab, slap and throw anyone and any chair, and drag sitters off.
- **The rule that makes it work:** while the stage is `hush`, `fake` or `sit`, a heckler can't hold a **chair**. Any heckler whose `grab_target` is a chair gets `knock(0.3)`, which drops it. Announce "Hands off, you're out!" once per stop. This applies in fakes too, so it gives nothing away. During `music` they can carry chairs anywhere, including over the fence. They can still grab people (sitters included) during a stop.
- That way, hecklers can't stall the game by sitting on every chair, but they can still ruin it before and during the stop.
- Points earned while out (steals) feed the "Heckler of the Year" award.

### 4.7 Fake stops

- Chosen at the start of each music phase with chance `FAKE_P[round]` = [0.15, 0.30, 0.40] (rules in 2.4).
- In `fake`, pressing Use next to a free chair = **jumped the gun**: no seat. `apply_central_impulse((Vector3.UP * 5 + random flat * 2) * mass)`, `knock(1.0)`, `game.fx("poof")`, small announce "%s jumped the gun!", `jumped_gun[pid] += 1`.
- When the fake ends, the music resumes with a big "PSYCH!" announcement. Play continues with a short music phase (2-4 s), then a real stop.
- Clients can't tell `hush` from `fake`: the radio state is 2 in both.

### 4.8 Biscuit the dog

A server prop driven by `round_tick` (no prop `ai`):
```gdscript
{"name": "Biscuit", "mass": 14.0, "lock_tilt": true, "fragility": 0.0, "friction": 0.4, "label_h": 0.9, "parts": [
	{"shape": "box", "size": Vector3(0.34, 0.3, 0.7), "offset": Vector3(0, 0.3, 0), "color": Color(0.62, 0.42, 0.22)},
	{"shape": "sphere", "radius": 0.17, "offset": Vector3(0, 0.52, -0.42), "color": Color(0.62, 0.42, 0.22)},
	{"shape": "box", "size": Vector3(0.06, 0.06, 0.3), "offset": Vector3(0, 0.45, 0.42), "color": Color(0.4, 0.27, 0.14), "nocol": true}]}
```
- **When:** rounds 2 and 3. The server picks which stop (stop 2 or later, and only if 2+ chairs). He starts `DOG_DELAY` 1-2 s into that stop's music. In round 3 he runs a second time if 6+ players are still in.
- **States:**
  1. `run`: from the doghouse to the nearest **free, upright** chair at `DOG_SPEED` 6.5 m/s (faster than walking at 5.5, slower than sprinting at 8.0). Steer with `apply_central_force((dir * speed - flat_vel) * 6 * mass)`.
  2. `drag`: within 0.8 m of the chair, he "bites" it. Each tick, pull the chair toward 0.6 m behind his head with a spring (limit 250 N), while he walks home at `DOG_DRAG_SPEED` 3.2 m/s. Players can grab the chair and tug against him.
  3. `home`: within 1.0 m of the doghouse while dragging, the chair is despawned. Announce "Biscuit buried a chair!" **That chair is gone for this stop.**
  4. `flee`: when he's grabbed, slapped or thrown, when the chair gets more than 1.2 m from his mouth, or when someone sits in it, he drops it. Play `Audio.at("oof", pos, 0.6, 1.8)`, a high-pitched yelp (only on the peer that calls it; use `game.fx("poof", ...)` for everyone), and he runs home and despawns.
- He keeps going after the music stops (a chair being dragged during `sit` is a great moment), but never starts a new run during a stop.
- He's an ordinary grabbable prop (14 kg), so he can be carried, thrown over the fence (despawn, "Biscuit went to visit the neighbours") or used as a weapon.
- Count `dog_grabs[pid]` when someone grabs him while he's dragging a chair.

### 4.9 Syncing music and stage to clients (no core change needed)

There is no music RPC in game.gd, and `round_mode.hud()` doesn't forward custom keys. Use the
**radio prop's `state`** (props sync `state` in `net_flags >> 8` with every snapshot, so late joiners get it too):
- The server sets `radio.state` to 0 (off: countdown/reveal/post), 1 (music), 2 (silence: hush or fake) or 3 (SIT!).
- **Client side** (all peers, including a listen-server host; skip when `Net.dedicated`): in the mode's `_process`, find the radio (`game.entities` value with `pname == "Radio"`), read `st = r.net_flags >> 8` (on the host, read `r.state`), and when it changes:
  - `st == 1` → `Audio.music("round")` (a new random round track each stop: "the radio changes station") and show the `Notes` label;
  - anything else → `Audio.music("")`, hide `Notes`. When it changes 1 → 2, play `Audio.ui("click")` for a radio "click".
- Fallback if prop state turns out not to sync: give the mode an `@rpc("authority","call_remote","reliable") func _c_radio(st)` and send it with the `_fx_all` pattern from `scripts/modes/paintball.gd` (around line 1210). Modes already do this. Do it only if a 2-peer screenshot run shows the prop approach failing.

### 4.10 Edge cases

- **Joins mid-round:** `on_player_spawned(p)` while a round is live: in elimination mode they're a heckler until the next round; in chair-points mode they join with 0 points.
- **Leaves:** drop them from `alive`, `seat_of` and `sitter_of`. If 1 or fewer are still in → `_finish(alive)`.
- **Players out of the yard** (thrown over the fence, or `on_player_fell`): respawn on the spawn ring at `R + 3`, keeping in/out status. A player still in loses time, which is the price.
- **Between rounds** (`setup_round`): remove every collision exception, despawn the chairs and dog, set `eliminated = false` for everyone, recompute `small_mode` and `alive`, respawn the ring, `radio.state = 0`, stage `pre` (the first `round_tick` starts `music`).

---

## 5. Audio cues (existing `audio/` events only)

| Moment | Cue |
|---|---|
| Music playing | `Audio.music("round")`, client-side from the radio state (4.9) |
| Music cuts (real or fake) | `Audio.music("")` + `Audio.ui("click")` |
| SIT! | big `game.announce("SIT!", true)` (the HUD plays its announce sound) |
| Plop into a chair | `game.fx("poof", seat, 0.3)` |
| Jumped the gun / wobble | `game.fx("poof", pos, 0.5)` |
| Grabs, slaps, impacts | already built into player/prop |
| Chair folded / thrown back | `game.fx("poof", ...)` |
| Biscuit yelps | `game.fx("poof", pos, 0.4)` + host-side `Audio.at("oof", pos, 0.6, 1.8)` |
| Round won | base class announce + `results` |

No new sound files are needed. **Note:** `Audio.at` only loads from `res://audio/<event>/`, so a
`bark.ogg` in `games/lawn_chairs/` would not play through `Audio.at` (docs/MINIGAMES.md suggests it
would). If you want a bark, see Engine ask 4. Otherwise skip it.

---

## 6. HUD, prompts, card

### 6.1 HUD (`round_lines()`, server)
- 4+ players: `"Still in: %d   Chairs: %d"`. With hecklers: `"Out (heckling): Ann, Bob"`.
- Chair points: `"Points (first to 3): Ann 2  Bob 1"`.
- Stage line: music `"♪ Keep moving..."`, hush/fake `"...?"`, sit `""` (it's in the centre), reveal `""`.
- Override `hud()`: `var h = super.hud()`; in `sit`, set `h.center = "SIT!  %.1f" % sit_left`; in `reveal`, set `h.center = "OUT: " + names` (or `"Safe!"` / `"+1: names"` in chair-points mode).
- Announcements (big): `SIT!`, `PSYCH!`, `OUT: ...`, `Biscuit stole a chair!`, `%s WINS THE LAST SEAT`.
  Small: `Chair lost to the neighbours!`, `Mrs. Okafor threw a chair back!`, `%s jumped the gun!`, `%s holds on!`, `Hands off, you're out!`, `Nobody sat down?! Again.`

### 6.2 Prompts (`prompt_for(player)`, client)
The client knows: the radio state (4.9), `player.net_flags & 8` (out), nearby chairs and their `state`, and
whether it's seated (within 0.5 m of an occupied chair's seat point). In priority order:

| Situation | Prompt |
|---|---|
| Out | `"You're out: {grab} and {slap} the people still sitting. Throw chairs over the fence."` |
| Seated | `"Seated! {slap} whoever grabs you. {jump} stands up."` |
| Next to a free chair, radio 1 | `"Wait for the music to stop..."` |
| Next to a free chair, radio 2 | `"{use} Sit? (it might be a trick)"` |
| Next to a free chair, radio 3 | `"{use} SIT!"` |
| Next to an occupied chair, radio 2/3 | `"Hold {grab} on them and drag, or {grab} the chair and yank it"` |
| Next to Biscuit | `"{grab} Biscuit to make him drop it"` |
| Holding a chair | nothing extra (the default prompt already says throw) |

### 6.3 META

Keep `"labs"` on **one line**: check_game.sh reads it with a one-line `sed`.
```gdscript
const META := {
	"id": "lawn_chairs",
	"name": "LAWN CHAIRS",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 12],
	"author": "<builder>",
	"card": {
		"goal": "When the music stops, sit down. No seat, you're out. Last one sitting wins the round. Best of 3.",
		"how": [
			"Keep moving while the radio plays. When it cuts out, press {use} next to a chair.",
			"Hold {grab} on a sitter and drag, or yank the chair away. {slap} back at whoever grabs you.",
			"Out? Stay and ruin it: {grab}, {slap}, and throw chairs over the fence with {slap}.",
		],
		"tip": "The radio doesn't always mean it. Neither does Biscuit.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,15,14,0,0,0",
	"labs": ["lc_sit", "lc_tug", "lc_twists", "lc_small", "lc_round12"],
}
```

### 6.4 Awards (`extra_results()`)

Keep match-long dictionaries (`round_points` clears every round):

| Award | Dict | Kind |
|---|---|---|
| `"Musical Genius: %s (%d stops seated)"` | `seated_total` | fame |
| `"Chair Thief: %s (%d steals)"` | `steals` (4.3 credit) | fame |
| `"Over the Fence: %s (%d chairs)"` | `fence_throws` | fame |
| `"Heckler of the Year: %s (%d people ruined)"` | `heckle_steals` (steals made while out) | fame |
| `"Jumped the Gun: %s (%d fake-outs)"` | `jumped_gun` | shame |
| `"First One Out: %s (%d rounds)"` | `first_out` (first eliminated each round, 4+ only) | shame |
| `"Biscuit's Rival: %s (%d dog grabs)"` | `dog_grabs` | fame |

`award(lines, dict, fmt, kind)` skips empty dictionaries, so leave them empty rather than full of zeros.

---

## 7. Bots (`bot_input(pid, t)`, server; the smoke test is 4 players, so elimination mode)

`bot_input` runs on the server, so it can read `stage`, `seat_of`, the chairs and `alive`. Always
return `"m"`, `"r"` and `"a"` (the aim is the flat direction to the target; for a fence throw, add `y = 0.45`).
Use presses must be *edges*: press Use when `fmod(t * 5 + pid, 1.0) < 0.5`, so the bit toggles.

| Bot state | What it does |
|---|---|
| In, `music` | Walk counter-clockwise around the chair ring at `R + 1.5`: target the ring point 0.6 rad ahead of its current angle. Never press Use. |
| In, `hush`/`fake` | `Bot0` (pid 900) is **impulsive**: it heads for the nearest free chair and presses Use at once, so fakes and jump-the-gun get tested. The others keep walking. |
| In, `sit`, not seated | Nearest free upright chair: go there and toggle Use within 1.2 m. No free chair: go to the nearest sitter and **hold** grab (bit 2) while walking *away* from their chair once holding (`net_flags & 1`). Let go after 2.5 s. |
| In, seated | `m = 0`. If someone is grabbing it, slap (bit 4 edge) toward them. |
| Out, `music` | 30% chance per music phase to pick a chair: grab it, carry it to the nearest fence, aim up and throw (bit 4 edge). Otherwise wander. |
| Out, stop stages | Go for the nearest sitter, hold grab, walk away from the chair. |

With 4 bots and 3 chairs, a stop needs a sitter and a stander, so smoke rounds end in 3 stops (about 35 s).

---

## 8. Labs (`META.labs`; each prints `LAB <name> {...}` and quits; anything wrong prints `FAIL`)

Scripted labs drive their own extra bots: spawn them like `round_mode._spawn_bots` does (peer
910+) and write `game.inputs[pid]` each tick. Force the stage with a test-only helper
(`_lab_force(stage)`) instead of waiting for random timers. Run at `--fixed-fps 60` (check_game.sh does).

| Lab | Setup | Measures (`lab_m`) | Pass |
|---|---|---|---|
| `lc_sit` | host + 1 bot, 3 chairs, music forced on | `refused_in_music` (Use in `music` → not seated), `seated` (Use in `sit` next to a chair), `t_to_sit` | refused true, seated true, `t_to_sit < 2.5` |
| `lc_tug` | bot A seated; bot B grabs A and walks away; then B + C together; then 1 slap; then 3 slaps; then grab and throw within 0.3 s; then a throw after 1 s | `one_grab_s`, `two_grab_s`, `slap1_seated`, `slap3_seated`, `quick_throw_blocked`, `late_throw_unseats` | `0.6 <= one_grab_s <= 2.0`, `two_grab_s < one_grab_s * 0.6`, slap1 true, slap3 false, both throw checks true |
| `lc_twists` | (a) a bot throws a chair over the fence; (b) reveal with 1 chair fewer than wanted; (c) forced fake with an impulsive bot; (d) forced dog run with nobody near | `fence_despawned`, `refilled`, `gun_jumped` (bounced and not seated), `music_resumed`, `dog_took_chair`, `dog_s`; then (e) a bot grabs the dog while it drags → `dog_dropped` | all true, `dog_s < 12` |
| `lc_small` | host + 1 bot (2 players), full round | `small_mode`, `stops`, `round_s`, `winner_points` | small_mode true, `winner_points == 3`, `25 <= round_s <= 70` |
| `lc_round12` | host + 11 bots, one full round with real timers and twists on (force round 3 settings) | `stops`, `round_s`, `outs_per_stop` (list), `winners`, `max_chairs` | `winners == 1`, `round_s <= 90`, `stops >= 3`, `max_chairs <= 8`, no SCRIPT ERROR |

The **smoke** test (base class) must also pass: 3 rounds or a 2-0, with results text.

---

## 9. Engine asks (things the folder alone can't do; all optional, each has a fallback)

Ask the maintainer. Don't edit these files yourself.

1. **Sit pose for game-seated players** (the biggest visual win).
   *Problem:* the "sit" animation only plays for vehicle riders (`net_flags & 16`), and flag 16 also switches the client prompt to vehicle controls.
   *Smallest change* (`scripts/entities/player.gd`, about 3 lines): add `var sit_pose := false`; in the `net_flags` line add `| (32 if sit_pose else 0)`; in `_animate`, use `var seated := (net_flags & 16) != 0 or (net_flags & 32) != 0` for **animation only** (leave `_update_prompt` alone). The game sets `p.sit_pose = true/false`.
   *Fallback:* sitters stand inside the chair (their capsule ignores that chair's collision), which reads fine, plus the plop poof.
2. **Music "tape stop"** (polish): `static func music_pitch(p: float)` in `scripts/audio.gd` that sets `_music.pitch_scale`, so a stop can wind down over 0.3 s instead of cutting. *Fallback:* a hard cut + "click".
3. **"Can't be thrown" meta** (removes the throw guard in 4.4): in `player._throw()`, `if t.has_meta("is_player") and t.get_meta("hold_on", false): t.set_meta("thrown_blocked", true); return` (after `_release()`). *Fallback:* the throw guard in 4.4, which works but costs one tick of movement.
4. **Game-folder sounds** (docs vs code mismatch): docs/MINIGAMES.md says to put `.ogg` files in your folder, but `Audio.load_event` only reads `res://audio/<event>/`. Smallest fix: let `Audio.load_event` try `res://games/<mode_id>/<event>*.ogg` first, or fix the doc. Not needed for this game.

None of these block the build.

---

## 10. Build plan (milestones, each ending in a check)

Run `LAB_PORT=79xx tools/check_game.sh lawn_chairs --no-shot` after every milestone. Use your own port.

**M0 - Scaffold (15 min).**
`tools/new_game.sh lawn_chairs "LAWN CHAIRS" "Free-for-all" "<you>"`. Paste META from 6.3 (with `labs: []` for now), put the constants at the top, and write the tune-me note at the top of the file.
*Check:* check_game.sh registers the game and the template smoke still passes.

**M1 - The yard (30 min).**
`build_static()` from section 3, plus the chair ring and radio in `setup_round`, plus `round_spawn`.
*Check:* one muted screenshot (`--screenshot ... --cam=0,15,14,0,0,0`): chairs face outward, the chair model sits on its boxes (fix `model_yaw`), and the fence and patio look right.

**M2 - Stop cycle + sitting + elimination (1.5 h).**
Stages `music → hush → sit → check → reveal`, with no fakes or dog yet. Use edges, plop, grip spring, distance unseat, the check, `wanted()`, folding extras, standing everyone up, `_finish`, `timeout_winners`. Radio state + client `_process` music. HUD lines + `hud()` centre. Bots from section 7 (without the dog).
*Check:* write `lc_sit`. Smoke passes with real eliminations (log `outs_per_stop`). Screenshot during `sit` with bots.

**M3 - Fighting over chairs (1 h).**
Slap wobble + 3-slap rule (`on_slap`), the throw guard, credit tracking, hecklers (`eliminated`, can't hold chairs during stops), fence despawn, Mrs. Okafor refill, tipped chairs stood up.
*Check:* write `lc_tug` and tune `GRIP_N`, `UNSEAT_DIST` and `TUG_MIN` until it passes. Smoke still passes.

**M4 - Twists (1 h).**
Fake stops (+ jump the gun), Biscuit (states from 4.8), per-round settings (2.4).
*Check:* write `lc_twists`. Smoke still passes.

**M5 - Small games + big lobbies (45 min).**
Chair-points mode (2.3), joins/leaves mid-round (4.10).
*Check:* write `lc_small` and `lc_round12`. Tune `MUSIC_*` so `lc_round12` lands at 55-75 s.

**M6 - Polish + hand-in (30 min).**
Prompts (6.2), awards (6.4), card text. Re-check that `build_static` has no randomness. Fill in the note at the top of game.gd (what to tune, what's unfinished, which engine asks would help). Take `level.png` (check_game.sh without `--no-shot`).
*Done means:* `tools/check_game.sh lawn_chairs` ends with **READY FOR REVIEW**, all 5 labs print their LAB line with no FAIL, and only `games/lawn_chairs/` has changed. Commit on your branch. Don't push.

### Tuning table (start values)

| Const | Start | Turn it up if... |
|---|---|---|
| `MUSIC_FIRST` / `MUSIC_NEXT` / `MUSIC_R3` | 6-9 / 4-7 / 3-6 s | rounds feel rushed |
| `HUSH` | 0.7 s | fakes are too easy to read |
| `SIT_WINDOW` | 3.0 s | tugs never finish before the check |
| `REVEAL` | 1.5 s | people can't see who went out |
| `SIT_R` | 1.4 m | sitting feels fiddly |
| `GRIP_N` | 330 N | seats get stolen too easily (keep it below 420) |
| `UNSEAT_DIST` | 0.75 m | sitters pop off from bumps |
| `TUG_MIN` | 0.8 s | grab-and-throw still feels cheap |
| `SLAPS_TO_UNSEAT` / `SLAP_WINDOW` | 3 / 2.5 s | slapping feels useless (lower the count) |
| `FAKE_P` | 0.15 / 0.30 / 0.40 | nobody ever falls for it |
| `DOG_SPEED` / `DOG_DRAG_SPEED` | 6.5 / 3.2 m/s | Biscuit never gets a chair home |
| `REFILL_MAX` | 2 | hecklers empty the yard too easily |
| `POINTS_TO_WIN` | 3 | 2-player rounds are too short or too long |

### Code layout hint (one file, about 600-800 lines)
```
META, constants
_init, build_static
# round machine: setup_round, round_tick (stage switch), _start_music, _stop, _check, _reveal_end, _finish
# chairs: _spawn_ring, _chairs_in_yard, _fold_extras, _refill, _upright_all, _over_fence
# sitting: _try_sit, _seat, _unseat, _grip_tick, _throw_guard, on_slap
# hecklers, fakes, Biscuit (_dog_tick)
# client: _process (radio → music / notes), prompt_for
# hud(), round_lines, timeout_winners, extra_results
# bots: bot_input; labs: _lab_tick per lab, _lab_force
```
