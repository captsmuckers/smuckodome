# SmuckoDome networking and performance: design review

This answers the review request in `fable_network_review.md` and follows the output format in its section 10. It is written to sit alongside the earlier grab review (`smuckodome_grab_review_feedback.md`); section 3 says where each change lands in that plan's phases A-D, and where that plan should be amended.

**How to read it.** I saw only the code in the brief. Nothing here has been measured; every bandwidth figure is arithmetic from the brief's numbers, and every CPU statement is an estimate. That is why section 2 comes before the changes. Section 0 lists engine behaviours I am relying on from memory that should be checked against the Godot 4.7 docs or source before building on them.

**Update from the owner after this review was written: server bandwidth is not a constraint.** The host has a 5 Gbit/s internet connection and a 1 Gbit/s link to the server. Even the unmodified worst case (about 23 Mbit/s) is a small fraction of that, provided the upload side of the line is also fast (the owner should confirm the upload figure once). Read the rest of this document with these changes in priority:

| Item | New status |
|---|---|
| Change 3, voice speaker cap and 12 kHz mode | **Optional.** Not needed for bandwidth. Keep only the sequence number and the listener jitter buffer (points 3 and 4), which are about audio quality under jitter. A speaker cap may still be wanted later for clarity in a loud lobby; that is a design choice, not a network one. |
| Change 4, binary snapshot format | **Still do it, for different reasons:** the tick stamp is required by changes 6 and 9, and one packet per snapshot instead of four means a single lost packet no longer leaves the world partly updated. The byte saving is a bonus. |
| Change 5, rest rules and one-packet rule | **Keep the rest rules and staggered refresh** (they fix wrong poses after packet loss). The 91-record cap can be relaxed to two packets (182 records) so nothing is ever demoted to 15 Hz. |
| Change 10, HUD and mode-state diet | **Low priority.** Do the end-tick timer because it also makes the countdown smooth; skip the rest unless the counters show a problem. |
| Change 11, compression experiment | **Skip.** Keep the throttle experiment; it is about stutter, not bandwidth. |
| Change 12, per-client congestion response | **Keep as written, as a last resort.** It was always about one friend's weak connection, not the server's. |
| Section 4.2, server upload table | For information only. No longer a constraint. |
| Section 5.1 items 1 and 2 | Replaced below. |
| Everything about latency, stutter, reliable bursts, input, CPU and tools (changes 1, 2, 6, 7, 8, 9, 14, 15) | **Unchanged, and now the whole point.** With bandwidth out of the picture, what friends will notice is lag on their own actions, stutter under jitter, hitches at mode load, and the server being starved of CPU. |

The remaining bandwidth limit is each **friend's** connection. Unmodified, a client in a 12-player room receives up to about 240 KB/s (2 Mbit/s) of snapshots and voice. That is fine on any broadband line, but on weak Wi-Fi the number of packets matters more than the bytes, which is another reason to keep changes 4 and 5.

---

## 0. Check these first

| # | What I am assuming | Why it matters |
|---|---|---|
| V1 | In Godot's ENet peer, `unreliable_ordered` is ENet "sequenced unreliable" (late packets older than the newest on that channel are dropped) and `unreliable` is ENet "unsequenced". | Changes 4 and 3 pick between them. |
| V2 | ENet sequencing is per channel **and per direction**. Client-to-server input and server-to-client snapshots on channel 1 do not interfere with each other. | The brief's worry in pain point 3 is smaller than stated. Only snapshots, HUD and `_c_hand` traffic in the same direction can displace each other. |
| V3 | A reliable RPC on the default channel and an unreliable RPC on channel 1 travel on different ENet channels, so a stalled reliable packet does not hold up snapshots. All default-channel reliable RPCs share one ENet channel and do block each other. | Change 7. |
| V4 | ENet's sender-side packet throttle is on by default: when round-trip time rises, ENet deliberately drops a share of **unreliable** packets before sending. `ENetPacketPeer.get_statistic(PEER_PACKET_THROTTLE)` reads it, `throttle_configure()` tunes it. | A possible hidden cause of stutter for Wi-Fi friends. Change 11. |
| V5 | These APIs exist: `ENetConnection.pop_statistic(HOST_TOTAL_SENT_DATA / HOST_TOTAL_RECEIVED_DATA / HOST_TOTAL_SENT_PACKETS)`, `ENetPacketPeer.get_statistic(PEER_ROUND_TRIP_TIME / PEER_ROUND_TRIP_TIME_VARIANCE / PEER_PACKET_LOSS)`, `ENetMultiplayerPeer.get_peer(id)`, `ENetConnection.compress()`, `PackedByteArray.encode_s16 / encode_u16 / encode_u32 / encode_u8` and the matching `decode_*`. | Changes 1, 4, 11. |
| V6 | A headless Godot server with no frame cap runs its main loop as fast as it can and uses a whole CPU core, including rooms with nobody in them. | Change 2. |
| V7 | Entity ids (`next_id`) stay below 65,536 for the life of a room, or can be reset at mode load. | Change 4 uses 16-bit ids. |
| V8 | No level is larger than 512 m across, and prop `net_flags` fit in 7 bits. | Change 4 position and flag formats. |
| V9 | `build_static()` on clients creates static collision as well as visuals. | Needed by the grab plan's client-side ghost; unchanged here. |

---

## 1. Executive summary

