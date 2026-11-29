# SmuckoDome grab / carry / place / throw: design review

This is the answer to the review request in `fable_grab_review.md`. It follows the output format in section 10 of that brief.

**How to read it.** I only saw the code in the brief (`player.gd` excerpts, `prop.gd` smoothing, `hand_fx.gd`). Anything about the client input code, the snapshot code, or the mode scripts is an assumption, and section 0 lists the ones to check before starting. Every number here is a starting value chosen by reasoning from the code, not by playing the game; section 5 lists what a human playtest has to confirm.

---

## 0. Check these assumptions first

| # | Assumption | Why it matters |
|---|---|---|
| A1 | Client puppets have no collision (`collision_layer = 0`, `collision_mask = 0` in `prop.gd`), so a client cannot raycast against props today. | "Run `place_plan` on the client" (M0 item 1) does not work as written. Bridge's client ghost works only because it uses socket positions, not physics queries. Change 8 fixes this. |
| A2 | Static level geometry exists with collision on clients (levels are built in code on both sides). | Client-side ghost, pick and arc all need it. If statics are server-only, build them on clients too. |
| A3 | Inputs are sent unreliably and the server keeps only the latest dictionary per peer (`game.inputs[peer_id]`). | Short taps can be lost or stretched. Change 2. |
| A4 | The server never learns the camera position, only the aim direction `a`. | All server rays start at the chest or "eye", not at the camera. Change 3. |
| A5 | The developer usually plays on the server PC or LAN, at ~0 ms ping. | The developer cannot feel what the friends feel. Change 1. |

---

## 1. Executive summary

1. The biggest remaining feel problem is not in grab code: every action is shown after roughly ping + 33 ms snapshot wait + ~55 ms smoothing, so at 80 ms ping the player sees results ~170-200 ms late.
2. The developer hosts the server and plays at ~0 ping, and bots use the legacy path, so the human path under real latency has effectively never been tested. Build a fake-lag switch and a human-path replay lab first.
3. Tap vs hold and throw wind-up are timed on the server from unreliable input, so jitter turns taps into holds (the thing drops) and shifts throw distance by up to ~1 m. Time them on the client.
4. Picking and placing rays start at the chest, but the player aims with a third-person camera and no crosshair. Add a crosshair dot, send the camera origin, and let the client choose the target.
5. Carry is too soft for light things and collapses for 30-40 kg things, because gravity support and the spring share one 420 N cap. Retune by weight class.
6. Placement has real bugs: tap-place teleports a too-heavy couch 3 m, places through fences, and rips a co-carried object out of friends' hands. A red ghost drops the object.
7. Move ghost, grab highlight and throw arc to the client (zero latency), and commit placements optimistically with server validation. Sockets commit by ID, which makes them immune to latency.
8. M0 is mostly right, but one item is wrong (a 100 ms buffer on the local player adds lag where it hurts most) and it leaves out input, carry, throw and latency entirely.
9. For the mech game, "perfect" means: ghost on the same frame as the camera, commit equals ghost, no accidental drops, one-action undo, and a visible snap within 100 ms at any ping.
10. Order: test infrastructure and bug fixes, then client-side feedback, then carry and throw tuning, then the unified snap module. Port Siege to it before Bridge.

---

## 2. Prioritised change list

Ordered by impact per effort. Effort: S = under a day of agent work, M = a few days, L = a week or more.

### Change 1. Fake lag and a human-path lab (S-M)

**Problem.** Assumption A5. Also `scripted = not inp.has("r")` sends every bot and lab down `_grab_candidate_legacy`, `_throw_legacy` and the old carry order, so automated tests do not cover tap-to-keep, charged throws, or the ghost.

**Change.**
- Add a debug option `--fake-lag=<ms>,<jitter_ms>,<loss_pct>` that delays and drops packets in both directions (a delay queue on input send and on snapshot/RPC receive). Presets: `0,0,0`, `60,10,1`, `120,25,2`.
- Add an input-replay lab that feeds recorded or scripted human-style input (with `r` present, so `scripted` is false) through the same fake-lag queue.
- The developer plays every change in this list at `120,25,2` before calling it done.

**Test.** Human: at 120 ms the game should feel as it does for the furthest friend. Automated: a replay of 200 tap-grabs with press lengths of 80-250 ms must produce 200 "kept" grabs at every preset (it will fail before change 2).

### Change 2. Loss-proof button edges, client-timed tap and wind-up (S)

**Problem.** `pressed := b & ~prev_buttons` only sees the latest packet. Two packets in one server tick, or one lost packet, can hide a tap. `grab_time > TAP` and `charge += dt` are measured on the server, so jitter of 1-2 ticks changes the result. A 0.28 s tap that arrives as 0.32 s becomes a hold and the object drops on release. That reads as "I grabbed it and it fell".

**Change.** Add three fields to the input dictionary, sent every frame:

