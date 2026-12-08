> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every citation below was read
> from the code in this clone; verify before relying on a detail.

# Duct Tape Bridge — Unity Port Notes

Mode id `bridge`, registered at `scripts/game.gd:36`. One mode file, no helper directory:
`scripts/modes/tape_bridge.gd` (1506 lines) extends `scripts/modes/mode.gd` (line 1).

## Summary

RED vs BLUE team race over a storm drain, 2–16 players, single round, 240 s
(`scripts/lobby.gd:8,26`; `scripts/modes/tape_bridge.gd:24,84`).

- A WALL splits the yard down the middle (x = 0): RED's half is x < 0, BLUE's is x > 0, each with
  its own junk pile (`tape_bridge.gd:3-5,120-122`). The wall is up 30 s, then sinks into the
  ground for 15 s of "raid time", repeating; when it closes, anyone on the other team's half is
  sent home (`tape_bridge.gd:32-34,169-219`).
- A 6 m-wide storm drain (canal, z ∈ [-3, 3]) runs across the middle (`tape_bridge.gd:20`). Each
  team has a lane at x = ±6 with 3 stakes on each bank and a thin concrete post in the drain
  (`tape_bridge.gd:21-23,268-287`).
- Players carry junk (planks, barn doors, a ladder) from their pile to their lane. A client-side
  ghost shows where the piece will snap (stake → pier → taped junk, turning with aim); **Use**
  tapes it down at every contact. Use while holding a taped piece **rips** it; **Slap** then throws
  it (`tape_bridge.gd:6-9,389-454,479-494`).
- The drain keeps filling: water rises all round, a flash flood starts at 150 s. Loose junk in the
  water is swept away; taped junk under water goes soggy and lets go (`tape_bridge.gd:25,656-699`).
- The bridge is required: a body in the air over open water with no deck under it keeps at most
  3.5 m/s of horizontal speed and falls twice as fast, so nobody jumps the drain; standing on the
  thin post slips you off (`tape_bridge.gd:10-12,26-27,760-789`).
- **Win condition:** first team with *everyone* across (z < -3.3, above water) *and* its grill and
  cooler inside its BBQ zone wins (`tape_bridge.gd:9,710-718,721-730`). On timeout the winner is
  decided by the share of the team across, +0.5 each for the grill and cooler at the BBQ; tie =
  draw (`tape_bridge.gd:733-738,868-882`).
- Awards: Master builder (pieces taped), Saboteur (enemy tape ripped), plus shame awards for own
  goals, dunks and times sent home by the wall (`tape_bridge.gd:883-889`).

Design doc: `DESIGN.md:133-144`. How-to-play card: `scripts/intros.gd:88-93`.

## Files

| File | Role |
|------|------|
| `scripts/modes/tape_bridge.gd` | The whole mode: static yard, entity spawning, snap/ghost/placement, the wall, mode rules, water, scoring, HUD, results, labs and bots. Extends `mode.gd` (line 1). |
| `scripts/modes/mode.gd` | Base class: `build_static` / `server_start` / `server_tick` / `is_over` / `results_text` / `hud` hooks (lines 75-93), teams (615-656), respawn (207-215), tape config fields (52-54), awards (352-390), lab helpers (690-729), UNSTUCK (732-798). |
| `scripts/game.gd` | Match host: entity spawn/despawn + snapshots (238-299, 708-799), duct-tape joints (921-1065), fx/announce/results/HUD RPCs (1073-1179), the tick loop (355-422). Registers the mode as `"bridge"` (line 36). |
| `scripts/entities/player.gd` | Player body: movement, grab/carry/throw, the Use-while-holding hook `_use_held` → `mode.on_use_held` (1968-1986), prompt assembly (2495-2546), net_flags (303-318). |
| `scripts/entities/prop.gd` | Prop body (RigidBody3D): parts/mass/frozen setup (109-196), `state` → net_flags (253). |
| `scripts/entities/kinematic.gd` | AnimatableBody3D for the water slab and the wall (1-42). |
| `scripts/build.gd` | Static geometry helpers: `box` (433), `fence_wall` (418), `board` (574), `paint` (605), `model` (284), `surround` (326), `barrier` (704), `collider` (291), `add_parts` (633). |
| `scripts/audio.gd` | Sound events (`Audio.ui` / `Audio.at`, lines 3-14). |
| `scripts/fx.gd` | One-shot visuals: `poof`, `splash`, `tape` (134-205). |
| `scripts/interp.gd` | `Interp.drawn_pos` — where a body is *drawn*, used to place the ghost (13-18; used at `tape_bridge.gd:18,543`). |
| `scripts/bot_brain.gd` | Shared bot helpers: `skill`, `mem`, `driven`, `steer`, `unstuck` (24-126; preloaded at `tape_bridge.gd:1414`). |
| `scripts/controls.gd` | Input action bindings, built in code (9-36). |
| `lab.sh` | Lab runner: `bridge|bridge_*` → mode `bridge` (line 11); runs headless (91-93). |
| `tools/test_changed.sh` | Maps `scripts/modes/tape_bridge.gd` → the bridge labs (line 129). |
| `DESIGN.md` | Design doc, section 6 (lines 133-144). |
| `docs/designs/bots.md` | Bot design + audit table (bridge row: lab brain + raider). |
| `scripts/intros.gd` | How-to-play card text (88-93). |
| `audio/music.txt` | Music: `The_Builder.ogg` (Kevin MacLeod, CC BY) is the `bridge` set (line 16; picked via `scripts/music.gd:39-45`). |