1. The design is sound for 2-6 players. At 12 it will saturate a home upload: about 23 Mbit/s in the worst case, against a line that may offer 10-40.
2. The brief's worst case missed the biggest item. On the results screen everyone hears everyone, so 12 people talking is 12 x 11 x 8.7 KB/s, about 9 Mbit/s of voice alone.
3. Cap voice at the 4 loudest speakers per listener. It is a small change and removes up to 6 Mbit/s.
4. Replace the 36-byte snapshot record with a 13-byte one and never let a snapshot exceed one packet. Worst-case snapshot upload falls from 13.5 Mbit/s to under 4.
5. After both, 12 players need about 4 Mbit/s typically and 7.5 at worst. A measured upload of 12 Mbit/s is enough; 20 is comfortable.
6. Stutter comes from having no time buffer, from smoothing on the 60 Hz physics tick instead of the render frame, and possibly from ENet's own throttle. Fix with tick-stamped snapshots and a 50-150 ms adaptive buffer for remote entities.
7. The local player, held object and the vehicle you are driving stay off that buffer and get 60 Hz updates with velocity, as the grab plan says. Add the vehicle to that list.
8. Mode loads send 30-110 separate reliable spawns to every client in one tick. Batch and pace them, and split reliable traffic across three channels so a spawn burst cannot delay game events.
9. Server CPU is probably fine today but unmeasured. The likely real problems are an uncapped headless loop, idle rooms burning cores, and the developer's own games starving the server.
10. Build the counters and overlay first. Every number in this document should be replaced by a measured one before the larger changes start.

---

## 2. Measure first

Build this before any change in section 3. It belongs in grab plan Phase A, next to `--fake-lag`.

### 2.1 Server counters (always on, cheap)

Collected per room, written once a second to `netlog_<port>.csv` and sent to clients in a 1 Hz stats packet.

| Counter | How | Notes |
|---|---|---|
| Wire bytes and packets out, in | `host.pop_statistic(...)` once a second (V5) | The only true on-the-wire number. |
| Bytes out per message type | Wrap `_bcast` and every `rpc_id` send in one helper `net_send(kind, pid, method, args)`. For `PackedByteArray` payloads add `size() + 12`. For Variant payloads add `var_to_bytes(args).size() + 8`, but only when `--netstats` is on, because that costs CPU. | Kinds: `snap`, `own`, `hud`, `hand`, `voice`, `spawn`, `event`, `mode:<name>`. |
| Per peer: ping, ping variance, loss, throttle | `peer.get_peer(pid).get_statistic(...)` (V5) | Throttle below 32 means ENet is dropping unreliable packets on purpose (V4). |
| Tick time | `Time.get_ticks_usec()` around each section of `game.gd._physics_process`, plus one total per player `_server_step` | Sections: `players`, `mode`, `tape`, `falls`, `snapshot`, `hud`, `voice`. Keep average, max and 99th percentile per second. |
| Physics | `Performance.get_monitor(TIME_PHYSICS_PROCESS)`, `PHYSICS_3D_ACTIVE_OBJECTS` | Active objects tells you whether props are sleeping. |
| Tick interval jitter | Difference between consecutive tick start times; record max per second | Shows whether Windows is scheduling the server late. |
| Snapshot records sent, records skipped as resting, records demoted | In `_send_snapshot` | Needed to tune change 5. |
| Reliable bytes per mode load, and time until the last spawn is acknowledged | Around `server_load_mode` | For change 7. |

### 2.2 Client overlay (F3)

One small text panel, updated twice a second:

```
ping 84 ms  ±12   loss 0.8%   throttle 32/32
snap age 21 ms   interp delay 66 ms   underruns 0/s   late drops 0/s
down 41 KB/s (snap 22  voice 17  hud 1  other 1)   up 5 KB/s
server tick 3.1 ms avg / 7.9 max   room upload 480 KB/s   12 players  124 entities
```
- **snap age:** time since the newest snapshot arrived.
- **underruns:** frames in which a remote entity had to extrapolate (after change 9).
- A red warning line when ping variance is above 30 ms, loss above 3%, or server tick max above 14 ms.

### 2.3 Test scenarios

Extend `--fake-lag=<ms>,<jitter>,<loss%>` with two more fields: `rate=<KB/s>` (a token-bucket cap on outgoing bytes, to imitate a small upload) and `burst=<ms>,<every_s>` (drop everything for that long, to imitate a Wi-Fi blip).

| # | Scenario | What to record | Expected today |
|---|---|---|---|
| T1 | Prop hunt, 12 network bots, a script shoves every prop every 2 s, 60 s | KB/s per client by kind, tick ms | ~140 KB/s per client |
| T2 | Lobby, 12 bots, 4 driving karts | Same | 60-80 KB/s per client |
| T3 | Results screen, 12 bots each sending a recorded voice loop | Voice KB/s per client and total | ~96 KB/s per client, ~1.15 MB/s total |
| T4 | Lobby to Neighbor Siege and back, 10 times | Reliable bytes per load, max tick ms during load, gap in voice | A visible spike; size unknown |
| T5 | T1 at `120,25,2` and again with `burst=200,10` | Overlay underruns, human impression | Visible stutter |
| T6 | T1 with `rate=375` total (3 Mbit/s) | Loss, ping growth, what breaks first | Everything degrades together |
| T7 | Join in the middle of a round | Time until the world looks right | Up to 1 s of wrong poses |
| T8 | Two-hour soak in one room with bots | `next_id`, memory, tick ms drift | Unknown |
| T9 | The developer plays a demanding game on the host PC during T1 | Tick interval jitter, tick max | Unknown; likely the worst CPU case |