```gdscript
# client
"pc": int   # 4-bit press counters packed: grab | throw<<4 | use<<8 | jump<<12 | rotate<<16 (each wraps mod 16)
"gd": int   # length of the current or last grab press, in ticks, saturating at 255
"td": int   # length of the current or last throw press, in ticks, saturating at 255
```

```gdscript
# server, replaces `pressed`
func _edges(inp) -> int:
    var pc: int = inp.get("pc", _last_pc)
    var out := 0
    for i in 5:
        var n := ((pc >> (i * 4)) - (_last_pc >> (i * 4))) & 15
        if n > 0: out |= BTN_BIT[i]      # handle one press per tick; queue extras for the next tick
    _last_pc = pc
    return out
```

- Tap vs hold: on the grab release edge, read `gd`. If `gd <= 21` ticks (0.35 s) it was a tap, so `grab_mode = 3` even if the server had already moved to mode 2.
- `TAP`: 0.3 s to **0.35 s**. A slow tap that keeps the object is harmless; a slow tap that drops it is the bug.
- Throw: on the throw release edge, `charge = td / 60.0`, clamped to the server's own measurement + 0.1 s.
- Players, ropes (`haul`), tools and anything heavier than the grabbers can lift are always hold mode (never mode 3).

**Touches.** `_server_step` (edge detection, mode 1 to 3 transition, charge), client input sender.

**Test.** The replay from change 1 passes at all presets. Throw-distance spread for a fixed 0.4 s wind-up at `120,25,2` drops below 0.15 m.

### Change 3. Crosshair dot and the true camera ray (S)

**Problem.** `place_plan` casts from `global_position + UP * 0.5` and `_grab_candidate` measures angles from the chest. The player aims with an orbit camera behind and above the body, so the ray the server uses is not the ray through the screen centre. There is no crosshair, so the player cannot see the centre either.

**Change.**
- Draw a 4 px dot at screen centre. It grows to a small ring while a grab candidate exists and turns into the ghost colour while placing.
- Send the camera origin as input field `"o"`. Server rejects it if it is more than 8 m from the player and falls back to the chest.
- Every aim ray (pick, place, throw landing) starts at `o` along `a`. Reach is still measured from the chest.

**Touches.** `_server_step` (read `o`), `_grab_candidate`, `place_plan`, HUD.

**Test.** Human: the ghost and the grab marker sit under the dot at every camera pitch. Automated: for 100 random camera poses, the planned position projects within 10 px of screen centre.

### Change 4. Bug fixes in today's rules (S)

Each one is a few lines. All verified by reading the code in the brief.

| Bug | Where | Fix |
|---|---|---|
| **Teleport-carry.** Tap-keep a 100 kg couch you cannot lift, aim 3 m ahead, tap: `set_down` teleports it. Repeating this beats carrying it. | `can_place` | Return false unless `t.mass * 9.8 <= total strength of grabbers` and the grab point is within 0.6 m of the hold point. |
| **Co-carry rip.** `set_down` releases every holder, so one player's tap takes a shared couch out of friends' hands. | `can_place` | Return false when `grabbers > 1`. |
| **Place through fences.** `place_plan` checks free space at the target but not the path to it. This matters in Fire Wars. | `place_plan` | Ray from chest to the planned centre; if it hits a static body, `ok = false` with reason "blocked". |
| **Sprint counts as a catch.** `_flying_at_me` uses relative velocity, so sprinting (8 m/s) at a still object triggers the catch poof, `on_catch`, and the reach bonus. | `_flying_at_me` | Also require `c.linear_velocity.length() > 2.5`. |
| **Slow lobs are not catchable.** The threshold is 5 m/s relative; a lobbed ball often arrives slower. | `_flying_at_me`, `_grab_candidate` | Threshold 5.0 to **2.5 m/s**; catch reach bonus 0.6 to **1.0 m**; only when time to closest approach is under 0.3 s. |
| **Grab during wind-up places the object.** In mode 3 with `charge >= 0`, `pressed & 2` calls `put_down`. | `_server_step` | If `charge >= 0` and grab is pressed, set `charge = -1` (cancel the throw) and do nothing else. |
| **Silent grip loss.** `_carry` releases past `slack` with no feedback. | `_carry` | Send a "pop" sound and a short "Lost grip" prompt to the holder. |
| **Grabbed players are helpless for 5 s.** | `_carry`, `PLAYER_GRAB_LIMIT` | 5.0 to **3.5 s**; show the victim "MASH [jump]" with a bar; 2 s grab immunity after escaping. |

**Hooks** (M0 item 8) belong here too, since they are small: `on_grab(player, t)` at the end of `_grab`, `on_release(player, t, thrown)` in `_release` and `throw`, and call `on_use_held` whenever the mode defines it, before the `allow_tape` check.

**Test.** One automated case per row.

### Change 5. Red never drops; hold to drop (S)

**Problem.** `put_down` on a red ghost calls `_release`. The player meant "put it there" and got "drop it here".