Preloads inside the mode file: `Audio` and `Interp` (`tape_bridge.gd:17-18`), `BotBrain`
(`tape_bridge.gd:1414`). `Build` comes from the base class (`mode.gd:5`).

## State (server-side variables that matter)

All in `tape_bridge.gd` unless noted.

| Variable | Line | Purpose |
|----------|------|---------|
| `water` | 41 | The water slab entity (kinematic). |
| `water_y` | 42 | Current water height; rises `WATER_START` (-1.6) → -0.25 → 0.14 (`WATER_START` 30; curve 657-659). |
| `grills`, `coolers` | 43-44 | `[eid, eid]` — each team's BBQ items. |
| `junk` | 45 | Array of junk entity ids (server). |
| `placed_by`, `rips`, `self_rips`, `dunks`, `sent_home` | 46-49, 65 | Per-peer counters for awards (pieces placed, enemy tape ripped, own tape ripped, falls, times sent home by the wall). |
| `snaps`, `lost` | 50-51 | Tape snaps and junk swept away (results lines). |
| `across` | 52 | `[count, count]` — players across per team, recomputed each tick (710-715). |
| `winner` | 53 | Team id or -1. |
| `_junk_t` | 54 | Timer for the neighbour's junk toss (every 35 s, 666-672). |
| `_t` | 55 | Round elapsed seconds. |
| `_sog`, `_wet` | 56-57 | Per-junk-id seconds under water / loose in the canal (soggy + swept logic, 673-699). |
| `_flood_said` | 58 | One-shot "FLASH FLOOD" announce (662-664). |
| `wall`, `wall_open`, `_wall_t`, `_wall_warned`, `wall_opens` | 60-64 | The wall entity, its phase, phase timer, warn latch, open count. |
| `posts` | 756 | The two mid-drain post entities (slip-off rule). |
| `_held_bbq` | 757 | grill/cooler id → true while held (throw-capping, 790-802). |
| `_rules_t` | 741 | 1 s timer for the grill mass retune (803-810). |
| `teams` | `mode.gd:55` | peer → 0/1 team plan (`team_of`, `mode.gd:623-631`). |

Client-side only: `_ghost`, `_ghost_mat`, `_tape_marks`, `_local_plan` (the snap preview, 68-71),
`_wall_c`, `_c_left`, `_c_open` (wall sound state, 73-75), `_lab_planks`, `_lt`, `_lab_step`,
`_bots`, `_lab_rips` (labs/bots, 903-906, 1415).

Constants that matter: `CANAL` 3.0, `LANES` [∓6], `STAKE_DX` [-1.2, 0, 1.2], `PIER_DEPTH` 0.3,
`ROUND` 240, `FLOOD_AT` 150, `OPEN_MAX_V` 3.5, `GRILL_BIG` 55 / `GRILL_SMALL` 30 kg, `WATER_START`
-1.6, `ZONE_HALF` (2.6, 3.0, 2.0), `WALL_CLOSED` 30 / `WALL_OPEN` 15 / `WALL_WARN` 5 / `WALL_H` 5 /
`WALL_THICK` 0.4 / `WALL_CLEAR` 0.75 (`tape_bridge.gd:20-39`).

## Flow

### `build_static` (every peer, must be deterministic; `tape_bridge.gd:230-265`)

1. `wall_in((-15,-10,-13), (15,0,13), 55.0)` — invisible player-only hard walls around the map
   (line 231; `mode.gd:227-244` → `Build.barrier`, layer 2).
2. Two grass banks (30×1×10 at z = ±(CANAL+5)), dirt drain walls, a dirt drain floor at y = -5
   (lines 233-243).
3. Team-tinted half-grass (paint only, no collider, 236-240), fences around the yard (244-248),
   hazard-yellow stripes where the wall sinks (250-251).
4. Per team: BBQ zone paint, a "RED BBQ"/"BLUE BBQ" board, a table + burger + hot-dog Kenney models,
   and "RED SIDE"/"BLUE SIDE" ground paint (252-260).