Run 11 bot clients from a second machine on the LAN if possible, so the host PC is not also paying for 11 clients.

---

## 3. Prioritised change list

Effort: S = under a day of agent work, M = a few days, L = a week or more.

### Change 1. Counters, overlay and scenarios (S-M) — Phase A

Section 2. Nothing else should be tuned without it.

### Change 2. Server process hygiene (S) — Phase A

**Problem.** Three likely wastes of CPU that need no design work (V6).

**Change.**
- On dedicated rooms set `Engine.max_fps = 120`. That is two network polls per physics tick, which keeps input wait low without spinning a core.
- A room with zero connected peers stops simulating: skip the body of `_physics_process`, call `PhysicsServer3D.set_active(false)`, keep only the 2 s heartbeat. Resume on the first connection.
- On the dedicated server, skip `_sound_tick` and the walk/idle animation call in `prop.gd._physics_process`. They do nothing useful without speakers or a screen.
- Props that Jolt has put to sleep return early from `_physics_process` (check `sleeping` first).
- Use an integer tick counter in `game.gd` (`_tick += 1`; snapshot when `_tick % 2 == 0`) in place of the `_snap_t += dt` accumulator. Change 4 needs the counter anyway.
- The room manager starts each room at Above Normal priority (see section 5).

**Test.** Task Manager: an empty room uses under 1% CPU. T1 tick average falls. Tick interval jitter in T9 improves.

### Change 3. Voice caps (S-M) — independent of the grab plan

**Problem.** Voice is 8.7 KB/s per speaker per listener with no upper bound. In the lobby everyone is within 28 m, and in the `results` state `relay_targets` sends everyone to everyone. Twelve people shouting at the results screen is 1.15 MB/s, the largest single load in the game. ADPCM cannot be made much smaller without a native codec, and the project is GDScript only, so the saving has to come from who is relayed to whom.

**Change.**
1. **At most 4 speakers per listener.** In `relay`, before sending to listener `to`, check whether `from` is among the 4 best current speakers for that listener. Score = smoothed level from `_lvl`, multiplied by 1.5 for teammates, divided by `1 + distance / 10` for proximity. Recompute the ranking every 0.25 s, not per frame, and keep a speaker in the set for at least 0.5 s once chosen so voices do not chop.
   ```gdscript
   # every 0.25 s
   for to in Net.audience():
       var cands := []                      # [score, from] for everyone who spoke in the last 0.3 s and may be heard by `to`
       cands.sort(); _allowed[to] = top 4 (plus anyone still inside their 0.5 s hold)
   # in relay(): skip if not _allowed[to].has(from)
   ```
2. **Results screen:** same cap of 4. Spectators: same cap.
3. **Sequence number.** Add a `u8` frame counter to `_s_frame` and `_c_frame`, and move voice to plain `unreliable` (V1). Frames are independently decodable, so a frame that arrives out of order inside the jitter buffer is still usable.
4. **Jitter buffer on the listener:** hold 2 frames (80 ms) before playing; grow to 4 frames (160 ms) if more than 2 underruns happen in 5 s; shrink again after 20 s clean. On a missing frame, replay the previous frame at half volume once, then silence.
5. **Low-bandwidth voice mode,** off by default: 12 kHz sampling, about 6.6 KB/s on the wire. Turn it on per room from the room manager when the measured upload is under 12 Mbit/s. It will sound duller; a human should judge whether it is acceptable.
6. `_c_hand` currently shares channel 2 with voice. Move it to the new HUD channel in change 7.

**Touches.** `voice.gd`: `relay`, `relay_targets`, `_s_frame`, `_c_frame`, client playback.

**Test.** T3: voice falls from ~96 to ~35 KB/s per client. Human: in a 12-person lobby, do you ever fail to hear someone you were trying to listen to? If yes, raise the cap to 5 before anything else.

### Change 4. Binary snapshot format with tick stamps (M) — do before Phase B

**Problem.** 36 bytes per entity, sent as three Variant-encoded arrays, with no timestamp. Phase B (60 Hz for your own player) and Phase C (interpolation buffer) both need a tick stamp and a compact format, so this comes first.

**Change.** One `PackedByteArray` per packet, built once and sent to every client.

**Packet header, 8 bytes**

| Bytes | Field |
|---|---|
| 4 | `tick` (u32): server physics tick this state belongs to |
| 1 | `n_std`: number of standard records |
| 1 | `n_ext`: number of extended records |
| 2 | reserved (0) |

**Standard record, 13 bytes** (props, vehicles, scenery)

| Bytes | Field | Format |
|---|---|---|
| 2 | id | u16 |
| 6 | position | 3 x i16, units of 1/128 m (7.8 mm steps, range ±256 m) |
| 4 | rotation | "smallest three": 2 bits say which quaternion component is largest, then 3 x 10 bits for the others (about 0.16° error) |
| 1 | flags | 7 bits of entity flags; bit 7 = "at rest" |

**Extended record, 15 bytes** (players): the standard record plus `aux` (u16), which carries the id of the held entity. The "candidate" id that `net_flags` carries today can be dropped once the grab plan's client-side pick is in.