**Change.**
- Tap on red: keep holding, play a "bonk", flash the ghost, show a one-word reason by the crosshair ("Blocked", "Too far", "No room").
- New drop gesture without a new button: in mode 3, **hold grab for 0.4 s** to let go at your feet, with a small radial fill at the crosshair. A quick-tap throw remains the gentle toss.
- Prompt row while holding: `[LMB] Place   hold: Drop   [RMB] Throw   [Q] Rotate`.
- Add hysteresis so the ghost does not flicker at the edge of fitting: go red immediately, go green only after 3 consecutive OK frames.
- Colour is not enough for colour-blind players: the red ghost also gets a hatch pattern or an X.

**Touches.** `put_down`, `_server_step` (mode 3 branch), `hand_fx.gd`.

**Test.** Automated: 100 taps on a red ghost produce zero releases.

### Change 6. Holder and held object stop fighting (S)

**Problem.** The hold point is fixed at `facing * 0.9 + UP * 0.45`. A large object pulled to that point overlaps the holder's capsule and they push each other. A thrown object can clip the thrower. Aim pitch does not move the object, so lifting something over a fence or onto a truck bed is not possible on purpose.

**Change.**
```gdscript
# on _grab
add_collision_exception_with(t); t.add_collision_exception_with(self)
# on _release / throw: remove both exceptions after 0.3 s (timer), not immediately

# in _carry
var depth := local_box(t).size.z * 0.5                      # half-depth along facing, after yaw
var dist := clampf(0.45 + depth + 0.15, 0.7, 1.6)
var lift := clampf(aim.y, -0.5, 0.9) * 0.9                  # look up to raise, down to lower
var hold := global_position + facing * dist + Vector3.UP * (0.45 + lift)
```
- In mode 3 (kept), light objects ease `grab_local` toward the centre of mass over 0.15 s, so the object sits centred in the hands. In mode 2 (hold), keep the surface grab point, which gives the Human: Fall Flat "hanging on" feel.

**Touches.** `_grab`, `_release`, `throw`, `_carry`.

**Test.** Human: carrying a chair while walking backwards no longer shoves you. Automated: holder speed with a 1 m box in hands is within 5% of holder speed with a 0.2 m box of equal mass.

### Change 7. Retune the carry spring by weight class (S-M)

**Problem.** Today: stiffness `120 * m`, damping `18 * m`, so natural frequency is ~11 rad/s with a damping ratio of 0.82, for every mass. That is soft and slow for a burger. Worse, `f.limit_length(strength())` caps the spring and the gravity support together. A 35 kg object needs 343 N just to stay up, which leaves ~77 N (2.2 m/s² of acceleration) to move it. It sags and drags. Also, speed is `* 0.7` for anything held, even a 1 kg burger, and sprint is disabled.

**Change.** Apply gravity support separately, then cap only the spring.

```gdscript
var cap_total := 0.0   # sum of strength() over all grabbers of t
var support := minf(m * 9.8, cap_total) / n            # each grabber's share of the weight
var wn := 24.0 if m < 8.0 else (16.0 if m < 25.0 else 10.0)
var spring := (hold - gp) * (wn * wn * m) - rel * (2.0 * wn * m)     # critically damped
spring = spring.limit_length(maxf(strength() - support, strength() * 0.25))
t.apply_force(spring + Vector3.UP * support, r)
apply_central_force(-(spring + Vector3.UP * support) * 0.5)
```

| Class | Mass | Spring `wn` | Move speed | Sprint | Feel target |
|---|---|---|---|---|---|
| Light | under 8 kg | 24 rad/s | x1.0 | yes | Glued to the hands |
| Medium | 8-25 kg | 16 rad/s | x0.85 | no | Slight sway on turns |
| Heavy | 25 kg up to what the grabbers can lift | 10 rad/s | x0.6 | no | Swings, lags, needs care |
| Overweight | more than the grabbers can lift | drag mode | x0.4 | no | Slides along the ground |

- **Drag mode:** horizontal force only, hold point at ground height + 0.3 m, top speed 1.5 m/s. A solo player can shuffle a couch slowly, which is funnier and clearer than a couch that does not react.
- **Heavy feedback:** the grab marker shows person icons for how many carriers are needed (`ceil(m * 9.8 / STRENGTH)`), filled for each current grabber. Strain animation and a grunt when overweight.
- These spring values are stable at 60 ticks/s (`wn * dt = 0.4`).

**Touches.** `_carry`, `_server_step` (the `spd` line), grab marker UI.

**Test.** Human: a burger part feels attached; a 35 kg armchair is carryable alone but swings; a couch drags alone and lifts with two. Automated: after a 90° turn in 0.2 s, a 2 kg object settles within 5 cm of the hold point in under 0.2 s; a 35 kg object stays at least 0.3 m above the floor while walking.

### Change 8. Query-only collision on client puppets (S)

**Problem.** Assumption A1. Without this, changes 9, 10 and 11 cannot run on the client.