5. `Build.surround` suburban scenery; its decorative ground plane is sunk to y = -5.4 so it doesn't
   cover the drain (261-265).

### `server_start` (server only; `tape_bridge.gd:268-327`)

1. Per team, per stake x-offset, per bank: a stake — a frozen, ungrabable prop (mass 500) with one
   `sock` point on top, team-coloured (`_anchor`, 330-336; stakes 269-276).
2. Per team: the mid-drain **post** — a 3.8×5.0×0.3 frozen prop at (lane, -2.45, 0) with 6 `sock`
   points (where the old 1.2 m pier's were), team-coloured cap (277-287).
3. Per team junk pile at x = ±2.3 (`_pile_x`, 116-117): 4 planks (3.4×0.12×0.5, 14 kg), 2 barn
   doors (3.0×0.1×1.0, 18 kg), 1 ladder (multi-part, 9 kg) (`_junk`, 349-362; pile 288-295).
4. Per team: the grill (30 kg if the whole match has ≤ 2 players, else 55 kg; unbreakable,
   `fragility` 0) and cooler (20 kg) at the outer edge of the half (296-310; `grill_kg` 344-346).
5. The water: a kinematic 30×0.06×5.9 translucent slab at y = -1.6 (311-313).
6. The wall: a kinematic slab (0.4 thick, 10 m tall from the drain floor to WALL_H, 26 m long),
   translucent orange with team-coloured faces, a hazard top rail and 13 dark ribs, friction 0.1
   (314-327).

### `server_tick` (every physics tick, 60 Hz; `game.gd:379`; `tape_bridge.gd:651-718`)

1. `super.server_tick` counts `time_left` down (`mode.gd:83-85`).
2. `_wall_tick` (138-156): advance the phase; at ≤ 5 s left announce "WALL CLOSES IN 5" once; at 0
   flip open/closed; publish `net_flags`; slide the wall (drops at 4 m/s, slams up at 9 m/s).
   `_open_wall` (159-166) announces "WALL DOWN" + poofs; `_close_wall` (169-219) sends home
   trespassers (releasing their grabs and anyone grabbing them, 185-190), nudges people standing on
   the line off it (191-193), pushes loose junk off the line (194-204), sends a stolen grill/cooler
   home (205-218), announces "WALL UP".
3. `_lab_tick` (983-997) — lab scenarios only.
4. Water level: piecewise lerp over the round; at `FLOOD_AT/ROUND` announce "FLASH FLOOD"
   (656-664).
5. `_mode_rules` (762-810):
   - Over open water (canal, above y = -0.4, not grounded, not carrying, nothing solid under):
     cap horizontal speed at `OPEN_MAX_V` and apply an extra `9.8 * mass` downward force (double
     gravity) — a sprint jump (8 m/s) lands in the drain (766-779; constants `player.gd:20,134`).
   - Standing on a post (not on a taped deck over it): raycast down, then a sideways+down impulse
     and a 0.6 s knock — you slip into the drain (780-789).
   - A held grill/cooler that is let go keeps only its downward velocity — throws just drop them
     (790-802).
   - Every 1 s: retune each grill's mass to its team's size (30 kg for 1-2 players, 55 kg for 3+)
     (803-810).
6. Junk toss: every 35 s the neighbour throws one plank onto each pile (666-672).
7. Junk water logic (673-699): loose junk below the waterline in the canal for > 1 s is swept away
   (`lost++`, splash, despawn); taped junk under water for > 2.5 s goes soggy and untapes.
8. People in the water (`on_player_fell`, 813-816: splash, `dunks++`, respawn at own bank) and BBQ
   items in the water (`on_prop_fell`, 819-833: untape, release grabbers, reset to the yard,
   splash; junk is removed and counted lost) (700-708).
9. Score: recount `across` per team; if a team has everyone across and both BBQ items in its zone,
   `winner = t` and announce "RED/BLUE TEAM IS EATING!" (709-718).

### End of match

- `is_over` (849-852): `time_left == 0` or `winner >= 0` (bridge labs also flush their sim here).
- `game.finish_match` (`game.gd:427-438`) → `results_text` (868-890): winner line or the timeout
  score (share across + 0.5 per BBQ item, `_points` 733-738), "Bridge winners" note for the winning
  team (880), stat lines (snaps / lost / wall drops) and the five awards (885-889).
- `hud()` (855-865): title, timer, a centre countdown during the wall's last 5 s, and one chip row:
  `WALL UP 23 · RED 1/3 +BBQ · BLUE 0/3`. Sent every 0.2 s (`game.gd:397-422`, `HUD_INTERVAL` 48).

## Networking

**The mode declares no `@rpc` functions of its own.** All networking is the shared engine in
`game.gd` / `player.gd`; the mode feeds it through `game.spawn`, `game.tape`, `game.fx`,
`game.announce`, entity `net_flags`, and `mode.hud()`. What carries this mode's data:

| RPC | Direction | Reliability | What it carries (for this mode) |
|-----|-----------|-------------|--------------------------------|
| `_c_load_mode` (`game.gd:213-235`) | server → clients | reliable | Mode id; clients instantiate the mode and run `build_static()` (227) — the yard must be deterministic on every peer. |
| `_c_spawn` (`game.gd:250-253`) | server → clients | reliable | Entity id, kind (`prop`/`kinematic`/`player`), transform, and the whole `data` Dictionary (parts, `sock`, `span`, mass, colours…). Covers stakes, posts, junk, grill, cooler, water, wall. |
| `_c_despawn` (`game.gd:289-298`) | server → clients | reliable | Entity id (swept junk, shattered props). |
| `_s_input_ex` (`game.gd:697-705`) | clients → server | unreliable_ordered, 1 | `m` move stick, `r` raw stick, `a` aim point, `b` button bitmask, `o` camera origin, `pc`/`gd`/`td` press counters so a lost packet can't hide a tap (docs at 610-616). Legacy `_s_input` (690-694) without counters. |
| `_c_snap` (`game.gd:781-799`) | server → clients | unreliable_ordered, 1 | 30 Hz (`SNAP_INTERVAL`, 47) snapshots: per entity id, position, quaternion, `net_flags`. Puppets lerp toward it; jumps > 8 m snap (`SNAP_JUMP`, 778). |
| `_c_hand` (`player.gd:2084-2092`) | server → clients | unreliable_ordered, 2 | Per-tick hand state: grab mode, throw arc, place ghost — drives the client's held-object visuals/prompts (`_send_hand`, 2045-2081). |
| `_c_fx` (`game.gd:1080-1084`) | server → clients | unreliable | fx kind + position + size (`poof`, `splash`, `tape`) — visuals and sound together (`game.fx`, 1073-1077). |
| `_c_sfx` (`game.gd:1102-1107`) | server → clients | unreliable | Sound-only event (not used directly by this mode). |
| `_c_announce` (`game.gd:1126-1129`) | server → clients | reliable | Big callouts: "WALL CLOSES IN 5", "WALL DOWN", "WALL UP", "FLASH FLOOD", "RED/BLUE TEAM IS EATING!" (`tape_bridge.gd:144,164,219,664,718`). |
| `_c_hud` (`game.gd:1177-1179`) | server → clients | unreliable_ordered, 1 | The `hud()` dictionary at 5 Hz (`game.gd:397-422`). |
| `_c_results` / `_c_card` (`game.gd:1154-1174`) | server → clients | reliable | Results text / results card. |
| `_s_have_body` (`player.gd:284-288`) | clients → server | reliable | "my body exists" handshake before hand state is sent to a peer. |
| `_c_feedback` (`player.gd:799-800`) | server → clients | reliable | Short client feedback words ("Lost grip", `player.gd:1565`). |

### `net_flags` bitfields (the mode's custom state channel)

Snapshots carry a 32-bit `net_flags` per entity; the mode packs mode state into it:

- **Props** (junk, stakes, posts, grill, cooler): low byte = health, bits 8+ = `state`
  (`prop.gd:253`). State: 0 = loose, `1 + team` = taped down (`tape_bridge.gd:367-369` `_st`;
  set in `place()` at 527, cleared on rip/untape at 486, 680, 697). Clients read it via `_st`.
- **Players**: bit 0 = holding something, bits 8+ = held (or grab-candidate) entity id
  (`player.gd:311-317`). The mode's `held_of` reads it client-side (`tape_bridge.gd:464-469`).
- **The wall** (kinematic): bit 1 = "this is the wall", bit 2 = open, bits 8+ = whole seconds until
  the phase changes (`tape_bridge.gd:125-131` `_wall_flags`). Clients find the wall by scanning for
  an `AnimatableBody3D` with bit 1 set (550-557) and play sounds on transitions (559-568). Bit 0 is
  left alone (kinematic tint, `kinematic.gd:3`).

### Tape joints are server-only

`game.tape` creates a `Generic6DOFJoint3D` on the server with angular limits ±`tape_flex_deg`
(7°, `tape_bridge.gd:86`; `game.gd:924-946`). Joints are **never replicated** — clients only see
the resulting transforms through snapshots. The snap check (`_check_tape`, `game.gd:1025-1065`) is
server-only too: a piece taped at one point (a cantilever) accumulates strain while its moment
(own mass × lever arm + anything heavy standing on it, raycast down 1.3 m) exceeds
`tape_snap_load` (900 N·m, `tape_bridge.gd:87`), and snaps after `tape_snap_time` (0.5 s, 88).

## Physics and entities used

- **Players**: `RigidBody3D`, capsule radius 0.38 / height 1.7, mass 60 kg, friction 0.8,
  collision layer 1 (default), mask 3 (layers 1 + 2) so they hit both world geometry and the
  player-only barriers (`player.gd:250-263`). Movement constants: SPEED 5.5, SPRINT ×1.45,
  JUMP 5.2, plus the platformer feel constants (coyote 0.12 s, jump buffer, variable jump,
  2.4× fall gravity) (`player.gd:19-100`). Ground check: raycast down 1.1 m (`_ground`,
  `player.gd:819-825`).
- **Static yard**: `Build.box` → `StaticBody3D` + `BoxShape3D` on layer 1 (`build.gd:433-459`);
  `Build.fence_wall` → `suburban/fence` models over a collider (`build.gd:418-430`);
  `wall_in` → invisible `Build.barrier` boxes on **layer 2**, mask 0 — only players collide with
  them, thrown junk passes (`build.gd:704-716`; `mode.gd:227-244`; `tape_bridge.gd:231`).
- **Stakes / posts / anchors**: props with `frozen: true` → `freeze_mode = FREEZE_MODE_STATIC`
  (`prop.gd:130-132`), `nograb`, mass 500, `fragility` 0, and a `sock` array of local socket points
  (`tape_bridge.gd:330-336`). Sockets are what planks snap to (`sockets`, 372-386).
- **Junk** (planks, barn doors, ladders): dynamic `RigidBody3D` props, 9–18 kg, `fragility` 0, with
  `data.span` (the plank's bounding size) and `data.junk` name; the ladder is a multi-part body
  (`tape_bridge.gd:349-362`). Prop physics defaults: friction 0.7, bounce 0.05, linear damp 0.05,
  angular damp 0.4 (`prop.gd:116-124`).
- **Grill / cooler**: props, 30/55 kg and 20 kg, `value` 0 (no price tag), `fragility` 0 (never
  break) (`tape_bridge.gd:300-310`). Grill mass is retuned every second to the team's size
  (803-810).
- **Water**: `kinematic` kind = `AnimatableBody3D` (`kinematic.gd:1`), a 30×0.06×5.9 slab with a
  no-collider part; the server moves it by setting `global_position` (teleport-style) each tick
  (`tape_bridge.gd:311-313,660-661`). On clients it's a frozen, collision-less puppet that lerps
  toward snapshots (`kinematic.gd:31-42,52-57`). It has no buoyancy or drag — water is purely a
  height threshold checked in `server_tick` (681-708).
- **The wall**: `kinematic` `AnimatableBody3D`, friction 0.1, moved by `global_position` with
  `move_toward` (4 m/s down, 9 m/s up) (`tape_bridge.gd:151-156,326`). Translucent (alpha 0.5) so
  you can watch the other team. Client-side it has no collision (`kinematic.gd:33-34`).
- **Tape**: `Generic6DOFJoint3D` welded between two bodies, angular limits ±7° on all axes
  (`game.gd:932-937`), so taped chains sag and wobble. `place()` snaps the piece to the plan
  transform, zeroes its velocities, then shape-queries (box = span + margin, `intersect_shape`,
  32 hits) for every body it rests on and tapes each one (`tape_bridge.gd:498-530`).
- **Physics queries used by the mode**: `PhysicsShapeQueryParameters3D.intersect_shape` in `place`
  (507-519); `PhysicsRayQueryParameters3D.create` + `intersect_ray` with `collision_mask = 1` in
  `_mode_rules` (768-772, 782-785) and in the tape-snap load check (`game.gd:1052-1056`).
- **No vehicles** in this mode.

## Player input used

Input arrives as `{m, a, b, ...}` (`game.gd:610-616`). Button bits: 1 jump, 2 grab, 4 slap,
8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch (`game.gd:612-613`).

What this mode uses:

- **Grab (2)** — pick up junk / grill / cooler (`player.gd:543-548`). Carry is force-based:
  `STRENGTH` 420 N max grab force; heavier stuff needs two carriers (`player.gd:23`, `_carry`
  1550+). Bots/lab scripts (no `r` stick) use hold-to-carry and instant throws (`player.gd:156`,
  509, 549-550).
- **Use (8)** — while holding, `_use_held` calls the mode's `on_use_held` first
  (`player.gd:1971-1974`); the mode either rips the tape (if taped) or snaps+places the piece
  (`tape_bridge.gd:479-494`). The mode also returns `{}` from `place_plan` for span pieces so the
  generic place ghost is replaced by the mode's own snap ghost (`tape_bridge.gd:474-476`;
  `player.gd:1856-1862`).
- **Slap (4)** — while holding, slap is the throw: wind-up charge 0.6 s, 3.5–15 m/s
  (`player.gd:50-52,554-572`); the prompt says "{slap} chuck" for taped pieces
  (`tape_bridge.gd:641`). Free slap shoves/knocks (`player.gd:1996-2014`).
- **Jump (1)**, **Sprint (16)** — normal movement; sprint matters because the open-water speed cap
  (3.5 m/s) is tuned against the 8 m/s sprint jump (`tape_bridge.gd:26-27`).
- **Rotate (64)** — generic carry rotation (`player.gd:573-574`), available but not special-cased.

Default bindings (`scripts/controls.gd:14-19`): jump = Space / pad A; grab = left mouse / pad RT;
slap = right mouse / pad RB; use = E / pad X; sprint = Shift / pad LB.

Prompts (`prompt_for`, `tape_bridge.gd:622-646`, assembled into the HUD by `player.gd:2539-2545`
with `{use}`/`{slap}` replaced by key caps): "WRONG SIDE", "need GRILL + COOLER", "wait for team",
"carry to BBQ", "{use} rip tape (YOURS)" / "{use} rip tape", "{slap} chuck", "{use} tape (solid)",
"{use} tape (one end)".

## Visuals / audio built

- **Yard** (`build_static`, 230-265): grass banks, dirt drain, hazard-yellow wall slots,
  team-tinted halves, BBQ zone paint + boards ("RED BBQ" / "BLUE BBQ", `Build.board`), table +
  burger + hot-dog Kenney models (`Build.model`, 257-259), "RED SIDE"/"BLUE SIDE" ground paint
  (`Build.paint`, 260), fences (`Build.fence_wall`, 244-248), suburban surround (261-265).
- **Wall entity**: translucent orange slab (alpha 0.5), team-coloured face rails, hazard top rail,
  13 dark ribs (`tape_bridge.gd:316-326`).
- **Ghost preview** (client, own player only): an unshaded alpha `BoxMesh` sized to the piece —
  green (0.3, 1.0, 0.45, 0.42) when both ends are supported ("solid"), yellow (1.0, 0.8, 0.15,
  0.42) for one end — plus two small tape-mark boxes at the supported ends
  (`_show_ghost`, 587-619; driven from `_process`, 535-545, using `Interp.drawn_pos` so it sits on
  the drawn body, 543).
- **FX** (`game.fx` → `Fx.spawn` + `Audio.at`, `game.gd:1073-1077`): `poof` (wall open/close, sent
  home, untape), `splash` (falling in), `tape` (every tape joint, `game.gd:945`). Particle/sprite
  definitions: `fx.gd:134-205`.
- **Sounds** (client-side, from `net_flags` transitions — `_wall_sounds`, 548-568): a `click` tick
  each of the last 5 s before the wall moves, an `impact_heavy` thud plus `boom` (closing) or
  `jingle` (opening) on each phase change. All events exist as OGG banks under `audio/`
  (`audio.gd:3-5`; rate-limit gaps at `audio.gd:19`).
- **Announcements** (big HUD callouts): "WALL CLOSES IN 5", "WALL DOWN", "WALL UP", "FLASH FLOOD",
  "RED/BLUE TEAM IS EATING!" (144, 164, 219, 664, 718).
- **HUD**: one chip row + centre countdown (`hud()`, 855-865).
- **Music**: the `bridge` set — `The_Builder.ogg` by Kevin MacLeod (CC BY 4.0)
  (`audio/music.txt:16`; selection `scripts/music.gd:39-45`).

## Bots

- **Entry point**: `bot_input(pid, t)` (`tape_bridge.gd:1418-1446`). Used for networked bots
  (`--bot` clients, driven by `Spectator.drive_net_bots`, `game.gd:377`) and filler bots (the BOTS
  toggle, `Bots.drive`, `game.gd:378`; `scripts/bots.gd:128-141`). Bots write plain player inputs
  (`m`, `a`, `b`) into `game.inputs` — same format as a human.
- **The brain** is the lab brain `_bot_think` (1273-1406), reused for real matches
  (`tape_bridge.gd:1435`):
  1. Build phase: fill 2 slots (team of 1) or 4 slots (team of 2+) from `SLOTS` (1192) — fetch the
     nearest loose junk on your own side of the canal (1309-1335), carry it to the slot's standing
     spot, press Use (b = 2|8) to snap-tape it (1289-1308).
  2. Haul phase: carry the grill (two carriers when the team has 3+) and the cooler over the bridge
     to the BBQ zone, walking the deck line, hopping when stuck (1336-1406).
- **Skill**: `BotBrain.skill` 0.35–1.0 per bot (`bot_brain.gd:24-31`). Sloppy bots idle
  (0.4–1.5 s) now and then (1427-1431); all bots walk at 75–95% of the stick by skill (1436-1438);
  a stuck check sidesteps, hops, and eventually uses the mode's UNSTUCK (`BotBrain.steer`,
  1439-1445; `bot_brain.gd:68-110`).
