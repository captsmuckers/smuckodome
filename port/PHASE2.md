# Unity port, phase 2: the vertical slice

Goal (docs/designs/unity_port_plan.md, phase table): **two real clients on a dedicated server play one full match
and return to the yard.** Unity 6000.3.30f1, FishNet 4.7.4 (UPM git URL), conventions in port/CONVENTIONS.md.

This file is the design a later session implements. Every behaviour it relies on is cited `file:line` in the Godot
tree (master 9e596b8). The engine-free parts already exist in `port/core` with tests (section 7). Anything marked
**verify** depends on a FishNet or Unity detail that could not be checked without the editor (the VM has no
licence yet); check it in the first editor session before building on it.

Contents: 1 Network. 2 Player body. 3 Camera rig. 4 The slice (files, build order, lab assertions, local-model
cards). 5 Risks and unknowns. 6 Open questions for the owner. 7 What is already written.

---

## 1. Network

### 1.1 What the Godot build does (the behaviour to keep)

| Thing | Godot | Where |
| --- | --- | --- |
| Transport | ENet, one server peer, `MAX_PLAYERS + MAX_SPECTATORS` (16 + 4) slots | net.gd:20, :32, :74-84 |
| Throttle | ENet packet throttle off (`throttle_configure(5000, 2, 0)`): it dropped snapshots and voice under load | net.gd:122-142 |
| Physics / server tick | 60 Hz (`physics_ticks_per_second=60`), Jolt | project.godot:29-30 |
| Channels | ch 0: every reliable RPC and the unreliable fx/sfx; ch 1: input, snapshots, HUD (unreliable_ordered); ch 2: voice (unreliable_ordered) | game.gd:690, :697, :781, :1177; voice.gd:438, :518 |
| Input | every physics tick, client to server, `_s_input_ex(m, r, aim, b, o, pc, d)`; the server keeps only the newest per peer | game.gd:620-705 |
| Press counters | taps survive packet loss: 4-bit counters per button, client-timed press lengths | press_track.gd:1-39, player.gd:620-648 |
| Snapshots | 30 Hz (`SNAP_INTERVAL`), 32 rows a packet, skip bodies that moved < 2 mm and turned < dot 0.99999 with the same flags, full refresh every 30th | game.gd:47, :708-757 |
| Interest zones | mode `net_zones`: one stream per zone, each to the peers in that zone (spectators get all) | mode.gd:57-68, game.gd:721-770, lobby.gd:72, :1028-1034, casino_area.gd:551-566 |
| Snapshot apply | > 8 m from the puppet = teleport at the next tick; else the target ramps old to new over one interval | game.gd:778-827 |
| Puppet follow | `pos.lerp(tgt, 1 - exp(-18 dt))`, slerp the same (props, players); 20 for kinematic bodies and vehicles | player.gd:304-307, prop.gd:215-218, kinematic.gd:51-54, vehicle.gd:421-424 |
| Render interpolation | on for networked bodies only; a teleport guard resets it | main.gd:41-48, game.gd:263, :854-887, interp.gd:1-28 |
| Spawn / despawn | reliable, with a spawn log replayed to late joiners | game.gd:240-298 |
| HUD | `mode.hud()` dictionary, 5 Hz, unreliable_ordered | game.gd:397-422, :1177-1180 |
| Fx / sfx | unreliable, to everyone in the audience | game.gd:1073-1107 |
| Broadcast | to `Net.audience()` (players + spectators) minus peer 1, only peers actually connected | game.gd:1113-1117, net.gd:372-373 |
| Late join | roster, then `_c_load_mode`, the spawn log, the new player's body, an announce | net.gd:292-301, :340-346, game.gd:327-335 |
| Own body handshake | the client tells the server it has its body before per-tick hand state is sent | player.gd:269-288, :2045-2093 |
| Version / password / ban | `register(name, pass, version)`; mismatches get `_c_rejected` then a disconnect after 0.5 s | net.gd:244-282 |
| Fake lag | `--fake-lag=MS,JITTER,LOSS%`: a UDP relay on the client, the host's own input through a 2-leg delay line | fake_lag.gd:1-152, net.gd:99-119, game.gd:675-684, main.gd:61-62 |

### 1.2 FishNet setup

- One `NetworkManager` in Boot.unity (FIRST_OPEN.md step 5) with **Tugboat** (LiteNetLib UDP). No NetworkObjects
  for game entities and no NetworkTransform: entities replicate through our own snapshot system so the timing,
  thresholds and zones stay the Godot ones (SnapshotSystem.cs summary). FishNet is the transport, the connection
  list and the tick clock.
- **TimeManager**: tick rate 60, `PhysicsMode = Disabled`. GameSession steps physics itself
  (`Physics.Simulate(1f / 60f)`) inside the tick, after game logic, which is Godot's order (scripts'
  `_physics_process` run, then the physics step). Unity Physics Simulation Mode = Script (FIRST_OPEN.md step 3).
- **Channels**: FishNet has `Channel.Reliable` and `Channel.Unreliable` only. Godot's `unreliable_ordered` becomes
  Unreliable plus our own sequence numbers (1.6). Voice, snapshots and input therefore need no separate transport
  channel: ordering is per stream in our envelope, so a lost HUD packet can no longer stall nothing and a late
  snapshot can't drop a HUD.
- **Throttle**: LiteNetLib has no ENet-style throttle. Keep Tugboat's defaults; set `UnreliableMtu` from the
  transport (`TransportManager.GetMTU(channel)`, **verify** the 4.7.4 name) minus our envelope.
- **Authentication**: no FishNet Authenticator. A connection is accepted by the transport; the client then sends
  `Register` (MessageIds.Register) and the server runs net.gd:244-282 (version, password, kick ban, name clean-up,
  duplicate names). Until registered, a peer is not in `Audience` and receives nothing but `Players`/`Rejected`,
  exactly as `_bcast` skips peers not in `Net.players` (game.gd:1113-1117).
- **Peer ids**: as INetFacade.cs says: 1 = server/host, client = FishNet ClientId + 2, bots 800+/900+ (no
  connection). Never compare ids to a number to tell people from bots (net.gd:204-212): use `Roster.IsPeer`.

### 1.3 The envelope (one FishNet broadcast for every message)

`SdPacket : IBroadcast` (struct, in SmuckoDome.Net) carries `ushort Id`, `byte Stream`, `ushort Seq`,
`ArraySegment<byte> Body`. A hand-written FishNet serializer pair (`WriteSdPacket(this Writer, SdPacket)` /
`ReadSdPacket(this Reader)`) writes Id, Stream, Seq and the body with its length (**verify** the 4.7.4 writer
method for a length-prefixed segment, e.g. `WriteArraySegmentAndSize`). Body = `INetMessage.Write(NetWriter)`
(port/core/Net/NetTypes.cs; card L1-00c fills it). On receive the facade decodes the body **inside the callback**
(FishNet reuses its read buffer), drops it if `SeqFilter.Accept(stream, seq)` says stale (UnreliableOrdered only),
and calls the handler registered for Id. Envelope overhead: 2 + 1 + 2 (unpacked) + a packed body length of 1-5 = 6-10 bytes, and FishNet adds up to 10 more per broadcast (see "Verified in the editor").