**Change.** Give every prop and player puppet a collision layer used only for queries (for example layer 10), with mask 0. Nothing collides with it; client raycasts and shape casts can see it. Client-side queries then use mask `1 | (1 << 9)`.

**Test.** Automated: on a client, a ray at a puppet returns that puppet. Frame time with 100 puppets changes by less than 0.3 ms.

### Change 9. Client-side pick with ray-first targeting, outline and stickiness (M)

**Problem.** The candidate is computed on the server and comes back through `net_flags` at 30 Hz, so the marker trails the camera by the full latency. The player presses grab on what the marker showed, and the server grabs what it thinks now. Scoring uses distance to the centre minus `_size_of` (default 0.5), so a 2 m plank or couch is "out of reach" when you touch its end, and looking at its end scores as a wide angle.

**Change.** The client picks every frame and sends its choice. The server validates.

```gdscript
# client, every frame (uses change 8)
func pick() -> Node:
    var chest := my_pos + Vector3.UP * 0.3
    # 1. Ray from camera through screen centre.
    var hit := ray(cam_origin, cam_fwd, cam_dist + REACH + 1.0)
    if grabbable(hit) and near_dist(hit.collider, chest) <= REACH: return hit.collider
    # 2. Forgiving: sphere-cast, radius 0.35 m, same ray.
    hit = sphere_cast(cam_origin, cam_fwd, 0.35, cam_dist + REACH + 1.0)
    if grabbable(hit) and near_dist(hit.collider, chest) <= REACH: return hit.collider
    # 3. Fallback: today's scoring, but measured to the nearest point of the collision box.
    for c in nearby(chest, REACH + 1.0):
        var np := nearest_point_on_box(c, chest)
        var d := np.distance_to(chest); var ang := cam_fwd.angle_to((np - cam_origin).normalized())
        if d > REACH or ang > deg_to_rad(60): continue
        score = d * 0.6 + ang * 1.2
    # Sticky: keep the current candidate unless a new one wins by 0.15 for 0.1 s.
```

- The client sends the candidate's entity id as input field `"g"` every frame.
- Server, on grab press: if `g` is valid, grabbable, and within `REACH + 0.8` m of the server-side chest (slack for latency), grab it. Otherwise fall back to the server's own `_grab_candidate`.
- `_grab_candidate` on the server switches to nearest-point distance too, so the fallback agrees.
- Replace the bobbing arrow with a bright outline on the target (the ink-outline shader already exists; thicken and tint it) plus the name prompt. Keep the arrow only for targets that are mostly hidden.
- Frozen bodies are skipped today (`c.freeze`). The mech game needs to grab frozen attached parts, so replace the check with `c.freeze and not c.get_meta("grab_frozen", false)`.
- `REACH` stays 2.0 m.

**Touches.** `_grab_candidate`, `_server_step` (grab branch), `_size_of` (replace with nearest-point distance), client HUD.

**Test.** Lab `place_pick`: 12 props in a 3 x 4 shelf grid at 0.6 m spacing, 200 random aims at a named prop: wrong-pick rate under 2% at all lag presets. Human: in a cluttered aisle, you always get the outlined thing.

### Change 10. Client-side ghost, real mesh, optimistic place (M)

**Problem.** The ghost is planned on the server, sent at 20 Hz, and smoothed again in `hand_fx.gd`, so it trails the camera by ping + up to 50 ms + ~50 ms. It is an AABB box, so a chair's orientation is unreadable. The commit re-plans on the server from the server's later view, so the object can land somewhere other than the ghost.

**Change.**
1. **Plan on the client every frame.** Port `place_plan` to a static function that takes a context (`pos`, `feet`, `cam_origin`, `aim`, `yaw`, `space`) so the client and server run the same code. Remove the ghost from `_send_hand` and the smoothing in `hand_fx._process` (snap the ghost; only ease 60 ms when it jumps more than 0.5 m).
2. **Real mesh ghost.** Clone the prop's visual model with a translucent override material, cached per prop type. Keep the footprint plane.
3. **Commit by RPC.** On tap in mode 3 with a green ghost, the client sends a reliable RPC:
   ```gdscript
   c_place(eid, support_eid, local_xf)   # xf relative to the support body, or world xf if support is static
   ```
   Sending the transform relative to the support body means placing onto a moving truck bed still lands correctly.
4. **Server validation** (`s_place`), in order; any failure rejects:
   - requester holds `eid` in mode 3 and `can_place` is true;
   - planned centre within `PLACE_REACH + 1.0` m of the server-side player (slack covers 150 ms of walking);
   - orientation allowed for this prop (upright unless the prop lists tipped poses);
   - box overlap at the transform is empty (box shrunk 0.04 m, excluding holder and held);
   - something supports it within 0.10 m below;
   - line of sight from change 4.
   
   If only the overlap or support check fails, the server runs its own plan from the same aim; if that result is within 0.5 m of the request, it uses it. Otherwise it sends `c_place_result(eid, false, reason)` and the object stays in the hands.