- **Raider**: while the wall is down, one sharp bot of a crew of 2+ (`skill > 0.55`, last-driven)
  runs to the enemy bank, grabs their nearest taped piece, rips it (b = 2|8) and runs home before
  the wall closes (`_bot_raid`, 1449-1497; retreat trigger at `wall_left() < 5`, 1462).
- **UNSTUCK**: `unstuck_point` returns the far bank if already across, else own bank/spawn
  (1500-1506).
- Known gap (audit, `docs/designs/bots.md`): carrying the grill over a 0.5 m plank still drops it
  into the drain a lot.
- Pre-match setting: the mode's only setting row is BOTS (`settings()`, 222-225; shared row
  `scripts/prematch_settings.gd:42`).

## Labs

All lab code lives **inside** `tape_bridge.gd` (no separate `*_lab.gd`). `lab.sh:11` maps
`bridge|bridge_*` to the mode; `lab.sh:91-93` runs each scenario headless
(`godot --headless --fixed-fps 60 -- --host --port=$LAB_PORT --name=Lab --mode=bridge --lab=<s>`),
240 s timeout (420 s for `bridge_bots`, `lab.sh:92`), grepping `^LAB` lines. `lab_report` prints
`LAB <name> {json}` and quits (`mode.gd:721-729`). `Net.lab` comes from `--lab=` (`main.gd:60`).