```gdscript
static func pack_quat(q: Quaternion) -> int:
    var c := [q.x, q.y, q.z, q.w]
    var big := 0
    for i in 4:
        if absf(c[i]) > absf(c[big]): big = i
    var s := -1.0 if c[big] < 0.0 else 1.0
    var out := big
    var shift := 2
    for i in 4:
        if i == big: continue
        var n := clampf(c[i] * s / 0.70710678, -1.0, 1.0)      # others are within ±0.7071
        out |= int(round((n * 0.5 + 0.5) * 1023.0)) << shift
        shift += 10
    return out                                                  # write with encode_u32

# position
buf.encode_s16(o, clampi(roundi(p.x * 128.0), -32768, 32767))
```
- Preallocate the buffer (`resize`) and write with `encode_*` at offsets. Do not build per-entity temporary arrays as `_send_snapshot` does now with `f.append_array([...])` and `_snap_last[id] = [...]`.
- Keep the last-sent **quantised** values per entity (three ints, one int, one int) for the unchanged test.
- Send with `unreliable` instead of `unreliable_ordered`, and have the client ignore any record whose tick is older than the newest it holds for that entity. This keeps a reordered packet useful to the interpolation buffer.
- Assert at spawn time that ids fit in 16 bits and at `build_static` that the level fits in ±256 m (V7, V8).
- Leave `_c_snap` in place behind a flag for one release, so the two formats can be compared with the counters.

**Touches.** `_send_snapshot`, `_c_snap`, `net_apply` in `prop.gd` and `player.gd` (gains a `tick` argument), `net_flags` construction in `player.gd`.

**Test.** T1: snapshot bytes per client fall by about 60%. Automated: pack then unpack 10,000 random transforms; position error under 5 mm, rotation error under 0.2°.

**Not recommended: delta compression against the last acknowledged snapshot.** It needs per-client baselines and acknowledgement tracking, all in GDScript, to save perhaps another 30% of an already small number. The rest rules in change 5 get most of that benefit for a fraction of the work.

### Change 5. Rest rules, staggered refresh, one packet per snapshot (S) — with change 4

**Problem.**
- When an entity stops, its final pose is sent once. If that packet is lost, the client shows the wrong pose for up to a second.
- The once-a-second full refresh sends every entity in the same tick: a 4.3 KB spike today.
- A busy snapshot is 4 packets. Losing any one gives a partly updated world.

**Change.**
1. **At rest:** an entity is at rest when Jolt reports `sleeping`, or its quantised record equals the last one sent. Check `sleeping` first; it avoids computing the quaternion at all. When an entity comes to rest, send it in **3 consecutive snapshots** with the rest bit set, then stop.
2. **Staggered refresh:** each entity is re-sent every 60 snapshots (2 s) on its own slot, `(id + snap_n) % 60 == 0`. No more full-refresh tick. A client that has just joined gets one forced full send.
3. **One packet rule:** a snapshot is never more than one packet of about 1,200 bytes: `(1200 - 8) / 13` = **91 records**. When more than 91 entities changed:
   - Always include the priority set: players, vehicles, anything held, anything thrown in the last 1.5 s, anything moving faster than 3 m/s.
   - Fill the remaining slots from the other changed entities in round-robin order, starting from a cursor that advances each snapshot.
   - An entity left out this time goes first next time, so slow movers drop to 15 Hz under load and nothing starves. Slow movers extrapolate harmlessly for one extra interval.
   This is shared across clients, so it costs one pass over the entities and no per-client work.

**Touches.** `_send_snapshot`.

**Test.** T1: never more than 30 snapshot packets a second per client; snapshot cap is 36 KB/s. Automated: with 5% loss, no entity stays more than 5 cm from its server pose for longer than 0.2 s after it stops.

### Change 6. The "own set" packet at 60 Hz, and riders attached locally (S-M) — this is Phase B's "60 Hz and extrapolation" item

**Problem.** The grab plan sends your own player and held object every tick with velocity. Two things need adding to it.
- The **vehicle you are driving** must be on the same timeline. Otherwise, once change 9 lands, your kart would be drawn 66 ms in the past while you steer it.
- A seated player is frozen and kinematic on the server. Sending its transform separately from the vehicle's makes the rider jitter against the seat.

**Change.**
- Each client's **own set** is: its player, the entity it holds, and the vehicle it sits in (at most 3 entities).
- On ticks without a full snapshot, send a small `_c_own` packet to each client; on snapshot ticks, send it as well, so the own set always arrives 60 times a second.
- **Own record, 22 bytes:** the standard record (13) + linear velocity as 3 x i16 in cm/s (6) + angular velocity as 3 x i8 in units of 0.1 rad/s (3). Players add the 2-byte `aux`.
- **Own packet header, 8 bytes:** `tick` (u32), `ack_seq` (u16: the sequence number of the last input the server applied, see change 8), count (u8), reserved (u8). `ack_seq` gives the client an exact measure of its full input-to-result delay, which the overlay shows and the grab plan's movement lead (its change 15) needs.
- **Riders:** add the vehicle id and seat index to the player's extended record while seated (reuse `aux` for the vehicle id and 3 flag bits for the seat). Clients draw a seated player at the vehicle puppet's seat transform and ignore its own position. The server can skip seated players in snapshots except on refresh.
- Client display for the own set, per render frame: `pos + vel * age`, with `age` capped at 50 ms, eased at 30/s, exactly as the grab plan describes.

**Cost.** About 4 KB/s per client including packet overhead.

**Touches.** `_send_snapshot` (new `_send_own`), new `_c_own`, puppet branches of `player.gd`, `prop.gd` and the vehicle script.