5. **Optimistic visuals.** On tap the client immediately tweens the held puppet from the hands to the ghost over 0.10 s, plays the snap sound and a small settle bounce (scale 1.06 to 1.0 over 0.12 s), and pins the puppet there for up to `rtt + 0.15` s. On reject it springs back to the hands with a bonk.
6. Humans no longer place through the raw button edge in mode 3; bots keep `put_down`.
7. On flat surfaces, add light magnetism: if the planned yaw is within 12° of an axis of the supporting body, snap to it, so stacked boxes line up.

**Touches.** `place_plan`, `put_down`, `set_down`, `_send_hand`, `_c_hand`, `hand_fx.gd` (`show_hand`, `_process`).

**Test.** Lab `place_latency`: time from camera movement to ghost movement is under one frame at every lag preset. Committed transform equals the ghost within 2 cm in at least 98% of 500 placements on static ground at `120,25,2`. Human: the ghost feels painted on the world.

### Change 11. Throw: client arc, range-linear wind-up, hits that matter (M)

Details and the tuning table are in section 4. Summary of the work:
- Compute the arc and landing ring on the client every frame (same shared-function approach as change 10); remove `arc` from `_send_hand`.
- Use the client-timed wind-up from change 2.
- Map wind-up to speed so that distance grows evenly with time.
- Thrown objects that hit players knock them.
- Assist only toward declared targets.

**Touches.** `throw_velocity`, `throw_landing`, `throw`, `_server_step` (charge), `_send_hand`, `hand_fx.gd`, `prop.gd` (hit detection).

### Change 12. Make your own body and hands feel immediate (M)

**Problem.** The local player is a puppet with exponential smoothing at 18/s (about 55 ms of extra lag on a moving target) fed at 30 Hz. While carrying, the body turns to `aim_flat` on the server, so the held object swings around a moment after the camera does.

**Change, cheapest first.**
1. **Local yaw.** Rotate your own character model to the locally known facing (aim while carrying, move direction otherwise) right away. Cosmetic only; the server body catches up.
2. **60 Hz for what you control.** Send each client its own player and its held object every tick instead of every other tick. That is two entities per client.
3. **Extrapolate instead of trailing** for those two entities: include linear velocity in their snapshot, display `pos + vel * time_since_snapshot`, and raise their smoothing from 18/s to 30/s.
4. **Local hand attach.** While you hold a light or medium object in mode 3, draw it at the hold pose computed locally from your displayed body and local aim (same formula as change 6), blended 70% local and 30% snapshot. Other players still see the snapshot version. On grab press with a local candidate, start this blend immediately and cancel it if the server has not confirmed within `2 * rtt + 0.15` s.
5. **Instant acknowledgement.** Play the grab reach animation, a tick sound and a 1.08 scale pop on the target at the moment of the press, before the server answers.

**Touches.** `_physics_process` (puppet branch), `prop.gd` puppet branch, snapshot sender.

**Test.** Lab: time from camera yaw to held-object yaw on the holder's screen is under 50 ms at `120,25,2` (today it is roughly 250 ms). Human: turning while carrying a box feels like the box is in your hands.

### Change 13. Interpolation buffer for remote entities only (M)

**Problem.** `1 - exp(-18 * dt)` toward the newest snapshot stutters under jitter.

**Change.** Stamp snapshots with the server tick. For **remote** players and props not held by you, keep the last 3 snapshots and render at `server_time - 0.066` s (two snapshot intervals), interpolating between the two that bracket that time; extrapolate at most 0.1 s when a packet is late. Do **not** buffer your own player or your held object; they use change 12.

**Test.** Automated: at `60,25,2`, the frame-to-frame speed variance of a remote prop moving at constant speed drops by at least 5x.

### Change 14. One snap module, sockets, and the mech placing rules (L)

The full spec is section 3. Order of work inside this change:
1. `scripts/snap.gd` with the data model, `plan()` and `commit()`.
2. Port Neighbor Siege's hut slots (players complained about it, and it is the simpler port).
3. Build the mech game on it.
4. Port Duct Tape Bridge last. Its client ghost already works; do not risk it early.
5. Replace `taped_group`'s scan of every joint per body with an adjacency dictionary kept up to date in `game.tape` and `game.untape`.

### Change 15. Movement lead for the local player (M-L, experiment)

Only after changes 1-13, and only if fake-lag play still feels sluggish on plain walking. Full prediction and rollback of a wobbly self-righting rigid body is not worth it for this game. The middle ground is a visual lead:

```gdscript
# client, own player only
var want := move_vec * current_speed                      # from local input
var lead_target := want * minf(rtt * 0.5 + 0.06, 0.15)    # where the server will have put you
lead = lead.lerp(lead_target, 1.0 - exp(-12.0 * dt))
lead = clamp_by_shape_cast(server_pos, lead)              # never lead into a wall
display_pos = extrapolated_server_pos + lead
# lead = 0 while knocked, seated, grabbed, on slippery ground; x0.5 in the air
```
Cap the lead at 0.8 m. Ship it behind a setting and compare with it on and off in a playtest. The risk is a rubbery feel when starting and stopping.