Setup per scenario happens in `on_player_spawned` for the host player (peer 1) only
(`tape_bridge.gd:909-973`); dispatch in `_lab_tick` (983-997).

| Lab | What it tests | Code |
|-----|---------------|------|
| `bridge` | Pre-built 2-plank span (bank → post → bank); player walks on it. Measures tape snaps, plank max tilt / min y. | 916-941, `_lab_measure` 1047-1063 |
| `bridge_cantilever` | One plank taped only at the bank, sticking out — must snap under load. | 922-929 |
| `bridge_idle` | Stand on the span; it must hold. | 938-939 |
| `bridge_place` | Scripted grab + off-axis aim + Use: verifies the ghost snaps solid, tape counts, snapped position/yaw error, release, then walks both spans. | 942-943, `_lab_place` 1067-1122 |
| `bridge_1v1` / `bridge_3v3` | Dummy bots play a whole round (fetch, build, haul the BBQ). Reports winner, points, across, placed, snaps, lost, falls. | 961-973, `_lab_sim` 1204-1222, `_lab_sim_end` 1225-1253 |
| `bridge_bots` | Same but through the networked-bot brain `bot_input`; `ok` requires both teams built, ≥ 3 across, and a winner. | 961-973, 1217, 1249-1252 |
| `bridge_wall` | Wall up: run + jump at it for 5 s; `max_x` must stay negative. | 944-945, `_lab_wall` 1125-1140 |
| `bridge_wall_open` | 2 s before the drop: it drops on time, sinks fully, the player walks across. | 946-948, 1141-1151 |
| `bridge_wall_home` | 3 s before close: RED on BLUE's half holding a plank is sent home and lets go; a BLUE bot on the line is nudged off; the wall blocks again afterwards. | 949-960, 1152-1179 |
| `bridge_rules` | Review 3.4 checks: dropped on the post you slip into the drain; a sprint jump off the bank lands in the drain; a thrown cooler only drops; a team of 2 gets the 30 kg grill; the wall closing sends a stolen grill home; the timeout score is the share across. | 1000-1044 |