Sending: `ToAll / ToPeer / ToSome / ToServer` (INetFacade.cs) look up the id from the type (Register<T>), write the
body once into a reused NetWriter, and call `ServerManager.Broadcast(conn, packet, requireAuthenticated: false,
channel)` per recipient (Reliable -> Channel.Reliable; Unreliable and UnreliableOrdered -> Channel.Unreliable).
`ToAll` also runs the local handler when this process has a player (the host's own copy, game.gd:1073-1077).
Streams for UnreliableOrdered get their numbers from one `SeqCounter` per recipient on the server and one on the
client (port/core/Net/SeqFilter.cs).

### 1.4 Message ids

Existing table: port/unity/Assets/SmuckoDome/Net/MessageIds.cs (core 1-99, modes 100+ in blocks of 20). Phase 2
adds **17 OwnState** (prediction echo), **18 HaveBody** (player.gd:285), **19 Hand** (player.gd:2085). The slice
also needs ids for chat/voice only if they are in the slice (they are not, 4.1). Delivery and stream per message:

| Id | Message | Godot | Delivery | Stream |
| --- | --- | --- | --- | --- |
| 1 Register | name, pass, version | net.gd:245 | Reliable | - |
| 2 Players / 3 Rejected / 36 BotsMode | roster, refusal, BOTS ON/OFF | net.gd:483, :478, :472 | Reliable | - |
| 4 LoadMode | mode id | game.gd:214 | Reliable | - |
| 5 Spawn / 6 Despawn | eid, kind, pos, yaw-quat, SpawnData | game.gd:251, :290 | Reliable | - |
| 7 Snapshot | SnapshotMsg (tick + rows) | game.gd:782 | Unreliable | per-entity tick (1.5) |
| 8 Input | InputMsg (newest 3 frames) | game.gd:698 | Unreliable | per-frame Seq (1.7) |
| 9 Hud | typed HudData | game.gd:1178 | UnreliableOrdered | 1 |
| 10-14 Announce, Fx, Sfx, Card, Board | | game.gd:1127, :1081, :1103, :1172, :1139 | Reliable / Unreliable (Fx, Sfx) / Reliable | - |
| 15 PregameAsk / 16 AskEndMatch | client requests | game.gd:586, :452 | Reliable | - |
| 17 OwnState | OwnStateMsg | new | Unreliable | LastSeq (1.7) |
| 18 HaveBody / 19 Hand | | player.gd:285, :2085 | Reliable / UnreliableOrdered | 19: stream 2 |
| 20-27 world buttons | | world_buttons.gd:591-668 | Reliable | - |
| mode state `_c_state` | per mode | e.g. grandmas_nap/game.gd:1495-1505 | UnreliableOrdered | 16 + mode-chosen |

Stream numbers 0-15 are core, 16-255 belong to the loaded mode; a mode load resets every mode stream on both sides
(LoadMode is reliable and ordered before the new mode's first state message).

### 1.5 Snapshots

Server, every tick, a 30 Hz accumulator exactly as game.gd:393-396 (`_snap_t += dt; if >= 1/30`: with dt = 1/60
that is every second tick). Then:

1. Build the `SnapEntity` list from `Entities` in their GdDict order: eid, `NetSync`, physics pose (rb.position /
   rotation in Godot space), `NetFlags`, and `Zone = mode.NetZone(e)` when `mode.NetZones` (else "").
2. `SnapshotSender.Send(list, zoned, chunk => ...)` (port/core/Net/SnapshotSender.cs) does game.gd:718-757: the skip
   rule, full refresh every 30th, buckets per zone in first-seen order, a chunk out as soon as it holds
   `SnapshotRules.Chunk` rows, then the rest; on a full refresh it forgets entities that no longer exist.
   Chunk size: `min(32, SnapshotCodec.RowsFor(UnreliableMtu))` so a packet never fragments (game.gd:708-712).
3. Each chunk: `InterestZones.Recipients(zone, audience, connected, peerZone, into)` (game.gd:760-769), then one
   `SnapshotMsg` (tick + rows, 5 + 36 n bytes, port/core/Net/SnapshotCodec.cs) to each recipient.
4. `snap_refresh` (game.gd:774-775; casino_area.gd:352, :466, :489 call it when someone changes zone) =
   `SnapshotSender.Refresh()`.

Client: the Snapshot handler calls `SnapshotReceiver.Apply(tick, rows)` (port/core/Net/SnapshotReceiver.cs):
NEW per-entity stale drop (a row older than the newest applied for that entity is skipped: this replaces ENet's
per-channel unreliable_ordered and is strictly better, because chunks of one tick no longer drop each other), then
game.gd:784-799 per row. At the start of every client tick `TickBegin(dt)` runs `_apply_jumps` then `_apply_ramps`
(game.gd:355-359), then each puppet entity runs `SnapshotReceiver.Follow(entity, rate, dt)` (18 or 20, see 1.1).
`Clear()` on LoadMode (game.gd:217), `Forget(eid)` on Despawn.

Drawing: puppets are kinematic Rigidbodies moved in the tick; the visual child is placed every frame from a
`TickInterp` (port/core/Net/TickInterp.cs) fed at the end of each tick, which also does the teleport guard of
game.gd:872-887 (1.5 m + 80 m/s x dt). Jumps call `TickInterp.Reset`. This replaces `Rigidbody.interpolation`,
which does not run when physics is stepped by script (risk R3).

### 1.6 Sequence numbers for unreliable ordered state

`Seq16` / `SeqCounter` / `SeqFilter` (port/core/Net/SeqFilter.cs): 16-bit serial-number arithmetic, newer = (b - a)
mod 65536 in 1..32767; per stream; the first message of a stream is always accepted; an older or equal one is
dropped and counted. Used for HUD, mode state, Hand and voice frames. Snapshots, input and OwnState carry their own
32-bit tick/seq instead (a per-entity or per-input check is finer than a per-stream one).

### 1.7 Input, the server tick and prediction

Client, every tick (game.gd:620-688): sample the Input System into an `InputFrame` (NetTypes.cs) with the same
rules (pre-match screen up = no movement, game.gd:662-664; a mode's `LocalInputBits`, :660-661), step `PressTrack`
(port/core/Net/PressTrack.cs), set `Seq = client tick`, and send an `InputMsg` with this frame and the two before
it (port/core/Net/InputWire.cs). On the host the frame goes straight into the queue (through `HostInputLag` when
`--fake-lag` is on, game.gd:675-684; port/core/Net/FakeLagProxy.cs).

Server, per connected player: a `ServerInputQueue` (port/core/Net/Prediction.cs). Every received frame goes through
`InputSanitize.FromWire` (game.gd:701-704) and into the queue. Two modes:

- **Latest** (every mode that does not predict; Godot's rule, game.gd:697-705): only the newest frame counts; an
  older one arriving later is dropped; a tick with nothing new keeps the last frame.
- **Ordered** (a mode with `PredictMovement`): every frame applied once, in Seq order, one per tick; duplicates
  dropped; at most 6 queued (the oldest go: the client ran ahead); an empty queue repeats the last frame (safe:
  press counters never repeat a press). `LastApplied` is echoed in OwnState.

Each tick the session writes `Inputs[pid] = queue.Next()` before `mode.ServerTick` (game.gd:365-379 order), so
modes still read `Game.Inputs` exactly as they read `game.inputs`.

Prediction (feel guide tier 2, game_feel_guide.md:38-45; decision: **our own input echo over INetFacade, not
FishNet's replicate/reconcile**, because FishNet's CSP needs the body to be a predicted NetworkObject with its own
replication, which would fight the snapshot system, the spawn log and the party bodies):

- Server, every tick while the mode predicts: `OwnStateMsg { LastSeq, Suspended, State }` to the body's owner only.
  `State` is the kinematic mover's full state (position, velocity, and every timer the step reads: coyote, jump
  buffer, jump cooldown, air kind, rise flag, air cap, crisp own/nv/frame, mantle/climb state), written by the mover.
- Client: `PredictionClient<PlayerMoveState>` (Prediction.cs). `LocalInput` steps the mover at once and remembers
  the input and the state it produced (128 ticks). `ServerState` compares the prediction for `LastSeq` with the
  server's (0.03 m, 0.25 m/s, plus an optional hidden-state check); off = restore the server state, replay every
  later input, add the jump to a visual offset that decays at 30/s (95 % gone in 0.1 s); over 8 m = no smoothing.
  `Suspend(true)` while the server drives the body (grab, carry, knocked, vehicle, frozen, eliminated: the
  `Suspended` bit); on resume the next server state is taken as is.
- The predicted body's own snapshot rows are ignored by the owner while not suspended (the puppet path is for
  other players, who stay interpolated: game_feel_guide.md:44).
- Off by default (`ModeBase.PredictMovement`); the slice turns it on only in the prediction lab (4.3 step 7).

### 1.8 Late join and spectators

Order on the server when a peer registers (keep it; every step is reliable and FishNet keeps reliable order):

1. `Players` roster and `BotsMode` to everyone (net.gd:292-301, :340-346).
2. `LoadMode(mode_id)` to the joiner (game.gd:330), then every `Spawn` in the spawn log (game.gd:331-333).
3. The joiner's body: `spawn_player` (game.gd:301-309, :334) broadcast to all, `Announce("%s joined")` (:335).
4. The mode's own catch-up (casino zones `_c_zones` on the next tick, casino_area.gd:355-360; world buttons answer
   the client's `ButtonHello` with every LED, world_buttons.gd:605-608; the HUD on its next 0.2 s).
5. Positions: still bodies arrive with the next full refresh (at most 1 s, game.gd:713). Keep that (no behaviour
   change); a moving body arrives with the next snapshot.
6. The client sends `HaveBody` when its own body exists (player.gd:269-288); only then does the server send `Hand`.

Spectators (`--spectate`): the same catch-up without a body (spectator.gd:206-215), in `Audience` but not in
`Players` (net.gd:27-31); `peer_zone` = "" so they get every zone (casino_area.gd:563-566).

### 1.9 Fake lag

`--fake-lag=MS,JITTER,LOSS` (main.gd:61-62): `FakeLagSpec.Parse` (already ported). Client: `UdpFakeLagProxy`
(port/core/Net/FakeLagProxy.cs, fake_lag.gd:89-152) on 127.0.0.1:0, then Tugboat connects to 127.0.0.1:proxyPort
(net.gd:104-114), a log line every 5 s with the transport's RTT (net.gd:155-164). Host: `HostInputLag` (2 legs).
FishNet's own latency simulator stays off (it would double the delay and draw from a different generator).

### 1.10 Dedicated server bootstrap and command line

`AppEntry.Awake` (port/unity/Assets/SmuckoDome/App/AppEntry.cs): `CultureInfo.DefaultThreadCurrentCulture =
InvariantCulture`, then `LaunchArgs.Parse(LaunchArgs.UserArgs(Environment.GetCommandLineArgs()))`
(port/core/Net/LaunchArgs.cs: main.gd:285-291; user args = after a lone `--`, else all, single-dash Unity flags
ignored). Flags the Godot server scripts and tools depend on, all kept with the same names and meanings:

| Flag | Meaning | Who passes it |
| --- | --- | --- |
| `--server --port=N` | dedicated room server on UDP N (default 9960) | directory.gd:293, tools/net_smoke.sh:17, main.gd:193-206 |
| `--room=NAME --pass=X --idle-exit=S --dir-port=P` | room name, password, quit after S s empty, heartbeat to the manager on 127.0.0.1:P | directory.gd:293-295; net.gd:165-194 |
| `--patch=FILE` / `--no-patch` | content pack (Godot only): accepted and ignored | directory.gd:293, boot.gd:5-7 |
| `--mode=ID --lab=X --short --debug` | first mode, lab scenario, 15 s rounds, status lines | main.gd:56-60, tools/net_smoke.sh:17, lab.sh |
| `--host --name=X`, `--join=ADDR --port=N`, `--bot`, `--spectate` | listen server, client, random-input test client, watcher | main.gd:3-8, :207-213, tools/net_smoke.sh:22 |
| `--fake-lag=MS,JITTER,LOSS` | 1.9 | main.gd:15 |
| `--close-when-unwatched` | quit when the last spectator leaves | main.gd:9, :204 |
| `--directory --rooms=A-B --max-rooms=N --content=... --http-port=9980 --watch=... --update-from=R --content-url=U --log-file=F --bug-file=F` | the room manager | server/windows/start-server.bat:33, directory.gd:83-127 |

`--headless` before `--` is a Godot engine flag; the Unity dedicated server build is headless by itself and ignores
it. The heartbeat (net.gd:173-194) is a JSON datagram every 2 s to 127.0.0.1:dir-port:
`{"op":"beat","port","name","players","names","max","mode","locked","version"}`, and an answer `{"op":"close"}` quits.
Phase 2 implements `--server` with `--room/--pass/--idle-exit/--dir-port` and the heartbeat, so the **Godot** room
manager could in principle supervise Unity rooms; but directory.gd:290-296 starts rooms with its own executable, so
in practice the manager is ported (or pointed at the Unity binary) in phase 3: open question Q2. The slice itself
runs one room: `SmuckoDomeServer.x86_64 -batchmode -nographics -logFile - -- --server --port=$LAB_PORT`.

Versions: `register` refuses a different content version (net.gd:251-258). The Unity build bakes
`Application.version` from the release tag; "dev" matches anything, as in Godot.

### 1.11 The Docker image

Built from the Linux Dedicated Server output (BuildScripts.LinuxServer, Mono). `port/docker/Dockerfile`, written in
phase 2 when the first server build exists:

```dockerfile
FROM debian:bookworm-slim
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates libstdc++6 && rm -rf /var/lib/apt/lists/* \
 && useradd --create-home --uid 10001 smucko
WORKDIR /srv/smuckodome
COPY --chown=smucko:smucko Builds/LinuxServer/ ./
USER smucko
EXPOSE 9960-9979/udp
ENTRYPOINT ["./SmuckoDomeServer.x86_64", "-batchmode", "-nographics", "-logFile", "-", "--"]
CMD ["--server", "--port=9960"]
```

`docker run -p 7900:7900/udp smuckodome-server --server --port=7900` for labs (never 9960-9980 on the VM). Logs go to
stdout. One container = one room until the room manager is ported (Q2).

---

## 2. Player body

### 2.1 Today

One `RigidBody3D` for every mode (player.gd:240-266): mass 60, capsule r 0.38 h 1.7, friction 0.8, angular damp 1.0,
never sleeps, collision mask 3. Each tick `_server_step` (player.gd:321-590) reads the input, applies a walk FORCE
(party: spring `(mv*spd - hv) * accel * mass`, :467; crisp profiles: `_crisp_push`, :467 and :989-1024), the platformer
air/jump/gravity forces (:468-494, :872-893, :962-971, :1026-1053), a self-righting torque and the upright lock
(:404-407, :929-959), knocks on a velocity jump over 9 m/s (:381-399), grabs and carries as spring forces between
bodies (:1488-1636, the spring at :1574-1616), slaps as impulses (:1996-2016), seats in vehicles (:2119-2141). Profiles: scripts/feel/profiles.gd
(ported: port/core/Feel/Profiles.cs). Modes using crisp rows: paintball.gd:222 and deadline/game.gd:254 (shooter),
floor_is_lava/game.gd:299 (platformer); everything else is party.

### 2.2 Two bodies, one component

`PlayerBody : MonoBehaviour, IPlayer` keeps ONE Rigidbody and switches how it is driven:

| Driver | When | Simulated by | Client sees |
| --- | --- | --- | --- |
| **Dynamic** (`isKinematic = false`) | party profile (always), and any profile while suspended (2.4) | PhysX on the server; forces as in player.gd | puppet (snapshots) |
| **Kinematic mover** (`isKinematic = true`, `KinematicMover : IPredictedMover<PlayerMoveState>`) | `MoveProfile != "party"` and `PredictMovement` on | our step on server and owner; collide-and-slide | owner: predicted; others: puppet |

Party modes keep the physics wobble (game_feel_guide.md:193: "Do not make the party modes crisp"). A crisp profile
without `PredictMovement` keeps the dynamic body with `_crisp_push` forces, exactly as today, so every mode ports
first with no behaviour change and turns prediction on after its labs pass.

How a mode switches body type: it does not at runtime. The body type is chosen at spawn from the loading mode
(`SpawnData` key `"body": "dyn" | "kin"`), and a mode load frees every body and spawns them again
(game.gd:214-218, :203-205), so the yard (party) and the next mode never share a body.

### 2.3 The kinematic step (KinematicMover.Step, server and owner)

Same order as `_server_step` minus everything server-only. Velocity math is already ported and checked against the
real player.gd: `CrispMove.Push` (:989-1024), `CrispMove.Air` (:962-971), `CrispMove.Vertical` (:1026-1053),
`CrispMove.JumpSpeed` (:876-879) in port/core/Feel/CrispMove.cs. The step then moves the capsule with
collide-and-slide (`IPhysicsQuery` capsule casts against static geometry and frozen bodies only; dynamic props are
pushed by the server's dynamic-collision pass, not predicted). Pieces and their source:

| Piece | Source |
| --- | --- |
| ground: centre ray 1.1 m, four feet rays at 0.26 m, normal.y > 0.6 | player.gd:819-839 |
| coyote 0.12 s, jump buffer 0.13 s, jump cooldown 0.22 s | player.gd:72-74, :448-453, :493-494 |
| air kind (own jump / fall / launch); launches keep plain gravity | player.gd:97-100, :909-926 |
| crisp ground velocity, strafe / back multipliers, sprint only on the ground | player.gd:426-432, :438-447, :467 |
| no-wall-push (drop the part of the move into static walls) | player.gd:846-869 |
| facing: turn to move or to aim (profile `turn`), instant yaw | player.gd:408-425 |
| moving floor: move relative to the body under you | player.gd:434-438 |
| upright: always (a kinematic capsule never tips) | player.gd:929-959 |
| mantle, step-up, climb (parkour modes): phase 4 with Floor Is Lava; the step returns "server-only" for them until then and prediction suspends | player.gd:1056-1372 |
| mods (`speed`, `boost`, `grip`, `lag`, `sway`) | player.gd:592-610 |

Everything that reads another player, a prop's state, a random number or a mode's server-only data stays out of the
step (game_feel_guide.md:43).

### 2.4 Suspension, carry, grab, knock-down

Prediction suspends, and a kinematic body turns dynamic (keeping its velocity), while: holding or being held
(player.gd:1488-1636 needs forces on both bodies, :1616 pushes the carrier back), knocked (`knocked > 0`, :296-299,
:398), seated (:2119-2141), frozen or eliminated. When it ends and the body is on the ground and upright again, the
server switches back to the mover, seeding its state from the Rigidbody (velocity into `crisp own` exactly like a
fresh `_crisp_push`, CrispState.Fresh). The owner learns it from `OwnStateMsg.Suspended` and follows snapshots in
between.

Carry, grab, throw, place, slap: ported unchanged as forces on dynamic bodies (server only). Carry classes and the
critically damped spring (player.gd:1574-1612) are mass-and-dt formulas: they port as numbers and are re-checked
with the hands labs (4.3 step 5).

Knock-down and "ragdoll": the Godot body has no bone ragdoll. Knocked = the self-righting torque and upright lock
turn off and the capsule tumbles (player.gd:404-407, :929-940), the model plays its KO pose (player.gd:2444-2485).
Port the same: dynamic capsule, angular locks off, the animator's KO state. A real ragdoll is an art-overhaul item.

### 2.5 Jolt to PhysX: retuning strategy

Rule (CONVENTIONS "Engine rules"): port numbers as written, mark `// TUNE: Jolt value`, then tune until the labs give
the Godot numbers. Targets come from the labs, not from constants:

| Profile | Steady walk | Steady sprint | t95 (to 95 % walk) | t_stop (< 0.25 m/s) | t_rev (90 % reversed) | Strafe / back | Tolerance | Source |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| party | **4.9** | **7.36** | **0.217** | **0.15** | **0.2** | 1.0 / 1.0 | 0.03 m/s, 1 tick (0.017 s) | profile_lab.gd:29-33, :165-170 |
| shooter | 4.8 | 6.8 | <= 0.10 + 2 ticks | <= 0.08 + 2 ticks | <= 0.05 | 0.9 / 0.8 | 0.25 / 0.35 m/s, 0.034 s | profiles.gd:30-31, profile_lab.gd:174-190 |
| platformer | 6.0 | 8.5 | <= 0.15 + 2 ticks | <= 0.12 + 2 ticks | <= 0.05 | 1.0 / 1.0 | as shooter | profiles.gd:32-33, profile_lab.gd:174-190 |

Plus: jump take-off 7.0 m/s (+0.3 at sprint) and ~1.45 m held height (player.gd:87-95), a sprint reversal never
knocks (tilt < 3 degrees, profile_lab.gd:180), the outside-push distances of `_pushes` (profile_lab.gd:195-230).

Party is a dynamic body, so the PhysX knobs matter: friction combine **Minimum** (Godot uses the lower friction of
the two unless a material is `rough`; the 4.9 steady walk on a 5.5 target is friction eating the spring), player
friction 0.8, never sleep, angular damping (Godot's `angular_damp` 1.0 and PhysX `angularDamping` integrate
differently: tune), mass 60, the capsule's 1.7 m is the total height in both engines. Tune in this order: walk and
sprint steady (friction), t95 / t_stop / t_rev (accel spring and friction), then reversal tilt (torque 1400 / 140),
then the knock threshold (9 m/s velocity jump) with the knock labs. Crisp profiles on the kinematic mover need no
physics tuning (the velocity is set), only the collide-and-slide skin (start 0.02 m).

---

## 3. Camera rig

`CameraRig : MonoBehaviour, ICameraRig` (port/unity/.../Game/IGame.cs:102-109), a straight port of
scripts/camera_rig.gd (322 lines), moved at render rate and never interpolated (camera_rig.gd:61-64):

- Orbit: mouse delta x sens (0.25 deg/px), capped at 120 px a frame, ignored 0.25 s after capture
  (camera_rig.gd:122-130); stick at 160 deg/s (x0.6 vertical, :148-153); pitch -70..40 (:7-8); zoom wheel x0.88 /
  x1.14 within 2.5..dist_max (:131-136). Rotation is never smoothed (game_feel_guide.md:145-146).
- Follow: the drawn body (TickInterp position, or predicted position + DrawOffset for the owner) + 0.9 m (+0.7 when
  looking up, :160-161); pivot eases at the profile's `follow` rate unless 12 m away (:185); the platformer lead and
  fall drop and the speed FOV (:226-241); the mode's `cam_bounds` room clamp (:177-187, :244-262).
- Arm: SpringArm3D becomes a sphere cast of radius 0.25 with margin 0.15 against layer 1 (:65-71) plus
  `Build.cam_clear` for collider-less scenery (:219-221); shorter when looking up (`UP_SHORTEN` 0.4, :9, :219).
- Shooter shoulder offset with its own wall ray, ADS zoom and `zoom_fov` (:37-44, :201-218, :270-275); close-ups
  (`override_xf`, :188-198); vehicle chase cam (:163-175); spectator follow (`watch_peer`, :34, :155).
- `to_world(stick)` and `aim()` feed the input frame (:305-313); `view()` is the labs' and bots' camera (:278-285).
- Settings (sens, pad sens, invert) from the settings store (:80-84, :316-322).

The pure parts (`room_clamp`, `room_exit`, `view`, `to_world`, `_up`, the `_profile_follow` filter) are a local-model
card with golden data (card L2-03 below); the engine part (spring arm cast, Camera component, FOV) is Claude's.

---

## 4. The slice

### 4.1 Scope

Boot -> Server screen (address, name) -> connect -> **the yard** (lobby.gd with only what the slice needs: ground,
walls, spawn points, the vote board and world buttons, the BOTS box; no casino, toys, courts, throws, titles, shop or
mirror: lobby.gd:46-49 PARTS minus all but BotsBoard) -> vote picks **Sprinkler Jump** (games/sprinkler_jump/game.gd,
802 lines) -> **pre-match** (prematch.gd, ready-up only: READY toggle, everyone ready -> MATCH IN 5..1; no practice,
no settings tabs beyond ROUNDS and BOTS) -> **three rounds** -> **results card** (results.gd, game.gd:427-438, 10 s,
game.gd:49) -> **back to the yard** (game.gd:388-392). Also "Back to the yard" by the host (game.gd:465-531).
No voice, no chat, no casino, no spectators in the slice (they are phase 3).

Why Sprinkler Jump: a round_mode game (the framework most modes share, round_mode.gd 728 lines), no mode RPCs at
all, and it exercises what the slice must prove: jumping on time (party body, server-judged:
sprinkler_jump/game.gd:477-511 tests the server body's feet against the arm), knock-down and tumble
(`_knock_out`, :514-538: impulse + `knock(3.0)`), shoves (`on_slap`, :565-571), slippery ground (puddles with meta
`slippery`, :155-161, read by player.gd:444-446), a kinematic entity puppet (the arm, `game.spawn("kinematic", ...)`,
:275-289), eliminations to the porch, bots (`bot_input`, :605-660), and the results awards (`extra_results`, :583).
Its labs (META "labs", :48) become the acceptance tests.

### 4.2 Files and components

Engine assemblies (Claude writes the skeletons; L = a local-model leaf card, 4.4):

| File | What | Source |
| --- | --- | --- |
| Net/FishNetFacade.cs | INetFacade over FishNet: envelope, Register<T>, ToAll/ToPeer/ToSome/ToServer, handlers, peer ids, SeqCounter/SeqFilter per peer | 1.2-1.6 |
| Net/SdPacket.cs | the broadcast struct + its FishNet serializer | 1.3 |
| Net/PredictionDriver.cs | IPrediction over Core PredictionClient; OwnState send/receive | 1.7 |
| Net/FakeLagHook.cs | starts UdpFakeLagProxy before connecting; RTT log line | 1.9 |
| App/AppEntry.cs | LaunchArgs, culture, NetworkManager, server/host/join/bot paths, heartbeat, idle exit | 1.10, main.gd:39-213, net.gd:155-194 |
| Game/GameSession.cs | IGame: tick order, modes, spawn log, late join, inputs, HUD 5 Hz, results state, end-early vote | game.gd:75-1180 |
| Game/Roster.cs | IRoster: register, names, colours, host pick, audience | net.gd:244-373 |
| Game/Snapshots/SnapshotSystem.cs | ISnapshotSystem over Core SnapshotSender / SnapshotReceiver / codec / zones | 1.5 |
| Game/Entities/EntityBase.cs, PlayerBody.cs, KinematicMover.cs, PropBody.cs, KinematicBody.cs | entities; PlayerBody per 2.2-2.4 | player.gd, prop.gd, kinematic.gd |
| Game/Entities/DrawnPose.cs | the visual child placed from TickInterp each frame | 1.5 |
| Game/Input/InputSampler.cs + SmuckoDome.inputactions | InputFrame from the Input System, PressTrack | game.gd:620-688, CONVENTIONS "Input" |
| Game/Camera/CameraRig.cs | 3 | camera_rig.gd |
| Game/UI/Hud.cs, PrematchHud.cs, ResultsCard.cs, VoteMenu.cs, ServerScreen.cs (UI Toolkit) | the screens the slice shows | hud.gd, prematch_hud.gd, results_card.gd, vote_menu.gd, menu.gd |
| Game/Modes/RoundModeBase.cs (exists as a skeleton) | round machine | round_mode.gd |
| Game/Prematch.cs | ready-up subset | prematch.gd:115-300 |
| Modes/Lobby/LobbyMode.cs | the slice yard + vote | lobby.gd:66-260, :660-940 |
| Modes/SprinklerJump/SprinklerJumpMode.cs + Core/SprinklerJump/SjRules.cs | the game | games/sprinkler_jump/game.gd |
| Tests/PlayMode/*.cs | the labs of 4.3 | see there |

### 4.3 Build order and the assertion that proves each step

Each step ends with tests that pass headless on the VM (`Unity -batchmode -runTests`, PlayMode) on
LAB_PORT .. LAB_PORT+19 (VM 7850-7869, PC 7800-7819; Tests/PlayMode/LabPort.cs). "Two-process" tests start a real dedicated server build and real client builds as processes.

| # | Step | Proven by |
| --- | --- | --- |
| 1 | Core net pieces | done: port/tests/Net (SnapshotTests, PredictionTests, FakeLagProxyTests) and Feel/CrispMoveTests; NetCodecTests once card L1-00c lands |
| 2 | FishNetFacade + Register/Players/Rejected | PlayMode: server + 2 clients in one process (FishNet supports several clients via separate NetworkManagers, **verify**) register, roster arrives on both in join order with the PALETTE colours (net.gd:21-25, :292-297); a version mismatch gets Rejected and is disconnected (net.gd:251-258); a stale UnreliableOrdered message is dropped (`SeqFilter.Dropped` > 0 under a reordering test transport) |
| 3 | GameSession tick, spawn/despawn, spawn log, snapshots | PlayMode: a prop moved by the server reaches the client within 2 snapshots; a still prop is not resent until the 30th; a 9 m move teleports (no slide frames); a late joiner sees every spawn-log entity and a still prop's real pose within 1 s (game.gd:713) |
| 4 | Party PlayerBody (dynamic) + InputSampler + CameraRig | port of profile_lab `profile_lobby` (profile_lab.gd:156-170): walk 4.9 +-0.03, sprint 7.36 +-0.03, t95 0.217, t_stop 0.15, t_rev 0.2 +-1 tick, strafe/back 1.0, faces movement; `knock_immune` (round_lab.gd) |
| 5 | Grab / carry / throw / slap on the dynamic body | port of lab_hands.gd `grab_tap`, `throw_tap`, `carry_class`, `grab_lag_60` (lab_hands.gd), `slap` |
| 6 | Two-process smoke | the Unity equivalent of tools/net_smoke.sh: dedicated server `--mode=lobby --short` + 3 `--bot` clients for 50 s, no exceptions in any log, `joined (peer` count = 3 |
| 7 | KinematicMover + prediction (lab mode only) | `profile_net`: a `--join` client with `--fake-lag=60,10,0` holding W in the platformer row on a lab platform: its own drawn body reaches 0.9 x walk within 1 tick of the press (prediction) instead of ~100 ms (profile_lab.gd:372-470, checks :455-465), `PredictionClient.Corrections` == 0 over 10 s with 0 % loss and < 5 with 2 % loss, final positions within 0.03 m of the server |
| 8 | Yard (slice subset) + vote + world buttons | `vote`, `vote_hoststart` (lobby.gd:849-903), `wbtn_basic` (world_buttons_lab.gd) |
| 9 | Round machine + Sprinkler Jump | `sj_jump` (7 timed clears, never hit, sprinkler_jump/game.gd:676-700), `sj_hit`, `sj_duck`, `sj_grace`, `sj_overtime`, `sj_match` (8 bots, whole match), `round_join`, `round_leave` (round_lab.gd) |
| 10 | Pre-match ready-up | `prematch_ready`, `prematch_net` (prematch_lab.gd) |
| 11 | Results card + back to the yard | `results_card` (results_lab.gd), `endmatch` (game.gd:533-551): the yard loads after RESULTS_TIME |
| 12 | The slice | two-process: dedicated server + 2 real clients (`--bot` driving input) with `--fake-lag=60,10,1`: yard -> vote Sprinkler Jump -> ready -> 3 rounds -> results -> yard; both clients log the same results card and end back in the lobby mode; zero exceptions. Then the owner plays it on the PC (FIRST_OPEN.md) |

### 4.4 Where the local model fills leaf code

Cards in the INVENTORY format; each has golden data from tools/port_export or a ported lab as its test.

| Card | Source | Target | Test |
| --- | --- | --- | --- |
| L2-01 | camera_rig.gd:244-285, :305-308 (room_clamp, room_exit, view, to_world, _up) | Core/Feel/CameraMath.cs | golden (static funcs, exportable) |
| L2-02 | camera_rig.gd:226-241 `_profile_follow` filter | Core/Feel/CameraFollow.cs | golden (copy the body into a RefCounted in the exporter, as snap.gd does for the follow) |
| L2-03 | profile_lab.gd:292-360 `_trial` / `_reverse` statistics | Core/Feel/ProfileTrial.cs | hand cases; used by the Unity labs of steps 4 and 7 |
| L2-04 | results.gd (176) | Core/Modes/Results.cs | golden: build / early from fixed modes |
| L2-05 | round_mode.gd rules (round counts, winners, sudden death, points) without game calls | Core/Modes/RoundRules.cs | golden + round_lab assertions |
| L2-06 | sprinkler_jump/game.gd pure parts: `_eta`, `_gap_angle`, `_arms`, ROUNDS_CFG, the hit test of `_hits_tick` as a function of (pos, angles) | Core/SprinklerJump/SjRules.cs | golden |
| L2-07 | sprinkler_jump/game.gd `bot_input` | Core/SprinklerJump/SjBot.cs | golden with seeded global random |
| L2-08 | prematch.gd ready-up state machine (:133-300) | Core/Modes/PrematchClock.cs | prematch_lab assertions |
| L2-09 | hud.gd / results_card.gd / prematch_hud.gd layout | UI Toolkit panels | screenshots compared by the owner (no golden) |
| L2-10 | player.gd `_unwall`, `_feet_ground` decision logic over IPhysicsQuery results | Game/Entities/KinematicMover parts | PlayMode with fixed colliders |
| L2-11 | the voice relay targets (voice.gd relay_targets) | Core/Net/VoiceRelay.cs | golden (phase 3) |

Not for the local model: FishNetFacade, GameSession tick order, SnapshotSystem adapter, PlayerBody driver switch,
KinematicMover collide-and-slide, PredictionDriver, CameraRig engine part, the PhysX tuning.

---

## 5. Risks and unknowns

- **R1 FishNet API details (verify).** Broadcast registration and send signatures, the length-prefixed segment
  writer, `GetMTU`, several clients in one PlayMode process, and what 4.7.4 does with an unreliable packet larger
  than the MTU. Chunk sizing from the MTU avoids relying on the last one.
- **R2 Tick alignment.** FishNet's TimeManager may run 0..n ticks per frame. GameSession must do all simulation in
  OnTick (never Update) so labs measured per tick stay valid. The client tick that numbers inputs is the local
  TimeManager tick, not the server's; nothing requires them to match.
- **R3 Interpolation with script-stepped physics.** Unity's Rigidbody interpolation runs only with the automatic
  FixedUpdate simulation (**verify** in 6.3). The design uses TickInterp for every drawn body instead; CONVENTIONS
  "Interpolation" should be updated once verified.
- **R4 PhysX feel.** The party body's numbers come from Jolt friction and damping; reaching 4.9 / 0.217 within one
  tick may need a custom friction model (apply the walk spring with friction modelled in code) if PhysX's friction
  anchors behave differently. Budget a day for step 4.
- **R5 Kinematic collide-and-slide vs Jolt contacts.** Step-ups, edges and moving floors felt right because Jolt
  solved them; the mover must reproduce `_feet_ground`, step-up and moving-floor riding by hand. Only the
  predicted modes are affected, and none is in the slice.
- **R6 Hidden state in prediction.** A replay is only exact if every timer the step reads is in PlayerMoveState.
  The test harness (PredictionTests) catches a missing field as non-zero corrections in a lossless run: the Unity
  lab of step 7 must assert exactly that.
- **R7 Party modes are server-judged and unpredicted.** Sprinkler Jump judges jumps on the server body, ~RTT/2 +
  one snapshot behind the player's screen, as today in Godot. The slice keeps that (no behaviour change); see Q3.
- **R8 Content updates.** Godot friends download new mini-games as a content pack from the server (boot.gd:1-45,
  main.gd:236-290). Unity has no equivalent for code (Mono could load assemblies, IL2CPP cannot). See Q1.
- **R9 Throughput.** FishNet adds per-packet headers and batches per tick; 16 players x 30 Hz x 32-row chunks is
  ~40 KB/s per client as in Godot. Measure with the step 6 smoke at 16 bots.
- **R10 Determinism of the mover across Mono builds.** Client and server run the same Mono code with float math; x87
  vs SSE differences do not apply on x64, but `MathF` vs `Math` must match between the two sides (they do: same
  assembly). Different CPUs could still differ in the last bit through FMA in the JIT: corrections then appear as
  tiny (< 1e-5) errors, below the 0.03 m margin.

## 6. Open questions for the owner

1. **Updates without content packs.** Friends' games now fetch new mini-games from the server. In Unity a new mode
   means a new client build. Options: (a) a full client download each release (simplest; a launcher or Steam later),
   (b) Addressables for levels and art only, code still needs a new build. Which do you want for the first Unity
   release?
2. **Room manager.** The slice runs one room per process. Port the room manager (directory.gd: lobbies, browser,
   heartbeats) as a separate small Unity or plain .NET program in phase 3, or keep the Godot manager running Unity
   rooms during the transition?
3. **Prediction in party modes.** Sprinkler Jump (and other jump-timing party games) would feel better with the
   owner's own body predicted, but that changes the wobble body. Keep party modes server-only as now (the design's
   default), or try a predicted party body for jump-timing games after the slice?
4. **Slice game.** The design picks Sprinkler Jump (small, round-based, no mode RPCs, uses jump, knock and shove).
   Fine, or would you rather the slice be a mode you play more?
5. **Docker.** One container per room, ports mapped by hand, until the room manager is ported: acceptable for the
   first Docker deployment?

---

## 7. What is already written (engine-free, in port/core, tested with dotnet)

| File | What | Checked by |
| --- | --- | --- |
| Core/Gd/GdQuat.cs | Godot Quaternion dot / length / normalized / slerp, canonical sign | golden/snap/quat (600 cases) |
| Core/Net/SnapshotSender.cs | game.gd:708-775 send side, SnapshotRules, SnapRow, SnapEntity, SnapChunk pool | golden/snap/send (12 worlds x 33-62 frames, exact) |
| Core/Net/SnapshotReceiver.cs | game.gd:778-827 + the puppet follow; per-entity stale tick; IPuppet | golden/snap/recv (30 scenarios x 40 ops) + hand tests |
| Core/Net/SnapshotCodec.cs | wire layout + SnapshotMsg | layout and round-trip tests |
| Core/Net/InterestZones.cs | casino_area.gd:551-566, game.gd:760-769 | golden/snap/zones (120) + recipients test |
| Core/Net/SeqFilter.cs | Seq16, SeqCounter, SeqFilter | wrap and drop tests |
| Core/Net/Prediction.cs | IMoverState, IPredictedMover<T>, PredictionClient<T>, ServerInputQueue | client/server simulation over a lossy jittery link |
| Core/Net/InputWire.cs | InputMsg, InputSanitize (game.gd:697-705), OwnStateMsg | sanitize test (messages need NetWriter, card L1-00c) |
| Core/Net/FakeLagProxy.cs | fake_lag.gd:89-152 relay (queue + UDP thread), game.gd:675-684 HostInputLag | draw-order test against a twin spec, loopback relay tests |
| Core/Net/LaunchArgs.cs | main.gd:285-291 and the server flags | room-manager command line tests |
| Core/Net/TickInterp.cs | render interpolation + game.gd:872-887 teleport guard | hand tests |
| Core/Feel/CrispMove.cs | player.gd:962-971, :989-1024, :1026-1053, :876-879 | golden/snap/crisp (40 x 50 steps), golden/snap/pk_air (300) + hand cases |

Golden data: `tools/port_export.sh snap` (tools/port_export/snap.gd) runs the real game.gd, casino_area.gd and
player.gd (via subclasses and duck-typed stand-ins; nothing enters a scene tree during an export).

Interface changes made for phase 2: `IPredictedMover` moved to Core.Net as `IPredictedMover<TState>`;
`IPrediction.ServerState` takes an `OwnStateMsg`; `SnapshotRow` / `SnapshotRules` moved to Core.Net
(`SnapRow`, `SnapshotRules`); MessageIds 17-19 added.

## Verified in the editor (PC, Unity 6000.3.30f1 + FishNet 4.7.4, 2026-12-09)

These answer every **verify** above; file:line refer to the FishNet package root.

- **MTU.** `TransportManager.GetMTU(byte channel)` (Runtime/Managing/Transporting/TransportManager.cs:435); Multipass
  overload `GetMTU(int transportIndex, byte channel)` (:452). It already subtracts reserves (1 + SetMTUReserve, default 1).
  Measured 1280 on Tugboat for both channels. Size chunks from GetMTU minus our envelope.
- **Segment writer.** `Writer.WriteArraySegmentAndSize` (Writer.cs:551) / `Reader.ReadArraySegmentAndSize` (Reader.cs:619).
  The length is a packed varint (WriteInt32 packs), so the envelope is not a fixed 7 bytes; WriteUInt16 also packs:
  use the `*Unpacked` methods where a fixed width matters. ReadArraySegment returns a slice of the reader's buffer:
  decode inside the callback. Hand-written WriteX/ReadX extensions for an IBroadcast struct are picked up by codegen.
- **Broadcasts** (`T : struct, IBroadcast`). Server: `RegisterBroadcast<T>(Action<NetworkConnection,T,Channel>, bool
  requireAuthentication = true)`, `Broadcast<T>(NetworkConnection, T, bool requireAuthenticated = true, Channel = Reliable)`
  plus HashSet / NetworkObject / all-clients overloads (ServerManager.Broadcast.cs). Client: `RegisterBroadcast<T>(Action<T,Channel>)`,
  `Broadcast<T>(T, Channel = Reliable)` (ClientManager.Broadcast.cs). With no Authenticator every connection is
  authenticated on connect, so our Register step is the only gate.
- **Several clients in one process: yes.** NetworkManager's private `_persistence` (NetworkManager.cs:227) defaults
  to DestroyNewest; set it to AllowMultiple in a prefab or via SerializedObject/reflection before Awake. InstanceFinder
  returns the first manager (warns), so tests use each manager's own references; each manager needs a
  SpawnablePrefabs object or FishNet logs an error that fails the test. Tested: server + 2 clients on UDP 7801.
- **Oversized unreliable packets** are split and sent on the reliable channel (TransportManager.cs:598-650);
  client-to-server packets are capped at 20480 bytes (:75). Keep our own chunking below the MTU.
- **R3 answered: Rigidbody interpolation works with SimulationMode.Script** in 6000.3.30f1 (probe stepping
  physics every 4th frame: Interpolate moved the transform on 40/40 frames, one step behind). TickInterp stays for
  network-driven bodies; local script-stepped bodies may use native interpolation. Re-check once at a real frame rate.
- **Step 2/3 corrections (PC).** FishNet's TimeManager defaults to 30 Hz and PhysicsMode.Unity: NetNode is the one
  place that builds FishNet and sets 60 Hz + Disabled; Boot.unity holds only AppEntry. Adding a NetworkManager from
  code in the editor logs "SpawnablePrefabs is null" from Reset/OnValidate, which fails PlayMode tests; NetNode mutes
  the logger for that one AddComponent. `FishNetFacade.UnreliableMtu` = GetMTU (1280) - 20 - 10 = 1250. Each
  GameSession owns a scene with a local PhysicsScene and steps it itself (server and clients in one process must not
  share a PhysX world); IPhysicsQuery must raycast through that PhysicsScene. Whether native interpolation runs for
  bodies in a manually stepped local PhysicsScene is untested: TickInterp stays for network bodies.
- **Unity tests.** The golden tests stay on .NET (`port/run_checks.sh`, System.Text.Json is not in Unity's profile).
  Unity EditMode/PlayMode tests call port/core directly as smoke tests and run the ported labs of 4.3.
- **Build.** Windows Mono player of Boot: 0 errors, 99 MB; exclude BurstDebugInformation_DoNotShip from zips.
  Build Profile assets (FIRST_OPEN step 6) have no headless API: the scene list is used instead.
- **Friction model (VM, 2026-12-10): keep PhysX patch friction + ImprovedPatchFriction, PGS, 6/1 iterations**
  (DynamicsManager.asset unchanged). What Jolt does (JoltPhysics master, Constraints/ContactConstraintManager.cpp):
  friction is per manifold, not per point: two tangent constraints plus one angular (twist) constraint at a friction
  centre (the average of the manifold's points), a single budget mu x the sum of the points' normal lambdas from the
  previous iteration, clamped as a circle; solved before non-penetration in each velocity step; warm-started; no
  position-level friction, no anchors, no static/dynamic split. Godot overrides the combine to
  `abs(min(f1, f2))` (modules/jolt_physics/spaces/jolt_space_3d.cpp; Jolt's default is sqrt(f1 f2)) and runs 10
  velocity / 2 position steps, speculative distance 0.02, slop 0.02, Baumgarte 0.2. So patch friction is the
  closer PhysX model in kind; per-point TwoDirectional is not.
  Evidence: full suite per option, every lab vs Godot 4.7.2 in this worktree. Godot's bot sims are not repeatable
  (lc_overtime 5.5 / 5.9 / 11.5 / 17.9 s, lc_small 23-40 s, da_hit fridge 8-14 m, elev_events lean 18-33 deg over
  runs), so only the scripted labs separate options:

  | lab (Godot) | patch+improved (kept) | TwoDirectional (+/- improved) | OneDirectional | patch, no improved | TGS | 10/2 iterations |
  |---|---|---|---|---|---|---|
  | bridge_cantilever min_z (3.44) | -1.63 climbs | **3.45** | -1.55 | -1.63 | 3.10 | -1.63 |
  | carry_class over: speed / held (1.361 / held) | **1.360 / held** | 3.50 / lost grip | 1.42 / held | 3.93 / lost grip | 1.360 | 1.360 |
  | tape box2_followed_m (7.1) | 6.5 | 5.7 | 6.5, Use rips it | 1.4, falls off | 6.2 | 6.6 |
  | tug_tape flag_x / moved while taped (0.3 / 0.42) | -0.79 / 0.57 | -1.01 / 1.20 FAIL | -0.57 / 0.59 | -0.89 / 0.55 | not taped | -0.79 / 0.57 |
  | bridge_1v1 / 3v3 (bots build, a team wins) | ok / ok | never build (240 s) | ok / one team never builds | ok / ok | ok / one never builds | ok / ok |
  | other | - | lc_three FAIL | Bridge tilt 3.2, ElevBots | LcSit, MowRam, Drive | 6 Tug labs, DaHit | BumperStages * |
  | suite | 193/194 ** | 187/194 | 189/194 | 188/194 | 187/198 | 197/198 |

  Profile / Prediction / SprinklerJump / Hands numbers: no change under any option except the carry and tape rows
  above (profile_lobby walk 4.9, sprint 7.36, t95, t_stop, t_rev identical in every run). TwoDirectional fixes only
  the cantilever and breaks carry (the over-heavy box slips out of the hands), tape and both bridge sims: rejected.
  10/2 iterations (Jolt's step counts) moved no scripted lab beyond 0.1 and is not adopted. (* games/bumper/game.gd:1293
  ends bumper_stages at the post of a decided match, the Unity lab at Done, so a tie round can reach it: a lab-port
  gap, not physics. ** the one failure was a port clash with a Godot lab.)
  A Coulomb edge rule in PlayerBody (scratchpad experiments, not committed): dropping the push into an edge the
  walk force can't climb, plus taking the up-slope velocity off at mu Jn / m after each step, holds the cantilever
  (min_z 3.48) but freezes the bots in bridge_1v1/3v3 at lips Godot's bots climb (an 18 cm edge, n.y 0.52, which
  Coulomb with mu 0.7 says no push can climb). So Jolt doesn't hold plain Coulomb at a capsule-edge contact either
  (the capsule can roll over it; the budget uses last iteration's lambda). Matching both needs a fitted share of mu,
  which fits two runs and nothing else. The velocity-only part alone doesn't hold: PhysX makes the ~0.2 m/s
  up-slope slip again inside every step. The cantilever stays a known difference (BridgeLabTests notes it).

- **Physics parity batch (PC, 2026-12-10): documented gaps, the tests assert what holds.** Found when Build.Prim stopped
  giving visual-only parts a collider for the rest of their first frame (`Object.Destroy` waits for the frame's end; a
  flattened Unity cylinder primitive's default CapsuleCollider is a 0.6-1.1 m sphere: Tug's mud patches were invisible
  hills for a hand-ticked test's first 120 ticks). Godot gives none of these parts collision (Build.model / nocol).
  First lead for the batch: **rope pin-joint stiffness vs Godot's PinJoint3D**.
  - **TugTape** (tug_tape; Godot and Unity each deterministic, 4 identical Godot runs): same tape at 1.53 s, same slack
    (haul 3.2 m), hold point, facing and leash. Unity's rope chain lies 0.1-0.2 m further -z (grip point z -1.15 vs -1.03 at
    1.0 s, -0.78 vs -0.61 at 1.52 s; Godot's straightens back to about -0.5 under BLUE's pull), so its free tail curls under
    BLUE's walking dummy: rolling on the round segments flings it 2.6 -> 19 m/s in 3 ticks (1.67-1.72 s), dv > 9 knocks
    it, a knocked player drops the rope (grip gap only 1.31 m). Godot's dummy walks beside the tail (peak 11 m/s at
    2.02 s), keeps hold (349 held frames) and the beat heaves tear the tape at 5.85 s.
  - **Bridge3v3** (bridge_3v3, bots): without the phantom zone table (Unity's stand-in box for Godot's collision-less
    Build.model table), BLUE places 3 of 4 pieces (RED built at 10.67 s, RED wins); Godot builds both (9.42 / 12.92 s).
  - Also in the batch: the sofa tilt, the plank-edge climb, Siege's fort snap drift / hut recliners / toilet bucket query.
  - **Paintball map_culdesac: CLOSED (VM, 2026-12-10), not a physics gap.** Godot traced with the same per-tick log: its
    bots loop at a door the same way and slide along the wall at the same speed (the crisp controller's equilibrium:
    0.35 m/s for a 0.1 stick component into the wall, 1.1 m/s for 0.3, the same in a hand model of CrispMove; Godot's
    body is slick while walking, so no wall friction there either). The real cause: pb_bots caches the waypoint links
    on the first bot think, and on that first tick Unity's PhysicsScene still had the new level colliders at a stale
    pose (auto sync off; Godot places a body before it enters the tree). Unity's link table let the inside front-door
    point (-9,0,0) link straight through the wall to the street (65, 69), so bots popped the door point and pushed
    into the wall next to the door at a 20-25 deg angle, over and over (stuck 8.5 s). Fix: GameSession syncs
    transforms after BuildStatic and after the load's spawns. Links then match Godot's (bar a few long ones); stuck
    3.1 s (Godot 2.6-5.5). The test asserts Godot's < 8 again.
  - **Neighbor Siege fort snap + toilet bucket: closed (2026-12-10, per-body cap).** EntityBase.SoftSettle caps a body's
    Rigidbody.maxDepenetrationVelocity at 3 m/s for 1 s (a contact takes the lower cap of its two bodies): Siege's bought
    ammo spawned into the bucket. SoftSettleIfBuried (ModeBase.Respawn, modes with SoftRespawns: Siege) caps a respawned
    player only while it overlaps static level geometry (at most 1 s). Fort 4 pieces / hp 43.1 / hut_left 1 / 3 wrecks,
    toilet 3.47 s / 8 -> 0 / 32.8 / land_err 2.22; the global-cap-sensitive labs below unchanged. (A respawn cap in every
    mode moved critter_balance: big critters respawned at y 1.0 are buried too.) History:
    Traced per tick: the toilet is bought into the bucket on top of the junk already there (Godot and Unity the same spot,
    y 1.37); 0.45 s later PhysX shoves it out at 5.5 m/s up (a junk piece shifting under it), it lands 1.5 m off and the
    shot leaves it. Jolt resolves overlap in its position steps (Baumgarte 0.2, 2 steps) and leaves no velocity, so
    Godot's toilet stays. The fort is the same: the lab respawns the host 0.3 m into the ground and PhysX's lift out (up
    to the default 10 m/s, kept as velocity) nudges it out of the 2.8 m snap radius. DynamicsManager
    m_DefaultMaxDepenetrationVelocity 10 -> 3 gives Godot's numbers: siege_fort 4 pieces, hp 43.1, hut_left 1, 3 wrecks
    (Godot 4 / 39.7 / 1 / 3), siege_toilet flies 3.53 s, hut 8 -> 0, tower 39.0, land_err 1.81 (Godot 3.47 / 8 -> 0 /
    40.5 / 1.72). Not committed: as a global setting it moves the chaotic labs both ways. At 1 m/s: Big Rick Spawns (66%
    notch never reached in 64 s; Godot's own boss_run misses it in one of two runs too), critter_match (a 14.4 s round),
    lava_float (sofa 11.6 deg). At 3 m/s: critter_balance (skunk 82%), paintball_map_culdesac (cover_reached 0),
    siege_load (the melon left in the bucket) and siege_ride (a tire hits the tower). Next step: cap it per body only
    where Godot creates overlap on purpose (a respawn, a bought / spawned prop into a full bucket), or re-baseline those
    labs once against Godot with the global cap. **Hut recliners: not a gap.** Godot's siege_hut is not repeatable: hp
    94.4 (the PC, once), 9.0, 0.0, 0.0 (VM), hut_left 6 / 0 / 0; Unity hp 15.4, hut_left 6 is inside that spread.
  - **TugTape: closed (VM, 2026-12-10): the rope's solver iterations.** Traced the hauler per tick in both engines
    (Godot headless --fixed-fps 60 on LAB_PORT 7871; position, velocity, walk push, grip spring, leash, the _unwall rays
    and, in Unity, the contact impulses). Identical to 1 mm and 0.01 m/s for 36 ticks. First divergence, tick 37
    (0.617 s): the host walks into rope segment E5 (the neighbour of the one he holds, which has the grab's collision
    exception): Godot loses 0.36 m/s of vz that tick, Unity 0.98 m/s (impulse 46 N s from a 4 kg segment). PhysX
    solves an island at its bodies' highest solver count and Rope.cs gave the segments 40 / 12 (for the old tug_8v8
    gap guard), so the chain answered like a far heavier body; the walk stalled at z -0.59, BLUE's dummy later rolled
    onto the tail and was knocked off, and the tape never tore. With PhysX's defaults (6 / 1) ticks 37-39 match Godot
    (vz -2.84 / -2.32 / -1.95 vs -2.79 / -2.32 / -1.96) and tug_tape passes: taped 1.53, torn 5.85, held 350 frames, gap
    0.91, on_beat 3 (Godot 1.53 / 5.85 / 349 / 0.91 / 3). The other Tug labs move to or toward Godot (tug_even max
    |flag| 0.06, was 0.23, Godot 0.02; tug_1v1 drift 0.02, was 0.06, Godot 0.01; tug_bots RED 2-0, rope_share 0.76, was
    2-1 / 0.66, Godot 2-0 / 0.77; balloon thrown 7.91 m at 2.93 s, Godot 7.95 / 2.92; tug_8v8 gap 0.97, holding 16).
    Left over (not chased): from tick 38 Godot's contact with E5 also shoves the host +x (vx 0.31 by 0.67 s, Unity 0.03:
    the segment is Jolt's CylinderShape3D, Unity's a convex hull of the cylinder mesh), so Godot's _unwall middle ray
    grazes RED's stump at 0.70 s and he slides round it (x drift 0.45 m, haul 2.15 m in the first second); Unity's ray
    misses, he stays against the rope (drift 0.12 m, 1.74 m). Hence flag_x -0.77 vs 0.3 and flag_move_while_taped 0.08
    vs 0.42 (both under the lab's 1.0).
  - **Bridge3v3: open (a bot jam, contact dynamics).** Traced both. BLUE's third piece: bot 900 carries it to the slot's
    stand spot (7.2, CANAL+1.3) while 904 (nothing left to fetch at first, walking to the pile) is pinned on that spot
    between 900's plank and 902. Godot has the same jam and it clears at 8.3 s when 904 is shoved behind 900 (third
    piece at ~8.6 s, built 12.92); in Unity 904 is pushed along x onto the spot instead and the jam holds to 20.8 s, so
    the fourth piece never goes on in 245 s. No single physics setting found; the depenetration cap doesn't change it.
  - **FIL sofa tilt: open (kinematic players).** Godot's 38 deg is not three people standing on one end: they fall off
    the sides within 0.5 s and the sofa rolls onto the one standing in the lava beside it (local y -0.4, z -1.15: his
    capsule props the side). Unity's KinematicMover players press down only while standing on it (PlayerBody.Kin, 60 kg
    at the ground ray) and push nothing sideways, so the sofa stops at ~16 deg. Closing it needs the mover to push dynamic
    bodies it touches (R5), not a tuning change.
  - **Plank-edge climb (cantilever): open**, as recorded under "Friction model" above (not reworked in this batch).
## Owner answers (2026-12-09)
1. **Slice game:** Sprinkler Jump is fine.
2. **Distribution:** Steam is the target, but approval may take a month or two, so Claude decided the interim:
   - Ship the full client per release as a zip on GitHub Releases, for Windows and Linux.
   - At startup the client checks the latest release version, the same way the server's room manager already checks GitHub.
   - If its build is older, it shows a symbol and a sound (no text notice) and offers to download and replace itself.
   - No separate launcher. Steam replaces this once approved.
   - New mini-games ship inside client releases (no code content packs).
3. **Room manager:** port it. Going forward the project is Unity only. The Godot work in progress now (the Floor Is Lava rooms and critters) is the last Godot work; everything after it is built in Unity.

## Room manager port (2026-12-09)
Done: standalone .NET 8 console program `port/roommanager/` (README.md there: flags, Windows/Linux/Docker deployment),
logic in `port/core/RoomManager/` (golden area `roommanager`: the real directory.gd run on 19 protocol scenarios, plus
versions, natural sort, names and panel helpers; scenario tests for spawn, reap, idle exit, close, update, watch, HTTP).
Same UDP protocol, heartbeats and flags. Rooms are the Unity dedicated server (`--content=SmuckoDomeServer-<os>.zip`
or a folder, `--room-exe`), started with `-batchmode -nographics -- <the Godot room flags>`. The auto-update installs
the release asset `SmuckoDomeServer-windows-x64.zip` / `SmuckoDomeServer-linux-x64.zip` (release notes still carry
"Content version `X`"); the build's `version.txt` is the version clients see. The server window became an HTML status
page on --http-port (LAN only by default). Docker: one container runs the manager and its rooms (Q5 resolved).