**Test.** Lab at `120,25,2`: the time from steering input to visible kart yaw falls by at least 60 ms. Human: riders sit still in their seats.

### Change 7. Reliable traffic: three channels, batched and paced spawns, late join (M)

**Problem.**
- `spawn` sends one reliable `_c_spawn` per entity per client, each with a Variant `Transform3D` and a `Dictionary`. A Neighbor Siege load is roughly 60 x 12 = 720 reliable messages in one tick; prop hunt is over 1,300. On a home upload that burst can push voice and snapshots out of the router queue for a moment, and any lost piece stalls every later reliable message until it is resent.
- All 69 reliable RPCs share one ordered stream (V3), so a slow spawn burst delays "round over", announcements and casino table updates.
- A late joiner is sent the whole `spawn_log` at once, with **initial** transforms.

**Change.**
1. **Channels** (server to client):

   | Channel | Mode | Traffic |
   |---|---|---|
   | 1 | unreliable | `_c_snap`, `_c_own` |
   | 2 | unreliable | voice |
   | 3 | unreliable_ordered | `_c_hud`, `_c_hand`, mode state streams |
   | 4 | reliable | world: mode load, spawn, despawn (order matters among these) |
   | 5 | reliable | game events: announce, results, board, scoring, mode events |
   | 6 | reliable | social: chat, casino and card table state, cosmetics |

   Input stays on channel 1 client-to-server. It does not need its own channel (V2).
2. **Batch spawns.** `spawn` appends to a queue instead of sending. Once per tick, send up to **16 queued spawns** per client in one `_c_spawn_batch(bytes)` RPC, where `bytes = var_to_bytes(batch)`. A 110-entity load then takes 7 ticks (0.12 s) and about 7 packets per client instead of 110 messages. Spawns created during play (thrown ammo and so on) still go out the same tick because the queue is short.
3. **Hold snapshots for unknown ids.** `_c_snap` already ignores ids it does not know, so pacing is safe.
4. **Late join.** Send `spawn_log` through the same paced queue for that peer only, then force one full snapshot to that peer. Add an optional `mode.sync_to(peer_id)` hook so a mode can send state that changed after spawn (disguises, tape joints, scores).
5. **Audit the 69 reliable RPCs** with one rule: reliable only if losing the message would leave something wrong **permanently**. Anything re-sent within a second, superseded by the next message, or purely cosmetic (effects, sounds, hit flashes) becomes unreliable on channel 3. Expect roughly a third to move.
6. **Rate limit** `announce` to 4 a second per room; merge extras into one line.

**Later option (L), only if T4 still shows a hitch:** have each mode create its starting entities deterministically on every peer from `mode_id` plus a seed, as `build_static` already does for scenery, and send only the first id. That removes the load burst completely but touches all ~30 modes.

**Touches.** `spawn`, `_c_spawn` (new `_c_spawn_batch`), `despawn`, `_bcast`, the join handler in `net.gd`, every `@rpc` line that gains a channel number.

**Test.** T4: reliable messages per load fall from 30-110 to under 8 per client; no audible voice gap; max tick during load recorded before and after. T7: a late joiner sees correct poses within 0.3 s.

### Change 8. Binary input with a sequence number (S) — extends Phase A's input work

**Problem.** `_s_input` sends four Variants, and Phase A adds press counters, press lengths, camera origin and the picked target. As Variants that is roughly 100 bytes of payload 60 times a second.

**Change.** One `PackedByteArray`, 21 bytes:

| Bytes | Field | Format |
|---|---|---|
| 2 | `seq` | u16, +1 per packet; echoed back as `ack_seq` in change 6 |
| 2 | move `m` | 2 x i8, value / 127 |
| 2 | raw stick `r` | 2 x i8 |
| 4 | aim | yaw u16 (0-65535 = 0-360°), pitch i16 |
| 3 | camera origin `o` | 3 x i8, offset from the player in 1/16 m (±8 m) |
| 1 | buttons `b` | u8 |
| 3 | press counters `pc` | 5 x 4 bits |
| 1 | grab press length `gd` | u8, ticks |
| 1 | throw press length `td` | u8, ticks |
| 2 | picked target `g` | u16 entity id, 0 = none |

- Rate stays 60 Hz. The server keeps latest-only, and drops any packet whose `seq` is older than the newest (wrap-aware compare).
- **Do not send the last N inputs.** That redundancy is for games that replay inputs deterministically. Here the press counters and press lengths from Phase A already make every edge survive loss, and movement is "latest wins".
- `scripted` is detected today by the absence of `r`. Give it an explicit flag bit in `b` or a separate bot entry point.

**Touches.** `_send_local_input`, `_s_input`, the Phase A edge code in `player.gd._server_step`.

**Test.** Input upload per client falls to about 4.5 KB/s. Phase A's tap replay still passes at every fake-lag preset.

### Change 9. Server time, adaptive interpolation buffer, render-frame smoothing (M) — Phase C, with three amendments

**Problem.**
- No time buffer, so jitter shows directly as stutter.
- Puppets are moved in `_physics_process`, at 60 Hz. On a 120 or 144 Hz monitor every remote object visibly steps unless Godot's physics interpolation is on.
- The grab plan fixed the buffer at 66 ms. That is right for a wired connection and too small for a bad Wi-Fi evening.