Labs that touch bridge from outside the file: `bridge_settings` (pre-match settings,
`scripts/mode_settings_lab.gd:102-103`; `lab.sh:87`), `team_id_bridge` (team identity,
`scripts/payout_lab.gd:38`; `lab.sh:91`), `bots_bridge` / `bots_off_bridge` (BOTS toggle,
`scripts/bots_lab.gd:1-9`; `lab.sh:9,91`), and the generic wall audit `walls_bridge`
(`lab.sh:74`). `tools/test_changed.sh:129` maps edits to `tape_bridge.gd` onto the bridge labs.
`BRIDGE_DEBUG=1` adds per-bot debug prints (`tape_bridge.gd:1218,1244-1248`).

## Port risks

1. **Jolt joint behaviour.** Tape is a `Generic6DOFJoint3D` with ±7° angular limits on all axes
   (`game.gd:932-937`); the sag/wobble of taped chains and the feel of a one-end cantilever depend
   on the Jolt solver. Unity's Configurable Joint (or a custom solver) will behave differently —
   the flex limits, damping and mass ratios all need re-tuning.
2. **The tape-snap model is custom but load-bearing.** Moment = body mass × 9.8 × horizontal lever
   arm, plus the mass of anything heavy (> 10 kg) standing on the piece (raycast down 1.3 m);
   strain accumulates above 900 N·m and snaps after 0.5 s (`game.gd:1025-1065`; constants
   `tape_bridge.gd:87-88`). Reproducible in any engine, but it assumes Godot's `mass` semantics and
   raycast behaviour.
