> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# BIG RICK — Unity Port Notes

> Co-op boss-fight add-on game at `games/big_rick/`. 2–16 players, three courses, ~3.5 min.
> Design: `docs/designs/boss_fight.md` (section 2). This document maps everything to what a Unity/C# port must reproduce.

---

## 1. Summary

**What the players do:** Everyone throws food (burgers, hot dogs, watermelons, etc.) into the mouth of an 8.4 m tall giant ("Big Rick") until his AWAKE bar reaches 0 %. He fights back with spatula swats, burp blasts, stomps, grabs, belly flops, and a cannonball wave. In MAIN COURSE players also pump beer kegs and hose beer into Rick's mouth to fill a WOBBLE bar; when WOBBLE is full Rick tips over for a 6-second window. In DESSERT the birthday cake appears and 2–4 players must carry it to Rick's lap to finish him.

**Win condition:** Reduce AWAKE from 100 to 0 before DESSERT's clock (75 s) runs out. The match always plays three courses (APPETIZERS → MAIN COURSE → DESSERT). Courses 1 and 2 end early when AWAKE drops below their notch (66 %, 33 %). The only loss is running out of time in DESSERT.

---

## 2. Files and Their Roles

| File | Role |
|---|---|
| `games/big_rick/game.gd` | The entire game. Extends `scripts/modes/round_mode.gd`. Contains META, tuning constants, level building (build_static), round-machine hooks (server_start, setup_round, round_tick, server_tick), Rick's AI state machine, food system, keg/beer/WOBBLE system, DESSERT attacks, cake finale, bots (bot_input), labs, and all RPC/sync functions. (~3 800 lines) |
| `games/big_rick/rick.gd` | Big Rick's visual body: a Node3D built identically on every peer. Handles skeleton pose animation, mouth/hand/world-position queries, procedural sway/jiggle, and the bone-index cache. Server drives position + yaw; clients follow a synced entity's flags. (~307 lines) |
| `games/big_rick/boss_bar.gd` | Client-only CanvasLayer. Draws the orange AWAKE bar with notch marks, yellow WOBBLE bar, course label, and "MAD AT YOU" pill. Receives a synced dict from the server via `feed()`. (~93 lines) |
| `games/big_rick/make_sounds.sh` | ffmpeg script that synthesises Rick's voice lines as .ogg files (burp, hiccup, laugh, chew, blegh, snore, sizzle, whoa, stomp, inhale, gulp). |
| `games/big_rick/*.ogg` | 11 voice-line files: burp, hiccup, laugh, chew, blegh, snore, sizzle, whoa, stomp, inhale, gulp. Each is a pitched stock fallback if the raw file is missing. |
| `games/big_rick/level.png` | Vote-menu screenshot (taken by check_game.sh). |
| `games/big_rick/*.uid` | Godot-internal unique IDs for rick.gd, boss_bar.gd, game.gd, level.png. Not needed in Unity. |

---

## 3. Server-Side State

### Match-level
| Variable | Type | Description |
|---|---|---|
| `total` | float | Total AWAKE units (HP) for the current crew size. Scales as `200 * (n/2)^0.76`. |
| `awake` | float | Current AWAKE (0 = dead). Carries across courses. |
| `_match_t` | float | Seconds since match start. |
| `_won` | bool | Whether the crew has won. |
| `_finish` | String | "food" / "cake" / "" (how the match ended). |
| `dealt`, `mouth_hits`, `long_shot`, `hero`, `friendly`, `medic`, `downs`, `mad_s`, `burped`, `wipes`, `rescues`, `eaten`, `fed_friend`, `poured`, `face_slaps`, `tips`, `chugged`, `cake_boss` | per-player dicts | Results tracking (fame/shame awards). |
| `_food_max` | int | Peak number of loose food props this match. |

### Rick's AI brain
| Variable | Type | Description |
|---|---|---|
| `_st` | String | State: "idle", "tell", "recover", "laugh", "lift", "chew", "tipped", "chug_walk", "chug", "flop_lie", "cannon_run", "cannon_air", "pool_sit", "finale_walk", "finale". |
| `_st_t` | float | Seconds since entering `_st`. |
| `_atk` | Dictionary | Current attack payload: `{id, T, tgt, rec, yaw, c, c2, keg, from}`. |
| `_cool` | float | Cooldown before next attack (decreases each course). |
| `_target` | int | Peer ID of Rick's aggro target. |
| `_yaw` | float | Rick's facing angle (radians). |
| `_pose` | String | Current animation pose name, synced via entity flags. |
| `_restart` | int | Restart counter for replaying the same animation clip. |
| `_seen` | Dictionary | Attack IDs already announced this match (first-time callouts). |
| `_last_atk`, `_last_atk2` | String | Prevent three identical attacks in a row. |
| `_attacks_on` | bool | Disabled during mouth-test labs. |
| `_laugh_cd`, `_laugh_pending` | float / bool | Laugh window timer. |
| `_hic_t` | float | Timer for hiccup hop (MAIN COURSE+). |