**Change.**
1. **Estimate server time on the client** from the tick stamps:
   ```gdscript
   # on every snapshot or own packet with tick T, at local monotonic time `now`
   var off := T / 60.0 - now                 # larger = this packet was delayed less
   _offs.push(off)                           # ring of the last 2 s
   var best := max(_offs)                    # the least delayed packet
   if absf(best - _off) > 0.25: _off = best  # hitch or mode load: snap
   else: _off = move_toward(_off, best, 0.002)   # per frame; never visibly speeds up or slows down time
   var late_p95 := percentile(_offs.map(func(o): return best - o), 0.95)
   ```
2. **Adaptive delay** for remote entities:
   ```gdscript
   var want := clampf(SNAP_INTERVAL + late_p95 + 0.010, 0.050, 0.150)
   _delay = move_toward(_delay, want, (0.100 if underrun_recently else 0.020) * dt)   # up fast, down slowly
   var render_t := now + _off - _delay
   ```
   On a clean connection this settles near 50-66 ms.
3. **Per-entity buffer:** keep the last 4 samples `(tick, pos, rot, rest_bit)`. Each **render frame** (`_process`, not `_physics_process`), find the two samples around `render_t` and interpolate. If `render_t` is past the newest sample: hold the pose if its rest bit is set, otherwise extrapolate with the last two samples for at most 0.1 s, then hold.
4. **Waking from rest:** when a sample arrives more than 2 snapshot intervals after the previous one, first insert a copy of the old pose stamped one interval before the new sample. Without this an object that sat still for 10 s then got kicked would glide slowly from its old pose.
5. **Exempt from the buffer:** the own set from change 6 (your player, held object, vehicle). Everything else, including other players, is buffered.

**Amendments to the grab plan.** (a) The buffer is adaptive 50-150 ms, not fixed 66 ms. (b) Your vehicle joins the exempt set. (c) All puppet smoothing moves to render frames. If stutter is the loudest complaint in the first playtest, move this change ahead of Phase C's carry and throw tuning; it depends only on change 4.

**Touches.** `net_apply`, the puppet branches of `prop.gd._physics_process` and `player.gd._physics_process` (move to `_process`), a new small `net_clock.gd`.

**Test.** T5: overlay underruns under 1 a second at `120,25,2`; frame-to-frame speed variance of a remote prop at constant speed falls by at least 5x. Human on a high-refresh monitor: remote players move smoothly.

### Change 10. HUD and mode-state diet (S)

**Problem.** The whole HUD dictionary goes to every client 5 times a second whether or not it changed. Modes run their own 10-15 Hz state RPCs.

**Change.**
- Send the timer as an **end tick** once; clients count down locally using server time from change 9.
- Send `_c_hud` only when `hash(h)` differs from the last one sent, plus once every 2 s as a safety net.
- Mode state streams (prop hunt disguises at 10 Hz, boss at 15 Hz): send on change, with a 1 Hz refresh. A disguise is state, not motion; it does not need 10 Hz.
- Budget for HUD plus mode state plus `_c_hand`: 3 KB/s per client. The counters from change 1 will show which mode breaks it.

**Touches.** The HUD block in `game.gd._physics_process`, `_c_hud`, individual modes.

### Change 11. Two ENet experiments (S) — after change 1

1. **Throttle (V4).** Watch `throttle` in the overlay for the friends on Wi-Fi. If it sits below 32 while they report stutter, call `throttle_configure(5000, 2, 0)` on each peer after connect (a deceleration of 0 stops ENet lowering the throttle) and compare. With changes 3-5 the server sends few enough bytes that dropping packets on purpose should not be needed.
2. **Compression.** Try `host.compress(ENetConnection.COMPRESS_RANGE_CODER)` on both server and client (it must match on both or nothing decodes). After binary packing the gain on snapshots will be small and voice will not shrink at all; spawn batches and HUD dictionaries will shrink a lot. Keep it only if total bytes fall by more than 10% and tick time does not move.

### Change 12. Per-client congestion response (M) — only if playtests show one bad connection

If a peer's loss is above 5% or its ping is more than 80 ms above its own 30 s minimum for 2 s, step that client down: voice cap 4 → 2 speakers, then snapshot record cap 91 → 45. Step back up after 10 s clean. Order of sacrifice: distant voices first, slow-moving props second, never the own set and never reliable traffic. This needs per-client snapshot packets, so it costs CPU; do it only for clients that are flagged.

### Change 13. Zone relevancy (M) — when the casino interior lands

Give every entity a `zone` (yard, casino, and so on) and each client the zone of its player. Build one snapshot packet per zone. A client gets its own zone at full rate and other zones at 2 Hz. This is per zone, not per client, so the cost is small. It is the only relevancy scheme worth building: the maps are small, and distance-based culling inside one yard would save little.

### Change 14. Server step diet (S each, as the profiler points at them)

Candidates visible in the code from both briefs, in the order I would expect them to show up:

| Cost | Where | Fix |
|---|---|---|
| A sphere query with a new shape and new parameters, every tick, for every empty-handed player | `_grab_candidate` via `_server_step` | Goes away with the grab plan's client-side pick (the server then checks only on press). Until then run it at 10 Hz and reuse one shape object. |
| A ray, a box cast and a new `BoxShape3D` at 20 Hz per holder | `place_plan` via `_send_hand` | Goes away with the client-side ghost. |
| 60 rays at 20 Hz while winding up a throw | `throw_landing` via `_send_hand` | Goes away with the client-side arc. |
| Every joint scanned for every body | `game.taped_group`, `_check_tape` | Adjacency dictionary (already in the grab plan). |
| GDScript callback on every prop every tick | `prop.gd._physics_process` | Change 2 (sleep early-out, no sound on the server). |
| Mode load in one tick | `server_load_mode` | Spread `build_static` and spawning over several ticks behind the intro screen if T4 shows a tick above 50 ms. |