3. **Force-based carry.** Planks/grills are held by a 420 N force toward a grip point
   (`player.gd:23,1550+`), with carry-speed classes by mass (`player.gd:61-65`). This is very
   solver-dependent; a Unity character controller carrying Rigidbody objects will feel different,
   and the two-carrier grill (55 kg) depends on it.
4. **The open-water rule interacts with the jump feel.** Speed cap 3.5 m/s + extra 9.8·m down-force
   (`tape_bridge.gd:774-779`) is tuned against the platformer jump arc (sprint jump ~8 m/s,
   2.4× fall gravity, `player.gd:87-100`). Any change to jump/gravity in Unity breaks the
   "nobody can jump the drain" guarantee — the `bridge_rules` lab checks exactly this.
5. **Collision layers.** Layer 1 = world + junk, layer 2 = player-only barriers (mask 0), players
   mask 3 (`player.gd:263`; `build.gd:704-716`). Thrown junk must pass through the hard walls but
   not through players; the wall entity itself is a real collider while up.
6. **Kinematic bodies moved by teleport.** Water and wall are `AnimatableBody3D`s whose
   `global_position` is set directly each tick (`tape_bridge.gd:151-156,660-661`), with
   `sync_to_physics` and interpolation handled engine-side; client puppets are frozen,
   collision-less and lerp toward snapshots (`kinematic.gd:31-57`). Unity's equivalent
   (Rigidbody.movePosition / kinematic + interpolation) needs the same care or the wall will jitter.