### Player status
| Variable | Type | Description |
|---|---|---|
| `_down` | Dictionary `{pid → {t, slaps}}` | Players knocked DOWN. `t` counts down; `slaps` counts friend slaps. |
| `_up_t` | Dictionary `{pid → float}` | Grace period before a player can be DOWN'd again. |
| `_held_pid` | int | Peer ID Rick is currently holding. |
| `_eaten_pid` | int | Peer ID Rick is currently chewing. |
| `_spat` | Dictionary `{pid → float}` | Players spat out, awaiting landing DOWN. |
| `_snack_cd`, `_snack_t` | float / Dictionary | Human-snack cooldown (15 s per player cap). |
| `_aggro` | Array `[time, pid, amount]` | Damage events for aggro picking (kept for 8 s). |
| `_ankle_t` | Dictionary `{pid → float}` | Ankle-slap cooldown per player. |
| `_rescuers` | Dictionary | Peers who hit Rick's face during a grab (to trigger a rescue). |
| `_hold` | Dictionary | Grab state: `{t, T, hits, wr}`. |

### Keg / beer system (MAIN COURSE+)
| Variable | Type | Description |
|---|---|---|
| `_hoses` | Array | Spawned hose prop entities (2 max). |
| `_hose_by` | Array `[int, int]` | Which player holds hose 0/1 (peer ID or 0). |
| `_pumping` | Array `[bool, bool]` | Whether pump 0/1 is currently pressed. |
| `_pump_t` | Array `[float, float]` | Last pump-press time per keg. |
| `_psi` | Array `[float, float]` | Pressure 0–1 per keg. Builds while pumped, bleeds after. |
| `_wobble` | float | WOBBLE bar 0–1. Decays at 3 %/s. Full → tips over. |
| `_unmanned_t` | float | Seconds since last person manned a keg. |
| `_chug_cd` | float | Rick's chug cooldown. |
| `_tips` | int | Count of times Rick tipped over. |
| `pumped`, `poured` | per-player | Time spent pumping / WOBBLE poured by each player. |
| `_jobs` | Dictionary | Bot keg-job assignments. |

### DESSERT cake
| Variable | Type | Description |
|---|---|---|
| `_cake` | prop entity | The birthday cake entity (null until spawned). |
| `_finale` | bool | Whether the cake phase has started. |
| `_cake_bad_t` | float | Seconds cake has been out-of-bounds (respawn after 8 s). |
| `_cake_best` | float | Best distance cake got to Rick's lap. |

### Food system
| Variable | Type | Description |
|---|---|---|
| `_food` | Dictionary `{eid → {k, fly, held, by, flip, prev, t}}` | Active food props. `k` = food kind. `fly` = in flight. `held` = grabbed. `by` = who holds it. |
| `_food_order` | Array | Oldest-first for cap eviction. |
| `_food_max` | int | Peak food count. |
| `FOOD` | const Dictionary | Definitions: name, model, mass, damage, visual parts. |
| `_food_cap()` | int | `8 + 2 * crew_size`. |

### Decals (attack tells)
| Variable | Type | Description |
|---|---|---|
| `_decals` | Array | Server-side: `{k, p, yaw, a, b, t, T}`. Clients age and draw them. |
| `_cdec` | Array | Client-side: same + elapsed age. Filtered by age. |
| `_dec_nodes` | Array | MeshInstance3D nodes drawn on client. |

---

## 4. Flow

### Setup
1. `_init()` sets `round_time = COURSE_TIME[0]` (60 s), `cam_dist = 13.0`, `cam_pitch = -12.0`, `spawn_center = (0, 1, 9)`, `kill_y = -8.0` (`game.gd:256-262`).
2. `build_static()` (every peer) builds: ground plane, surrounding houses/trees, four fence walls, a high barrier above fences, a suburban house (`suburban/building-type-c`), a wooden deck (2.5 m high) with stairs, a grill with smoke emitter, two picnic tables with benches, two keg setups (barrel + pump handle + PUMP button + LED), a trampoline, an above-ground pool, a melon cooler, and Rick as a `Node3D` (`game.gd:267-297`).
3. Rick's body is built via `Rick.build(visual)` which: creates a `Tilt` pivot, places the Kenney `characters/character-male-c` model scaled to 8.4 m height and 1.5× width, caches skeleton bone indices, creates an `AnimatableBody3D` with a capsule collider (r=1.45, h=5.0), and on clients attaches belly sphere, apron, cap, nose, cheeks, mouth sphere, glow sphere, and spatula (`rick.gd:90-202`).