Do not lower the physics rate below 60. Jolt with ~110 bodies is not the expensive part, and the players' self-righting spring is tuned for that step.

### Change 15. Rejoin (S-M)

A Wi-Fi blip longer than ENet's timeout disconnects the player and loses their slot. Keep a disconnected player's slot, score and team for 30 s, and have the client retry the same room automatically every 2 s. Friends notice a lost round far more than a second of stutter.

### Upcoming features: how to fit them in the budget

**Thrown food, paintballs, catapult ammo (boss fight, Fire Wars, Siege).** Do not stream these at 30 Hz. Send one event when the thing is launched: `{id, start position, start velocity, start tick}`, about 20 bytes. Every client flies it along the same arc locally. The server still simulates it and sends a second event on impact (position, what it hit) or promotes it to a normal synced prop if it comes to rest and can be picked up. Fifty flying burgers then cost almost nothing.

**Zombies (30-60).** Not rigid bodies, not ordinary entities. Follow the pattern Line Tower Wars creeps already use and make it a shared `crowd.gd`:
- Server: plain arrays of position, heading and state. Steering toward players from a flow field recomputed at 2-5 Hz; movement at 60 Hz; decisions at 20 Hz. Player contact is a distance check, not a physics body.
- Network: one packet at 10 Hz. Per zombie 7 bytes: id (u8), x and z (2 x i16), heading (u8), state and health (u8). Sixty zombies is 4.2 KB/s per client.
- Client: interpolate with a 150 ms buffer and play animations locally. Height comes from the ground on the client.
- Deaths are events. The ragdoll is client-side and cosmetic. A corpse becomes a real prop only if a player picks it up.

**Casino.** The server decides every outcome with its own random numbers and sends one reliable event per play on channel 6: `{machine id, outcome, start tick}`. Slots, roulette, pachinko and the peg drop are then animated on each client to land on that outcome. None of their balls or reels are synced entities. Dice that players can pick up and throw are real props, two entities, and the server reads the result when they rest. Table state stays "on change". With zone relevancy the casino should add under 5 synced entities to the lobby, not 20-40.

**Boss.** Make the boss one entity in the normal snapshot with a few extra bytes (animation id, phase). Attacks are events with a start tick so every client plays the wind-up in time. Drop the separate 15 Hz stream.

**Mechs.** One rigid body is one 13-byte record per mech. Parts are drawn as children of the mech puppet from the attach tree, which is synced by the reliable attach and detach events the grab plan already defines; no per-part snapshots. When parts break off, send one event listing the part ids. Large parts become real props through the paced spawn queue (at most 6 per mech per second); small debris is client-side only and vanishes after 5 s. Send weapon joint angles as one byte each in the mech's record, not as separate bodies.

---

## 4. Budget tables

All figures are calculated, not measured. "Worst" means prop hunt with every prop moving and, for voice, everyone talking where everyone can hear everyone. "Typical" means about 30 entities moving and 3 people talking.

### 4.1 Per-client download budget after the changes

| Traffic | Typical | Hard cap | How the cap is enforced |
|---|---|---|---|
| Snapshots | 14 KB/s | 36 KB/s | One packet per snapshot (change 5) |
| Own set at 60 Hz | 4 KB/s | 4 KB/s | 3 entities at most |
| Voice | 26 KB/s (3 speakers) | 35 KB/s (4 speakers) | Speaker cap (change 3) |
| HUD, hand, mode state | 2 KB/s | 3 KB/s | Send on change (change 10) |
| Reliable | under 1 KB/s average | 16 spawns per tick during loads | Pacing (change 7) |
| **Total** | **about 47 KB/s** | **about 78 KB/s** | |

### 4.2 Server upload, before and after

| Players | Case | Before: snapshots | Before: voice | Before: total | After: snapshots + own | After: voice | After: total |
|---|---|---|---|---|---|---|---|
| 2 | Worst | 260 KB/s | 17 KB/s | 0.29 MB/s (2.3 Mbit/s) | 80 KB/s | 17 KB/s | 0.10 MB/s (0.8 Mbit/s) |
| 6 | Worst | 810 KB/s | 261 KB/s | 1.1 MB/s (8.8 Mbit/s) | 240 KB/s | 209 KB/s | 0.47 MB/s (3.7 Mbit/s) |
| 12 | Typical | 470 KB/s | 287 KB/s | 0.8 MB/s (6.4 Mbit/s) | 216 KB/s | 287 KB/s | 0.53 MB/s (4.2 Mbit/s) |
| 12 | Worst | 1,690 KB/s | 1,148 KB/s | 2.9 MB/s (23 Mbit/s) | 480 KB/s | 418 KB/s | 0.93 MB/s (7.5 Mbit/s) |

Totals include about 3-5 KB/s per client of HUD and mode traffic before, 3 after. Four spectators add up to a third more at 12 players.

How the "before" figures were worked out: each snapshot is `entities x 36 bytes` plus packet overhead, 30 times a second, per client. Worst-case voice is `players x (players - 1) x 8.7 KB/s`.