### Change 16. Teaching without a tutorial (S-M)

- **Prompt row** that always shows the verbs available right now, and changes with hand state (empty, holding, winding up).
- **Reason words** on every failure ("Too heavy: needs 2", "Blocked", "Too far").
- **Lobby toys, one verb each, placed in this order from the spawn point:**
  1. A ball dispenser and hoop 4 m from spawn: grab and throw. A counter on the backboard and confetti on a score.
  2. Cornhole: wind-up length. The landing ring is the teacher.
  3. Bowling: looking down to roll.
  4. A moving box and a shelf with a glowing outline of the box: place and rotate. A chime when it lands in the outline.
  5. A couch with a two-person icon and a marked rug: carrying together.
  6. A machine that lobs balls at you: catching.
- **First success of each verb** per session gets one small celebration and the prompt for the next verb.
- **Mode intro card** (3 s) showing only the verbs that mode uses, with the live key or button icons.

---

## 3. "Perfect placing" spec for the mech game

### 3.1 Measurable definition of perfect

| Property | Target |
|---|---|
| Ghost latency | Same frame as the camera, at any ping |
| Commit equals ghost | 100% for sockets (committed by ID) |
| Feedback after tap | Visible snap starts within 100 ms at any ping |
| Wrong socket chosen | Under 2% in the socket lab |
| Accidental drops | Zero: red never drops |
| Undo | One action: grab the part back |
| First-timer build | A 6-part mech in under 40 s without help |

### 3.2 Data model (`scripts/snap.gd`)

```gdscript
# On the thing you build onto (fridge core, and any part that exposes more sockets):
socket = {
  id: int, pos: Vector3, normal: Vector3,   # local; normal points outward
  up: Vector3,                              # local reference direction for roll
  accepts: ["leg"],                         # tags
  roll_steps: 4,                            # 4 = 90° steps, 1 = fixed, 8 = 45° steps
  capture: 0.45,                            # metres from the aim ray
  mirror: int,                              # id of the partner socket, or -1
  occupied_by: eid or 0,
}
# On the part you carry:
plug = { id: int, pos: Vector3, normal: Vector3, up: Vector3, tags: ["leg"] }
```
Attaching aligns `plug.normal` with `-socket.normal`, puts `plug.pos` on `socket.pos`, and rolls about the normal by `roll_index * (360° / roll_steps)`. Side and underside sockets therefore give pitched and rolled parts with no free rotation control.

The assembly is a tree: each attached part stores `parent_eid` and `socket_id`. Connectivity queries are a walk of this tree.

### 3.3 The interaction, step by step

1. **Look at a loose part.** The client pick (change 9) outlines it. Prompt: `[LMB] Grab Lamp`.
2. **Tap grab.** The part is in your hands (mode 3). While held in a build zone it ignores collisions with every assembly and every frozen part ("build hands"), so it cannot knock the mech.
3. **Sockets appear.** Every free socket that accepts one of the part's plugs shows a small pulsing pip, on your screen only. Sockets that cannot take this part show nothing.
4. **Aim near a socket.** Each frame the client finds the compatible free socket with the smallest perpendicular distance from the camera ray, within 3.5 m of your chest:
   ```gdscript
   best = argmin over sockets of dist_point_to_ray(socket_world_pos, cam_origin, cam_fwd)
   captured = best_dist < socket.capture or angle_from_ray < deg_to_rad(6)
   # Hysteresis: stay on the current socket until another is better by 0.15 m, or current exceeds 0.6 m.
   # Mirror bonus: after you attach to socket S, its mirror partner gets -0.2 m on its distance for the next part of the same type.
   ```
   Use the displayed (puppet) transform of the core so the ghost lines up with what you see.
5. **Ghost.** The part's real mesh appears at the exact final transform, green. When the chosen socket changes, the ghost moves there in 60 ms with a soft "clack" and a 30 ms controller rumble. If nothing is captured, the planner falls back to the surface ghost from change 10.
6. **Rotate.** Tap rotate (Q / LT): next roll step on this socket. Hold rotate for 0.3 s: next plug on the part (for parts with more than one way to attach). No new buttons. Optional extra, not required: mouse wheel and d-pad left/right do the same as tap rotate.
7. **Red.** The ghost is red with a hatch and a reason word when: the box at the final transform overlaps a part that is not its parent ("Blocked"), the budget is exceeded ("Too many parts"), or you are beyond 3.5 m ("Too far"). Tapping on red bonks and keeps the part.
8. **Tap grab on green.** The client sends `c_attach(part_eid, target_eid, socket_id, plug_id, roll_index)` reliably and immediately plays the zip (0.10 s), snap sound, bounce, and a small puff at the joint. The pip disappears.
9. **Server check.** Requester holds the part in mode 3; socket exists, is free and accepts the plug; requester is within 4.5 m of the socket (3.5 m reach + latency slack); overlap test passes; budget passes. On success the server computes the transform from the IDs, freezes the part, records it in the tree, and marks the socket occupied. On failure it replies with a reason and the part springs back to the hands on the client.
10. **Two players, one socket.** The first request to reach the server wins. The second gets "Taken!" and keeps the part.