### `server_start()`
- Spawns Rick's invisible synced entity: a frozen prop at `RICK_HOME` with `rick: true` flag (`game.gd:471-472`).
- Enables/disables Rick's attacks based on lab mode (`game.gd:473`).
- Spawns lab bots if `Net.lab` starts with `boss_` (`game.gd:475-484`).
- Sets random seed from `--br-seed` arg (`game.gd:487-489`).
- Calls `super.server_start()` which triggers `_next_round()` (`game.gd:491`).

### `setup_round(n)` (per course)
- Sets `round_time` from `COURSE_TIME[n-1]` (60/70/75 s). Short-round mode caps at 12 s.
- On course 1 or fresh match: calculates HP from crew size (`_hp_for(crew_n())`). In `boss_mouth` lab: sets HP to 100 000.
- On course 2+: rescales HP proportionally if crew changed (`_resize_hp`).
- Clears all food props, decals, DOWN state, aggro, Rick's brain state.
- Resets Rick to home position.
- Stocks tables with food (4 per table) and spawns 2 melons on the cooler (`game.gd:583-586`).
- Spawns beer hoses if course >= 2 (`game.gd:607-609`).
- Releases any player Rick was holding/eating (`game.gd:590-595`).

### `round_tick(dt)` (server, every physics frame)
- `_rescale_hp()` — course 1 only: grows HP if new players joined (`game.gd:710-716`).
- `_tick_rick(dt)` — Rick's AI state machine (`game.gd:784-802`).
- `_tick_food(dt)` — food physics, mouth hit detection, boop detection, aim assist (`game.gd:1209-1257`).
- `_tick_supply(dt)` — grill flips (every 6-8 s), table restocking (every 10 s), decal aging (`game.gd:1192-1206`).
- `_tick_players(dt)` — trampoline bounce, ankle-slap aggro, out-of-bounds detection (`game.gd:1365-1389`).
- `_tick_downs(dt)` — DOWN timer, jump-mash reduction, WIPE detection (`game.gd:1039-1068`).
- `_tick_kegs(dt)` — hose holding, spraying, pressure, WOBBLE, tipping (`game.gd:3043-3100`).
- `_tick_spat()` — spat-out players landing DOWN (`game.gd:2947-2958`).
- `_check_snacks()` — human snack detection: players thrown into mouth (`game.gd:2962-2991`).
- Lab-specific tick dispatchers (`game.gd:626-631`).
- **Course-end checks** (`game.gd:639-645): notch triggers `end_round([])` for courses 1-2; 0 AWAKE triggers `_win("food")` in course 3; 10 % AWAKE triggers `_start_finale()` in course 3.

### `server_tick(dt)` (server, every frame)
- Advances `_now`. Calls `super.server_tick(dt)` (round machine timer).
- `_tick_idle(dt)` — Rick between courses or post-match (sleeping or walking off map).
- `_push_rick()` — syncs Rick's position/yaw/pose to the synced entity (`game.gd:1114-1120`).
- `_voice_range()` — boosts voice range for held/eaten players (`game.gd:675-687`).
- `_send_status()` — throttled (4 Hz max) status dict to clients (`game.gd:1477-1485`).

### Match end
- `_win(how)` — sets `_won = true`, zeroes AWAKE, plays heavy impact sound, sets Rick to "out" pose, calls `end_round(everyone())` (`game.gd:743-753`).
- `_match_decided()` returns `round_n >= ROUNDS or _won` — always plays all 3 courses (`game.gd:525-526`).
- `_round_result_text()` returns "BIG RICK IS OUT COLD!" on win or course name on partial completion (`game.gd:533-538`).

---

## 5. Networking (RPCs)

All RPCs are `@rpc("authority", "call_remote", ...)` from server to all clients.

| RPC | Reliability | Direction | Payload | Purpose |
|---|---|---|---|---|
| `_c_status(d: Dictionary)` | `unreliable_ordered` | Server → All | `{aw, c, ph, el, dn, ag, st, wb, held, eat, hb, pu, pr, kg, fin, won}` — AWAKE fraction, course index, phase, elapsed time, DOWN pids, aggro target, Rick's state, WOBBLE, hose holders, pump states, pressure per keg, hose presence, finale flag, win flag. | Boss bar + client visual sync. Throttled to ~4 Hz (changes only). (`game.gd:1488-1499`) |
| `_c_decal(k, p, yaw, a, b, T)` | `reliable` | Server → All | `{kind, position, yaw, size_a, size_b, duration}` | Attack tell / landing ring ground marks. Reliable because missing a tell would be unfair. (`game.gd:1503-1505`) |
| `_c_sound(event, pos, size, pitch)` | `unreliable` | Server → All | `{sound_event, position, size, pitch}` | Generic sound trigger. (`game.gd:1508-1510`) |
| `_c_sfx(sname, pos, pitch, fallback, fb_pitch)` | `unreliable` | Server → All | `{ogg_name, position, pitch, fallback_name, fallback_pitch}` | Rick's voice lines. Loads .ogg bytes on first call, caches in `_streams`. Uses 6 pooled AudioStreamPlayer3D instances with 90 m max distance. (`game.gd:1519-1543`) |
| `_c_hop(amount)` | `unreliable` | Server → All | `{hop_metres}` | Rick's hiccup hop visual. (`game.gd:1546-1549`) |
| `_c_shake(amount, at)` | `unreliable` | Server → All | `{intensity, world_position}` | Camera shake. Client applies `h_offset`/`v_offset` jitter on camera. (`game.gd:1553-1558`) |
| `_c_clear()` | `reliable` | Server → All | (none) | Clear all decals between courses. (`game.gd:1561-1563`) |
| `_c_jiggle(amount)` | `unreliable` | Server → All | `{kick_strength}` | Rick's belly jiggle spring. (`game.gd:1566-1569`) |

### Entity sync (Rick)
Rick's body is synced as a **normal frozen prop entity** (`game.spawn("prop", ..., {"rick": true, "frozen": true, "nograb": true, ...})` at `game.gd:471`). On the wire:
- **Position**: set every frame in `_push_rick()` (`_rent.global_transform = Transform3D(Basis(Vector3.UP, _yaw), rick.global_position)` at `game.gd:1119`).
- **Pose + restart**: packed into entity `net_flags` (`_rent.state = Rick.pose_id(_pose) | ((_restart & 7) << 5)` at `game.gd:1120`). Client reads via `rick.follow.net_flags` in `_follow_rick()` (`game.gd:1656-1666`).
- **Pose name → int**: `POSE_NAMES` array index (25 entries) stored in lower 5 bits; restart counter in upper 3 bits. (`rick.gd:205-210`)

### Hose entity sync
Hoses are spawned as regular props with `"tool": "hose"` and `"beer": true`. Client-side beer shader swap on first hose (`game.gd:1632-1642`). The hose `state` field encodes spray angle (0 = not spraying, 1-40 = spray angle bins).

---

## 6. Physics and Entities

### Rick's collider
- **AnimatableBody3D** with a **CapsuleShape3D** (r=1.45 m, h=5.0 m), positioned at (0, 2.5, 0.2) relative to the tilt pivot (`rick.gd:118-123`).
- `sync_to_physics = false` — Rick is never a real physics body; his collider is purely for visual/gameplay reference.
- All Rick attacks are **scripted area checks**, not physics contacts (`game.gd:938-945`, `game.gd:952-959`, `game.gd:2801-2816`).

### Rick's skeleton
- Uses Kenney `characters/character-male-c` (farmerA) with `Skeleton3D`.
- Bones cached: all bones from the model (`rick.gd:99-103`).
- Key bones used: `Spine`, `Chest`, `UpperChest` (drunk sway), `Head` (mouth/head world position), `RightHand` (spatula), `Hips` (lap position).
- AnimationPlayer clips looped: `idle`, `walk`, `sprint`, `holding-both`, `sit`, `fall`, `emote-yes`, `crouch`, `crouch-walk` (`rick.gd:26`).
- 25 named poses in `POSES` dictionary, each specifying: animation clip, speed, bend (spine lean), drop (body sink), pitch (body tilt), mouth openness, hold (animation clip stop time), swell (belly inhale), cheeks (chewing). (`rick.gd:32-56`)

### Food props
- Spawned via `game.spawn("prop", ...)` with `"parts"` defining visual + physics shape.
- 7 food kinds: burger (0.6 kg, 4 dmg), hot dog (0.5 kg, 4 dmg), fries (0.5 kg, 4 dmg), donut (0.4 kg, 4 dmg), soda (0.4 kg, 4 dmg), pie (1.5 kg, 5 dmg), watermelon (12 kg, 10 dmg). (`game.gd:131-146`)
- Grill food pool: burger (×3), hot dog (×2). (`game.gd:147`)
- Table food pool: burger, hot dog, fries, donut, soda, pie. (`game.gd:148`)
- Max loose food: `8 + 2 * crew_size`. Oldest non-held food despawned with poof FX. (`game.gd:1139-1158`)

### Kenney models used
- `characters/character-male-c` — Big Rick's base model.
- `suburban/building-type-c` — Rick's house.
- `furniture/table` — Picnic tables.
- `furniture/bench` — Picnic benches.
- `furniture/loungeChair` × 2 — Deck loungers.
- `survival/barrel` — Beer kegs.
- `holiday/lights-colored` — Deck string lights.
- `food/burger`, `food/hot-dog`, `food/fries`, `food/donut-sprinkles`, `food/soda-can`, `food/pie`, `food/watermelon`, `food/cake-birthday` — Food models.
- `holiday/bench` — Picnic benches.

### Other physics objects
- **Hoses**: spawned as `"prop"` with `"tool": "hose"`. Has `spray_points()` method for beer stream cone. Frozen when held. Tether length: 7 m (`game.gd:88`).
- **Cake**: spawned as `"prop"` with mass `40 + 15 * carriers_needed` kg (40/55/70 kg for 2/3/4 carriers). Model: `food/cake-birthday`.
- **Trampoline**: static cylinder (r=2.4 m). Landing checks: `game.gd:1370-1373`.
- **Pool**: 16-segment above-ground pool (r=3.6 m, depth 0.8 m). Cannonball DESSERT hazard.
- **Grill**: 6×1×2.5 m box collider. Smoke emitter (18 particles, 3.5 s life, upward + forward velocity). (`game.gd:327-331`)

### Collision layers / masks
No custom layers used. Relies on default Godot physics layers and prop collision settings.

---

## 7. Player Input

### Standard controls (from MINIGAMES.md)
| Placeholder | Keyboard | Controller | Used in big_rick |
|---|---|---|---|
| {move} | WASD | left stick | Walking, keg hose movement |
| {jump} | Space | A | Jump, trampoline, dodge cannonball wave, mash while DOWN |
| {grab} | hold left click | hold RT | Pick up food, hold keg hose, hold cake, work keg PUMP button |
| {slap} | right click | RB | Throw food (held), spray beer (while holding hose), slap Rick's face, slap friends awake |
| {use} | E | X | Interact with keg PUMP button (hold) |
| {sprint} | Shift | LB | Sprinting |

### Mode-specific input
- **Keg PUMP button**: world button on each keg. Hold {grab} to pump (builds pressure), or single click for one stroke. (`game.gd:3105-3119`, `game.gd:361-363`)
- **Hose**: grab the hose prop → hold {slap} to spray. Aim with {aim} to control spray direction. (`game.gd:3067-3092`)
- **Ankle slap**: press {slap} near Rick's feet (within 3.4 m) to pull aggro. Checks `b & 4` edge detect. (`game.gd:1376-1380`)
- **Slap revive**: slap a DOWN friend (within 2.2 m) 2 times to revive them. (`game.gd:1075-1085`)
- **Cake carry**: grab the cake (12+ kg), carry to Rick's lap. Requires 2-4 carriers. (`game.gd:1873-1876`)
- **Button bits used**: 1 (jump/mash), 2 (grab), 4 (slap), 8 (use for PUMP button). (`game.gd:1047-1048`, `game.gd:3055`, `game.gd:3067`)

---

## 8. Visuals and Audio

### Visual effects
| Effect | Implementation |
|---|---|
| **Mouth glow** | `MeshInstance3D` with `SHADING_MODE_UNSHADED`, `no_depth_test = true`, emissive yellow. Visible when mouth openness > 0.5. (`rick.gd:187-198`) |
| **Belly swell** | Sphere scale modified by `swell` and `jig` parameters. (`rick.gd:263`) |
| **Cheek bulge** | Sphere scales modified by `cheeks` parameter. (`rick.gd:265-266`) |
| **Ground decals** | `MeshInstance3D` with custom meshes (fan, disc, ring, rect). Red wedge for attack tells, yellow disc for landing rings, dark circle for hand. (`game.gd:1671-1748`) |
| **Dizzy stars** | `Label3D` "*  *  *" over DOWN players. (`game.gd:1791-1808`) |
| **Zzz floating** | `Label3D` "Z" floating up from sleeping Rick after win. (`game.gd:1594-1608`) |
| **Camera shake** | `Camera3D.h_offset` / `v_offset` jitter with decaying trauma. Distance-faded. (`game.gd:1553-1558`, `game.gd:1610-1619`) |
| **Beer shader** | Custom `Shader` with rim lighting, animated UV pattern, alpha blend. Applied to hose `tube.material_override`. (`game.gd:1644-1652`) |
| **Smoke** | `Fx.emitter` on the grill (18 particles, grey, upward velocity, gravity +0.6, damp 0.3). (`game.gd:327-331`) |
| **Splat / poof / splash** | `game.fx()` calls to the global FX system. |
| **Jiggle spring** | Belly jiggle spring: `_jig_v += (-jig * 90.0 - _jig_v * 7.0) * dt; jig += _jig_v * dt`. (`rick.gd:236-237`) |

### Audio
| Sound | Source | Fallback |
|---|---|---|
| burp | `big_rick/burp.ogg` (1.0×) | `steam` (0.3×) |
| hiccup | `big_rick/hiccup.ogg` (1.0×) | `jump` (1.4×) |
| laugh | `big_rick/laugh.ogg` (1.0×) | `oof` (0.65×) |
| chew | `big_rick/chew.ogg` (1.0×) | `splat` (0.5×) |
| blegh | `big_rick/blegh.ogg` (1.0×) | `oof` (0.4×) |
| snore | `big_rick/snore.ogg` (1.0×) | `steam` (0.4×) |
| sizzle | `big_rick/sizzle.ogg` (1.0×) | `steam` (1.4×) |
| whoa | `big_rick/whoa.ogg` (1.0×) | `oof` (0.55×) |
| stomp | `big_rick/stomp.ogg` (1.0×) | `impact_heavy` (0.5×) |
| inhale | `big_rick/inhale.ogg` (0.9×) | `steam` (0.5×) |
| gulp | `big_rick/gulp.ogg` (1.0×) | `oof` (0.45×) |

Voice lines are mapped in `VOICE` dictionary (`game.gd:437-442`). Each entry: `{ogg_name, pitch, fallback_name, fallback_pitch}`.

### Boss bar HUD
CanvasLayer at layer 5 (`game.gd:1495`). Draws:
- Course name + round counter: `"BIG RICK  1/3"` (`boss_bar.gd:64`)
- Orange AWAKE bar with notch marks at 66 % and 33 % (`boss_bar.gd:66-76`)
- Green refill sliver (fade-out) (`boss_bar.gd:68-70`)
- Yellow WOBBLE bar (pulses when > 80 %) (`boss_bar.gd:78-83`)
- "MAD AT YOU" red pill (when Rick targets the player) (`boss_bar.gd:84-92`)

---

## 9. Bots

### Bot AI (`bot_input` at `game.gd:1889-2001`)
Bots play as crew members with a priority job system:

1. **Escape red decals**: If inside an attack tell decal, move away from the center (reaction delay 0.2-0.9 s per bot).
2. **Dodge cannonball wave**: Jump when the wave ring is 0-1.1 m away.
3. **Carry cake**: When `_finale` is true, bots closest to the cake grab it and carry to Rick's lap.
4. **Slap downed friends**: Walk to any DOWN teammate within 8 m and slap them awake.
5. **Work keg jobs**: In MAIN COURSE, the closest free bot takes a hose or PUMP job (max half the crew).
6. **Feed Rick**: Grab nearest food, walk to 6-9 m from Rick, throw at mouth + noise (0.4-1.5 m). Better aim during WIDE OPEN windows.

### Cake crew assignment
`_cake_crew()` (`game.gd:2021-2033`): picks 2-4 nearest live bots to carry the cake (2 for <6 players, 3 for 6-9, 4 for 10+).

### Bot throw accuracy
`_bot_throw()` (`game.gd:2102-2128`): simulates 11 wind-up levels × ~15 camera pitch angles to find the best throw path, then executes. Uses `_human_aims()` for camera-allowed aim vectors (`game.gd:2135-2142`).

### Lab bots
Spawned with peer IDs 900+ in `server_start()` (`game.gd:503-507`). Names: "Bot" + letter index. Colors from HSV hue.

---

## 10. Lab Scenarios

### `boss_mouth` — Feed the giant
- Spawns the host at 5, 8, 12 m and on the deck. Throws burgers at Rick's mouth with and without aim assist.
- Reports: mouth hit rate per distance, body boop rate (belly test), damage dealt, mouth height.
- Pass criteria: 5-9 m ≥70 %, 12 m ≥35 %, belly hits don't count as mouth. (`game.gd:2173-2206`)

### `boss_mouth_reach` — Can people reach his mouth?
- Tests Rick's mouth height in every pose. Sweeps all camera pitches × wind-ups at each distance.
- Reports: `reach_y` (highest throw gets at each distance), `miss` (closest any throw passes), `hit` (mouth hit rate with assist).
- Pass criteria: 5-8 m ≥60 %, 11 m ≥40 %, deck ≥40 %. (`game.gd:2276-2371`)

### `boss_keg` — Beer hose mechanics
- Tests hose reach at 5/8/11/14/17 m distances. Tests tipping speed: small crew (3, no pump), pumped (1 bot on PUMP), crowd (4 players, no pump).
- Reports: which pitches reach the mouth, time to tip over per scenario, max pressure, button press test.
- Pass criteria: all distances reachable; pumped <6 s, small <12 s, crowd <20 s; button works from a click (no pad). (`game.gd:2412-2546`)

### `boss_tells` — Attack tells accuracy
- Fires each attack (swat, burp, stomp, grab, flop, cannon) at 5 bots: 2 standing still in the decal, 2 walking out, 1 outside.
- Reports: tell duration, still-hit rate, walk-hit rate, out-hit rate per attack.
- Pass criteria: all still bots hit, no walkers hit, no out-of-decal bots hit. (`game.gd:2551-2687`)

### `boss_snack` — Grab & Snack mechanics
- Case A: Rick grabs a bot, 2 friends feed his face → he drops the snack.
- Case B: no help → eaten, spat out, lands inside fence, DOWN.
- Case C: a bot throws a friend into the mouth → 12 damage, "Fed a Friend" tally.
- Pass criteria: all three cases behave correctly. (`game.gd:3273-3403`)

### `boss_run` — Full match smoke test
- 3-course match with 4 bots. Reports: notch times, wipes, tips, finish method, food count, HP, result.
- Pass criteria: no script errors, results printed, food stays under cap. (`game.gd:3673-3689`)

### `boss_scale` / `boss_scale_16` — Scale test
- Like `boss_run` but with `--br-crew=N` (default 12, or 16 for `boss_scale_16`). Tests HP scaling across crew sizes.
- Pass criteria: same as `boss_run`. (`game.gd:483-484`)

### `boss_leave` — Mid-match leave
- 4 players; at 3 s into APPETIZERS one leaves. Verifies HP rescales correctly with same AWAKE %.
- Pass criteria: crew decreased by 1, HP matches `_hp_for(new_crew)`, AWAKE % preserved. (`game.gd:3709-3730`)

---

## 11. Port Risks

### 11.1 Rick's skeleton animation system
**Godot-specific**: Rick's body uses Godot 3D `Skeleton3D` with `AnimationPlayer` and `AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL` (`rick.gd:107`). Pose blending is done via `skel.reset_bone_poses()` + `skel.set_bone_pose_rotation()` on three spine bones (`rick.gd:249-257`). The drunk sway is a procedural quaternion applied per-frame.

**Unity port**: Equivalent to `Avatar` + `Animator` + `SetBoneLocalRotation` or `AnimateRootMotion`. The 25 pose dictionary entries each map to an animation clip with speed/bend/drop/pitch/mouth/cheeks overrides. The procedural spine sway (`rick.gd:252-257`) will need to be re-implemented as a blend tree or script-driven bone rotation.

### 11.2 Rick as a non-entity Node3D driven by a frozen prop
**Godot-specific**: Rick is a `Node3D` built in `build_static()` on every peer (`game.gd:293-295`). His position/yaw is synced via a separate invisible frozen prop entity (`_rent`), not as a physics body. The mouth position is computed from the skeleton bones each frame (`rick.gd:281-284`).

**Unity port**: Rick's visual should be a separate GameObject from his network transform. The skeleton bone queries (`mouth_world()`, `head_world()`, `hand_world()`, `lap_world()`) need to map to Unity's `Transform` hierarchy. The "frozen prop entity" sync pattern maps to a NetworkIdentity with a custom NetworkTransform.

### 11.3 Camera shake without engine hook
**Godot-specific**: The mode jitters `Camera3D.h_offset` / `v_offset` directly in `_process()` (`game.gd:1610-1619`). No engine-level shake component is used.

**Unity port**: Use Unity's `Camera.main.transform.localPosition` jitter or the Cinemachine Impulse Library. Must be distance-faded and short (<0.4 s).

### 11.4 Custom beer shader
**Godot-specific**: A hand-written `Shader` with rim lighting and animated UV pattern, applied to the hose tube's `material_override` (`game.gd:1644-1652`).

**Unity port**: Equivalent to a custom Surface Shader or Shader Graph with rim light, UV animation, and alpha blending. Must match the visual closely.

### 11.5 Ground decals (procedural meshes)
**Godot-specific**: Decals are `MeshInstance3D` nodes with procedurally generated `SurfaceTool` meshes (fan, disc, ring, rect) (`game.gd:1754-1787`). They are drawn flat on the ground with a `StandardMaterial3D` (unshaded, alpha transparency).

**Unity port**: Use `Mesh` with `MeshFilter`/`MeshRenderer`, or `Sprite`/`Quad` with a custom shader. The fan mesh (wedge) needs triangulation. Must be distance-culled.

### 11.6 Food aim assist
**Godot-specific**: `_assist()` (`game.gd:1280-1302`) simulates projectile trajectory with gravity and air drag (2.6 s forward, 0.02 s timesteps), finds closest approach to the mouth, then lerps velocity toward the ideal trajectory. Uses a closed-form ballistic solution with drag correction.

**Unity port**: Must replicate the exact physics simulation (gravity -9.8 m/s², drag factor 0.15 per frame). The assist radius is 1.8 m (`ASSIST_R`), strength 0.85 (`ASSIST_K`).

### 11.7 World buttons (keg PUMP)
**Godot-specific**: The keg PUMP uses `scripts/world_buttons.gd` — a screen-space button that projects from a 3D position. Held {grab} on the button triggers `on_hold(pid, bid, dt)` for continuous pumping (`game.gd:3109-3119`).

**Unity port**: Equivalent to a screen-space UI button that tracks a world position. Must support both click (one stroke) and hold (continuous pressure buildup).

### 11.8 Hose spray cone
**Godot-specific**: The hose has a `spray_points()` method that generates a cone of points from the hose's transform. Beer hitting the mouth fills WOBBLE (`game.gd:3172-3196`). The spray angle is controlled by the player's aim Y.

**Unity port**: Must replicate the cone generation and point-in-mouth test. The anchor point and tether length (7 m) need exact replication.

### 11.9 Kenney model dependencies
**Godot-specific**: Rick uses `characters/character-male-c` with a specific skeleton structure (bones: `Hips`, `Spine`, `Chest`, `UpperChest`, `Head`, `RightHand`). The model is placed and scaled via `Models.place()` (`rick.gd:94`).

**Unity port**: Must import the same `.glb` file with the same skeleton hierarchy. Bone names must match exactly for `rick.gd`'s bone queries to work. The `Models.place()` scaling logic must be replicated.

### 11.10 HP scaling formula
**Godot-specific**: `_hp_for(n) = 200 * (max(n, 2) / 2)^0.76` (`game.gd:705-706`). This is a non-linear curve tuned so 2 players = 200 HP, 4 = 339, 8 = 575, 12 = 780.

**Unity port**: Simple to replicate but must use the exact formula. The `HP_SCALE` constant (1.0) is a tuning knob (`game.gd:57`).

### 11.11 Lab infrastructure
**Godot-specific**: Labs use `Net.lab` string to dispatch to lab-specific tick handlers (`_lab_mouth`, `_lab_reach`, `_lab_keg`, etc.). They spawn bots with peer IDs 900+ and inject input via `game.inputs[pid]`. Results are printed via `lab_report()`.

**Unity port**: Labs rely on the `--lab=<name>` command-line flag and the `Net.lab` global. The input injection pattern (`game.inputs[pid] = {...}`) must be replicated. `lab_report()` prints structured JSON.

### 11.12 Audio streaming
**Godot-specific**: `.ogg` files are loaded via `FileAccess.get_file_as_bytes()` + `AudioStreamOggVorbis.load_from_buffer()` (`game.gd:1524`). Pooled via 6 `AudioStreamPlayer3D` instances with `unit_size = 14.0` and `max_distance = 90.0` (`game.gd:1532-1537`).

**Unity port**: Load `.ogg` as `AudioClip` from `Resources` or `Addressables`. Use `AudioSource` pooling. `max_distance` maps to Unity's `AudioSource.maxDistance` (90 m). `unit_size` is Godot-specific proximity falloff.

### 11.13 Round machine integration
**Godot-specific**: Extends `round_mode.gd` which handles countdowns, timers, round wins, match decisions, overtime, and smoke tests. The Co-op format is treated as Free-for-all by the base class (ends at 2 round wins), so big_rick overrides `_match_decided()` to always play all 3 courses (`game.gd:525-526`).

**Unity port**: The round machine needs to be ported or replaced. Key overrides: `_match_decided()`, `_next_round()`, `_round_result_text()`, `timeout_winners()`, `setup_round()`, `round_tick()`.