7. **Physics interpolation + teleport guards.** The whole draw pipeline interpolates between
   physics ticks (`interp.gd:1-28`), the ghost is placed at the *drawn* position
   (`tape_bridge.gd:543`), and an `InterpGuard` resets interpolation after any big teleport
   (`game.gd:854-887`). Respawns/sent-home teleports (`tape_bridge.gd:190,816`) rely on it.
8. **Custom netcode, not a middleware.** The mode depends on: entity spawn payloads as arbitrary
   Dictionaries (`game.gd:250-253`), 30 Hz transform+flags snapshots with delta suppression and
   full refreshes (`game.gd:708-756`), the `net_flags` bitfield channel (props' state, players'
   held-eid, the wall's countdown — see Networking), unreliable_ordered input with press counters
   (`game.gd:610-616,697-705`), and server-authoritative tape joints that are never replicated.
   NGO/FishNet/Mirror would each need this re-expressed; the "state rides in net_flags" trick has
   no direct equivalent.
9. **Godot-only APIs in the mode**: direct space-state queries (`PhysicsShapeQueryParameters3D`,
   `PhysicsRayQueryParameters3D` with `collision_mask`/RID excludes — `tape_bridge.gd:507-519,
   768-789`), `Generic6DOFJoint3D` param calls by string (`game.gd:936-937`), `Label3D`-based
   3D text (`Build.board`/`Build.paint`), Kenney `.glb` models stretched to bounding boxes
   (`build.gd:284-287`; `prop.gd:51-83`), Tween-based FX (`fx.gd:179-183`),
   `OS.has_environment("BRIDGE_DEBUG")` debug output (`tape_bridge.gd:1218`), and
   `Engine.physics_ticks_per_second` / `get_physics_frames` as the bot clock (`tape_bridge.gd:1425`;
   `bot_brain.gd:113-115`) — labs run at `--fixed-fps 60`, faster than wall clock.
10. **Deterministic `build_static` on every peer** (`mode.gd:2-3`): the yard is built from code on
    clients too (seeded RNG for the surround, `build.gd:329-330`). In Unity the level would likely
    be a scene/prefab instead — fine, but note the wall slot stripes, zone paint and boards are all
    code-built today.
11. **Lab harness.** The labs script the host player through `game.inputs[1]`
    (`tape_bridge.gd:1018,1122,1180`) and assert on `lab_m` dictionaries printed as JSON
    (`mode.gd:721-729`). A Unity port needs an equivalent headless harness or these regression
    tests (especially `bridge_rules`, `bridge_wall_home`, `bridge_bots`) are lost.
12. **Wall "sent home" semantics.** `_close_wall` teleports trespassers, releases grabs (both
    directions), pushes junk off the line with an AABB-reach estimate from the piece's basis
    (`tape_bridge.gd:194-204`), and resets stolen BBQ items — all position/velocity surgery that
    must survive Unity's physics stepping (and its interpolation).