Because the commit carries IDs and not a transform, latency cannot make the result differ from the ghost.

### 3.4 Undo and stealing

- **Undo:** tap grab on an attached **leaf** part of your own mech. It detaches straight into your hands (mode 3) and its socket frees. For 3 s after you attach a part, that part wins the pick whenever it is within 15° of your aim, so "oops" is: tap, tap.
- **Non-leaf parts** bonk, and their children flash, with "Remove the lamp first". This keeps version 1 simple; carrying whole sub-assemblies can come later.
- **Stealing from an enemy mech:** hold grab on a leaf for 0.8 s with a visible ring and a loud ripping sound. Being slapped cancels it. The delay gives defenders a chance and makes theft a readable event.
- **Drop:** hold grab 0.4 s (change 5).

### 3.5 Build phase, test drive, fight

- During the build, attached parts are frozen with collision on. There are no joints.
- Test-drive lever: bake a temporary copy and return to the frozen blueprint on the second pull.
- At fight start, bake each mech into one rigid body (merged shapes, summed mass, recomputed centre of mass), with real joints only for weapons.
- When a part breaks off, its whole subtree in the tree leaves with it and becomes loose props with an outward impulse.

---

## 4. Throw tuning and rules

### 4.1 Wind-up

- `CHARGE_T`: 0.6 to **0.7 s**. Wind-up fills, then holds at full; it does not bounce back.
- `THROW_MIN` 3.5 to **4.0 m/s**, `THROW_MAX` 15 to **16.0 m/s**.
- Speed mapping so that **distance** grows evenly with wind-up time (distance goes with speed squared):
  ```gdscript
  var c := clampf(td / 60.0 / CHARGE_T, 0.0, 1.0)                          # td from change 2
  var speed := sqrt(lerpf(THROW_MIN * THROW_MIN, THROW_MAX * THROW_MAX, c)) * k
  ```
  A side effect is that a quick 0.1 s tap gives ~7 m/s instead of ~5 m/s, so panic throws in fights have some force.
- Once at full wind-up, the player steers the landing ring with camera pitch. That is the precise way to aim, and the prompt should say so: "Hold to wind up, look to aim".
- Keep the +0.35 rad upward tip and the pitch clamp of -0.35 to 1.15 rad.
- Player velocity inheritance: 0.5 to **0.3**, so the client arc matches the server result more closely while moving.
- Grab press during wind-up cancels the throw (change 4).

### 4.2 Table

`k = clamp(sqrt(10 / mass), 0.35, 1.0)` stays as it is. Distances are for a level look, flat ground, no drag.

| Class | Examples | Mass | `k` | Tap (0.1 s) | Full wind-up | Full distance | Spin on release |
|---|---|---|---|---|---|---|---|
| Light | ball, can, burger part, gnome | up to 10 kg | 1.0 | ~7 m/s | 16 m/s | ~17 m | Balls: keep. Others: slow forward tumble |
| Medium | chair, plank, bucket | 10-25 kg | 1.0-0.63 | ~4.5-7 m/s | 10-16 m/s | ~7-17 m | x0.3 of current (as today) |
| Heavy | armchair, mini fridge | 25-43 kg | 0.63-0.48 | ~3.4-4.5 m/s | 7.7-10 m/s | ~4-7 m | x0.3 |
| Players | friends | n/a | 0.75 | ~5 m/s | 12 m/s | ~10 m | Knocked for 1.5 s (as today) |
| Overweight | couch | above what you can lift | n/a | Throw button releases with a 2 m/s shove | n/a | ~1 m | none |

### 4.3 Arc preview

- Computed on the client every frame from local aim, local wind-up and the puppet's velocity, using the same `throw_velocity` and `throw_landing` code as the server. Requires change 8.
- The ring is the main readout. Keep the colour shift with wind-up, and add a "full" pulse and sound at 100%.
- The server uses the client's wind-up time (clamped) and the aim from the release packet.

### 4.4 Assist

- **Declared targets only.** A toy or mode registers targets (hoop, cornhole hole, bowling lane, truck bed, catapult cup) with a radius. If the predicted landing is within `max(0.5 m, 8% of throw distance)` of a target, and the fix needs at most 6% speed change and 3° of direction change, the launch is nudged to hit the target centre. The client shows the nudged arc and the ring turns green, so the assist is visible and never a surprise.
- **No assist toward players** in version 1. Instead, make hits count: for 1.5 s after a throw the object is flagged `thrown`; if it touches a player at more than 6 m/s relative speed and weighs 2 kg or more, the player is knocked for `clamp(mass * speed / 120, 0.3, 1.2)` s with a star effect and a thud. Lighter objects stagger without a knock. Today `knock` only triggers on a 9 m/s change in the victim's own velocity, which light thrown objects never cause. This is probably why Fire Wars was not chaotic.
- The thrower's collision exception lasts 0.3 s after release (change 6), so you cannot hit yourself.