### 4.3 Server CPU budget (targets; nothing is measured yet)

One physics tick has 16.7 ms. The targets leave room for the host PC being busy.

| Players | Tick average | Tick 99th percentile | Of which snapshot build | Before |
|---|---|---|---|---|
| 2 | under 2 ms | under 5 ms | under 0.2 ms | unmeasured |
| 6 | under 3 ms | under 8 ms | under 0.3 ms | unmeasured |
| 12 | under 5 ms | under 12 ms | under 0.5 ms | unmeasured |

If the 99th percentile at 12 players is above 12 ms after changes 2 and 14, the next step is a faster host, not a lower tick rate.

---

## 5. Hosting recommendations

These are for the human running the server. The code session can only do the items marked (code).

### 5.1 The home Windows PC

1. **Upload.** The owner reports a 5 Gbit/s connection with 1 Gbit/s to the server, so upload is not a limit. Confirm once that the upload side is in the same range as the download; some multi-gigabit plans are much slower upstream. Anything above 50 Mbit/s up makes the question moot.
2. **Router queue management: do not enable it.** On a multi-gigabit line, smart queue management on the gateway would cap throughput well below the line speed and is not needed, because other traffic in the house cannot fill a line this size.
3. **Wired Ethernet** for the host PC. Never Wi-Fi.
4. **Power plan:** High performance, and no sleep or hibernate.
5. **Priority** (code, in the room manager): start each room at Above Normal. Not Realtime. This stops a game the developer is playing, or Windows Game Mode, from pushing the server to the back of the queue.
6. **Frame cap** (code): change 2. Without it, each room takes a full core.
7. **When the developer plays SmuckoDome on the host PC:** connect to `127.0.0.1`; cap the client's frame rate so the GPU and CPU are not pinned; and remember that this seat has zero lag and says nothing about what friends feel. Use `--fake-lag` on that client.
8. **Leave alone:** Windows UDP buffer sizes, NIC offload settings and registry tweaks. At under 1,000 packets a second in and a few thousand out, none of them matter. Revisit only if the counters show packets lost on the LAN.
9. **Firewall and updates:** one inbound UDP rule for ports 9961-9979, and Windows Update active hours set so it does not restart during game night.
10. **A second always-on machine,** if one exists at home, is a better host than the gaming PC. The project is GDScript only, so a Linux headless export should need no game code changes; only the room manager's process launching needs porting. This removes the CPU contention but not the upload limit.

### 5.2 When a rented server becomes worth it

Move when any of these is true after the changes:
- measured home upload is under 10 Mbit/s, or drops in the evening;
- several friends see more than 100 ms ping to the house but would be closer to a data centre;
- the counters show tick spikes whenever the developer uses the PC (T9) and there is no second machine;
- the server should be up when the PC is off.

What to rent: a Linux virtual server with 2 CPU cores of the "dedicated" kind (shared cores cause tick hitches), high single-core speed, 2-4 GB of memory, in a region central to the friends. Traffic is small: about 0.5 MB/s for a full room is under 6 GB for a three-hour session. This class of server is typically in the low tens of dollars a month, but check current prices; I have not looked them up. The trade-off is a monthly cost and a deployment step, in exchange for a stable line and a quiet CPU.

---

## 6. Risks and what a real-internet playtest must confirm

1. **Every bandwidth number is arithmetic.** Run T1-T3 first and replace the tables in section 4 with measured values.
2. **The engine assumptions in section 0.** If V1-V3 are wrong, the channel plan in change 7 and the `unreliable` choices in changes 3 and 4 need revisiting. If V4 is wrong, drop the throttle experiment.
3. **The voice cap might cut someone off** in a loud lobby. Listen for it with 8 or more people. Raising the cap from 4 to 5 costs about 100 KB/s at 12 players.
4. **12 kHz voice may sound too dull.** A human has to decide.
5. **Quantisation.** 7.8 mm position steps and 0.16° rotation steps should be invisible, but watch stacked props and anything resting on a slope for shimmer. If it shows, the rest bit should hide it; if not, move to 1/256 m and a ±128 m range.
6. **The one-packet rule under a brawl.** With more than 91 things moving, slow movers update at 15 Hz. Watch prop hunt after a big shove for props that look choppy.
7. **Two timelines.** Your own player, held object and vehicle are shown "now"; everything else 50-150 ms ago. Look for: a kart you drive appearing to pass through a kart it hit, catches that look late, and hand-offs between players. This is normal for this kind of game but should be seen once and accepted.
8. **Adaptive delay hunting.** If the overlay's interp delay wanders up and down every few seconds, slow the downward rate further.
9. **Paced spawns.** A mode that expects all its entities to exist on clients in the tick after load may break when they arrive over 7 ticks. Check each mode's intro.
10. **The reliable audit.** Moving an RPC to unreliable that actually carried permanent state would cause rare, hard-to-reproduce desyncs. Change them in small groups and soak-test each.
11. **Host PC contention (T9)** is the risk I can say least about. It may turn out to be the main cause of bad nights, in which case section 5 matters more than section 3.
12. **Order against the grab plan.** Suggested merged order: Phase A plus changes 1, 2, 3 and 8 → changes 4, 5, 7 → Phase B (which now includes change 6) → first friends playtest with the overlay on and CSV logs kept → change 9 with the rest of Phase C → changes 10-15 as the logs justify → Phase D and the new modes with the patterns in "Upcoming features".