### 4.5 Catch

- Holding grab before the object arrives catches it automatically (already the case).
- Thresholds from change 4: object speed above 2.5 m/s, reach `REACH + 1.0` m, arriving within 0.3 s.
- A catch gets the poof, a sound, and one frame of hit-stop on the catcher's own screen.

---

## 5. Critique of the internal assessment and M0

**What it gets right.** Client-side ghost, real-mesh ghost, red never drops, ray-first picking, the shared snap module, hooks, and the one-rigid-body mech rule. Keep all of them.

**What is wrong or incomplete.**

| M0 item | Issue | Fix |
|---|---|---|
| 1. Client-side ghost | Says "compute `place_plan` on the holder's computer". Client puppets have no collision, so the surface plan cannot run there. | Do change 8 first. |
| 1. Tolerance | "Accepts within a tolerance" is undefined. | Use the validation list in change 10; send transforms relative to the support body. |
| 5. Ray-first picking | Assumes the server can cast the camera ray. It only has a direction. | Changes 3 and 9. |
| 7. Build hands | Too narrow. The holder and held object collide everywhere, not only at build stands. | Change 6 for everyone; build-zone rule on top. |
| 9. 100 ms buffer for props and players | A buffer on the local player and the held object adds 100 ms to the things that already feel late. | Buffer remote entities only (change 13); extrapolate your own (change 12). |
| 10. Labs | Labs run the legacy path with no latency. | Change 1. |
| Gate | "Nobody complains" is not measurable. | Add counters (below). |

**What is missing entirely.** Input loss and server-side timing (change 2), the crosshair and camera origin (change 3), the placement exploits (change 4), a way to drop once red stops dropping (change 5), the carry spring (change 7), all of throwing (change 11), and local responsiveness (change 12).

**Recommended order.**
1. Phase A, safety net and bugs: changes 1, 2, 3, 4, 5, 6.
2. Phase B, zero-latency feedback: changes 8, 9, 10, 12.
3. Phase C, weight and throwing: changes 7, 11, 13, 16.
4. Playtest Bridge, Siege, Fire Wars and Moving Day here, before building more.
5. Phase D, building: change 14, then the mech game.
6. Change 15 only if the playtest still says movement is sluggish.

**Counters to log for the gate** (per player, per match): grabs; grabs released within 0.7 s (likely wrong pick or failed tap); taps on red; server-rejected placements; "lost grip" events; throws and, in lobby toys, landing error; catches. Gate: wrong-pick proxy under 5% of grabs, rejected placements under 2%, and no placing complaints from the friends.

---

## 6. Risks and what a human playtest must confirm

1. **All tuning numbers are untested.** Carry `wn` values, speed multipliers, `TAP` 0.35 s, the 0.4 s hold-to-drop, wind-up 0.7 s, and assist radii came from reading the code. Expose them in one debug tuning panel so they can be changed during a session.
2. **Tap vs hold may still confuse people.** If playtesters still drop things by accident, switch to a mass rule: anything you can lift alone is always "tap to take, tap to place", and only heavy things, players and ropes are hold-to-hang-on. Test this as an A/B before deciding.
3. **Hold-to-drop vs hold-to-hang-on.** Hold means two things depending on hand state. Watch whether new players find the drop gesture without the prompt.
4. **Local hand attach (change 12.4) shows the holder a slightly different position from everyone else.** Watch for hand-offs and steals that look wrong to the holder. If so, lower the blend from 70% to 50%.
5. **Optimistic place and attach rejections.** A snap-back should be rare. If rejections exceed 2% at 120 ms, widen the server slack before touching anything else.
6. **Heavier knock from thrown objects** could make fights frustrating instead of chaotic. Tune the knock formula by watching Fire Wars; the 2 kg threshold is the first thing to adjust.
7. **Does a held object block the view of the ghost?** With a third-person camera a large carried part can cover the screen centre. If it does, render the held object dithered at 50% on the holder's screen while a ghost is showing.
8. **Query-only collision on 100 moving puppets** should be cheap in Jolt, but measure it on the weakest friend's PC.
9. **Assumptions A1-A5.** If any is false, the affected change needs rethinking: A1 affects 8-11, A2 affects 9-11, A3 affects 2, A4 affects 3 and 9.
10. **Porting Bridge to the shared snap module** can regress the one placing system that already works. Keep its old path behind a flag until a playtest confirms the new one.
11. **Player grab limit of 3.5 s with immunity** changes ring-out tactics. Confirm that drag-to-the-edge is still possible in modes that depend on it.
