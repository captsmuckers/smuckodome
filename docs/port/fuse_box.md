> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Fuse Box — Unity Port Notes

## Summary

**FUSE BOX** is a Free-for-all nerve-checker mini-game: best-of-3 rounds, 3–16 players.
Each round, players wait behind a glass wall in the bleachers. On their turn they are
teleported to a breaker-panel station (up to 3 panels run in parallel). One switch per
panel is wired wrong; the active player aims at a switch and presses `{grab}` (or `{use}`).
A safe switch stays flipped down and the turn passes; the bad switch zaps the player out
with a comic blackout, then the panel resets with one fewer switch. Last one un-zapped
wins the round. The match is best of 3. Overtime triggers when the clock runs out with
2+ players: every panel resets to 2 switches (a coin flip) and turns shorten to 3 s.

Inspired by Bowser's Big Blast (MP2). Design doc: `jobs/fuse_box.md`.

## Files

| File | Role |
|------|------|
| `games/fuse_box/game.gd` | Full mode implementation (1629 lines). Extends `scripts/modes/round_mode.gd` (line 1). |
| `games/fuse_box/zap.ogg` | Zap sound, loaded raw from bytes at `games/fuse_box/zap.ogg` (line 1251). |
| `games/fuse_box/clunk.ogg` | Lever clunk sound, loaded raw from bytes at `games/fuse_box/clunk.ogg` (line 1251). |
| `games/fuse_box/level.png` | Thumbnail / vote-menu image (also `registry.gd:108` picture_path). |
| `jobs/fuse_box.md` | Design doc: idea, inspiration, notes. |

**Dependencies (preloaded at `game.gd` lines 65–66):**
- `scripts/audio.gd` — 3D sound playback (`_sound()` at line 1247).
- `scripts/interp.gd` — physics-interpolated draw positions (`Interp.drawn_pos()` at line 1108).
- `scripts/build.gd` — geometry helpers used in `build_static()` (line 197).
- `scripts/world_buttons.gd` — world-button system for switch interaction (line 284, 779).
- `scripts/modes/round_mode.gd` — best-of-3 round machine base class.

## State (server-side variables that matter)

All at `games/fuse_box/game.gd` lines 101–138:

| Variable | Type | Purpose |
|----------|------|---------|
| `panels` | Array | Per-panel state: `{on, n, bad, flipped[], pid, t, stage, st, lever, by}` (line 102). |
| `queue` | Array | Turn rotation (peer ids), shuffled each round (line 103). |
| `out` | Dictionary | `pid -> true` — players zapped this round (line 104). |
| `hold` | Dictionary | `pid -> seconds` — zap-flight countdown before walking out (line 107). |
| `bot_target` | Dictionary | `pid -> switch index` — bot's chosen switch (line 108). |
| `bot_think` | Dictionary | `pid -> seconds` — bot's decision timer (line 109). |
| `_clock` | float | Round clock seconds (line 110). |
| `_send_t` | float | State-send timer (line 111). |
| `_zaps` | int | Total zaps this match (line 123). |
| `safe_flips` | Dictionary | `pid -> count` — safe flips per player (line 115). |
| `fried` | Dictionary | `pid -> count` — zaps per player (line 116). |
| `too_slow` | Dictionary | `pid -> count` — timed-out turns (line 118). |
| `round_safe` | Dictionary | `pid -> count` — safe flips this round (overtime tie-break, line 124). |
| `_zapped_tick` | Array | Pids zapped in the current tick (double-zap detection, line 125). |
| `_ot_rounds` | int | Overtime rounds played (line 127). |
| `_presses` | int | Switch button presses (line 128). |
| `_refused` | Dictionary | Lab measurement: press refusals by reason (line 129). |

**Client state (line 141):** `_cs` — a compact dictionary sent from server to clients via RPC.

## Flow

### Setup (`setup_round`, line 429)

1. Spawn lab bots if needed (lines 430–443).
2. Clear round state: `out`, `prev_b`, `hold`, `bot_target`, `round_safe` (lines 444–450).
3. Reset player `eliminated` flags (lines 451–454).
4. Build turn queue from `everyone()`, shuffled (line 455–456).
5. Optionally put host first (`--fb-me-first`, line 457–459).
6. Set `round_time` for endless / overtime labs (lines 460–463).
7. Determine panels needed via `panels_needed(alive)` (line 465): 1 panel for 2–4 players, 2 for 5–6, 3 for 7+ (line 404–411).
8. Create panel entries for each of the 3 possible panel positions (lines 466–468).
9. Reset each active panel via `_reset_panel(k)` (lines 469–472).
10. Send initial state (line 473).

### `server_start` (line 298 of `round_mode.gd`)

Called by the round machine. If `Net.short_rounds`, truncates `round_time` to 12 s (line 300).
Then calls `_next_round()` which calls `setup_round(round_n)` (line 348).

### `server_tick` (line 545)

1. Update bot inputs (lines 547–553).
2. Call `_filter_inputs()` to strip `{grab}` and `{slap}` bits from all inputs (line 554).
3. Call `_fence_tick(dt)` to enforce player positioning (line 555).
4. Decrement `_send_t`; if <= 0, call `_send_state()` (lines 556–558).

### `round_tick` (line 605)

1. Advance `_clock`, clear `_zapped_tick` (lines 606–607).
2. Call `_wake_panels()` — activate new panels if player count increased (line 608).
3. Tick each panel via `_panel_tick(k, dt)` (lines 609–610).
4. Check round end: if 1 player left (or all eliminated), call `end_round()` (lines 616–624).

### Panel state machine (`_panel_tick`, line 628)

Four states (enum `St` at line 97):

| State | Meaning | Transition |
|-------|---------|------------|
| `St.WAIT` | Panel idle, waiting for next player | Picks next via `_next_player()` (line 644), moves to `St.TURN`. |
| `St.TURN` | Active player has `TURN_T` seconds to choose | Timer counts down; if it hits 0, panel auto-picks (line 666–671), moves to `St.RESOLVE`. |
| `St.RESOLVE` | Lever clunking down, suspense | After `RESOLVE_T` (0.45 s), check if lever == bad switch. If bad: `_zap()` → `St.ZAP`. If safe: pass turn → `St.WAIT` (lines 676–685). |
| `St.ZAP` | Post-zap blackout + reset | After `ZAP_T` (1.5 s), `_reset_panel()` → `St.WAIT` (lines 686–690). |

### Round / match end

- Round ends via `end_round()` from `round_mode.gd:193` (line 568–572).
- Match ends when a player wins 2 of 3 rounds (`_match_decided` at `round_mode.gd:499`).
- If tied after 3 rounds: sudden-death round (1 round, `SUDDETIME = 0.6 * round_time`).
- Overtime: when clock runs out with 2+ alive, `overtime_begin()` (line 522) resets panels
  to `OT_SW` (2) switches and sets `overtime = true`. `overtime_pick()` (line 532) breaks
  ties by most safe flips this round, with a 20 s cap (`OVERTIME_MAX`).

## Networking

### RPCs

| RPC | Direction | Reliability | Parameters | Purpose |
|-----|-----------|-------------|------------|---------|
| `_c_state(Dictionary)` | Server → all clients | Reliable | State dict `d` | Broadcast panel state, queue, eliminated list, surge flag. Sent every 0.5 s (line 964–987). |
| `_c_zap(int, int, int)` | Server → all clients | Reliable | panel index, switch index, entity id | Trigger client-side zap effects: play zap.ogg, create lightning bolt, trigger blackout. Sent via `_broadcast_zap()` (line 1025–1031). |

**World Buttons RPCs** (from `scripts/world_buttons.gd`):

| RPC | Direction | Reliability | Parameters | Purpose |
|-----|-----------|-------------|------------|---------|
| `s_press(String, String)` | Client → server | Reliable | tid, bid | Client announces a switch press. Server calls `buttons.press()` (line 540–544). |
| `s_hover(String)` | Client → server | Reliable | key | Client announces what button they aim at (line 547–550). |
| `s_hello()` | Client → server | Reliable | — | Late joiner requests all LED states (line 553–556). |
| `_c_press(String, int)` | Server → client | Reliable | key, pid | Client-side press animation (line 589–594). |
| `_c_nope(String, String)` | Server → client | Reliable | key, reason | Client-side refusal clunk sound (line 597–601). |
| `_c_led(String, String, Color)` | Server → client | Reliable | key, text, color | Sync LED text (line 604–606). |
| `_c_leds(Dictionary)` | Server → client | Reliable | all LEDs | Bulk LED sync for late joiners (line 609–612). |
| `_c_flash(String, String, float, Color)` | Server → client | Reliable | key, text, secs, color | Flash text on one LED for one player (line 615–623). |

### State dict structure (`_send_state`, line 964–987)

```
{
  "p": [  // per panel (always 3 entries)
    [on: int, n: int, mask: int, pid: int, t: float, stage: int, bad: int, name: String, tt: float, msg: String]
  ],
  "play": bool,       // phase == "play"
  "q": [[pid, name], ...],  // upcoming turn order
  "x": [[pid, name], ...],  // eliminated (zapped) players
  "surge": bool       // round_left < SURGE_AT (30 s)
}
```

- `mask`: bitmask of flipped switches (bit i set = switch i is down).
- `stage`: 0=OFF, 1=WAIT, 2=TURN, 3=RESOLVE, 4=ZAP (enum `St`, line 97).

## Physics and Entities

### Level geometry (line 197–258)

- **Garage floor**: 16 × 14 m concrete slab at `y = -0.5` (line 201).
- **Walls**: 3 solid walls (back at `z = -7`, left at `x = -8`, right at `x = 8`), front is open (line 204–206).
- **Glass wall**: at `z = WALL_Z (2.4)`, separates pit (panels) from bleachers. Composed of:
  - Low concrete wall (height 0.9 m) (line 247).
  - See-through pane (transparency 0.22) (line 249).
  - Metal rail (line 250).
  - 9 metal posts (line 252).
  - **Player-only barrier** (layer 2, height 8 m) — the actual stop (line 253).
- **Panels**: 3 positions (line 92–96):
  - BACK: `o = (0, 0, -7)`, facing +Z.
  - LEFT: `o = (-8, 0, -0.8)`, facing +X.
  - RIGHT: `o = (8, 0, -0.8)`, facing -X.
- Each panel box: 4.8 m wide × 1.7 m tall × 0.22 m deep, mounted on the wall (line 265).
- Switch lever positions computed by `lever_pos(k, i, n)` (line 186–188).

### Switch levers (line 278–324)

Each panel has 7 pivot slots (`MAX_SW = 7`). Each slot contains:
- A `Node3D` pivot (always exists, even on dedicated servers).
- A `StaticBody3D` with a sphere collision on physics layer 22 (world_buttons `LAYER`).
- Visuals (client only): plate, arm, rod, capsule-knob with red material.
- The pivot carries a world button (line 284–285).

### Player positioning

- **Bleacher spots**: `bleacher_spot(i)` (line 390–392) — two rows of 8 behind the glass.
- **Stand spots**: `stand_spot(k)` (line 396–397) — middle of each panel's hazard stripe.
- **Fence system** (`_fence_tick`, line 859): continuously checks player positions. Any player
  not mid-turn who is behind the glass is sent back to the bleachers. Any mid-turn player
  outside the pit is sent back to their panel.

### Barrier layer

- The player-only barrier uses collision layer 2 (`Build.barrier` at line 208, `build.gd:705`).
- Physics layer 22 for world-button pickers (`world_buttons.gd:52`).

### Knock / zap physics

When zapped (line 898–933):
1. `p.knock(2.2)` — sets knock state on player.
2. `p.apply_central_impulse(away * 6.5 + Vector3.UP * 5.0) * p.mass` — launches player away from the switch.
3. `hold[victim] = ZAP_HOLD (1.2)` — after 1.2 s, `_fence_tick` walks them back to bleachers.
4. `game.fx("boom", ...)` — particle effect at the switch (line 905).
5. `game.fx("steam", ...)` — steam effect above victim (line 923).

### Visual effects

- **Lightning bolts** (`_bolts_tick`, line 1176): 7-segment zigzag lines from switch to target entity.
- **Blackout** (`_blackout_tick`, line 1216): full-screen `ColorRect` fade + ceiling bulb dimming.
- **Ceiling bulb**: `OmniLight3D` at `(0, WALL_H - 0.4, -0.5)` (line 234–239), toggled off during zap.

## Player Input

### Buttons used

| Input | Action |
|-------|--------|
| `{grab}` (LMB) | Aim at a switch and press to flip it (world button). Also strips during gameplay (line 839). |
| `{use}` (RMB) | Alternative to grab for pressing switches. |
| Movement | Mouse aim (default). |

### Input filtering (`_filter_inputs`, line 839)

Strips bits 2 (`{grab}`) and 4 (`{slap}`) from every player's input each tick, so nobody
can slap, shove, grab, or carry anyone during the game. This is a pure nerve game — no
physical interference (line 20, 837–844).

### Prompt

`prompt_for()` returns `"="` (line 1271) — no action text, just a clear-line prompt.
The switch hover chips (`"[LMB] press"`) are the only instructions, via the WorldButtons system.

## Visuals / Audio

### 3D models / geometry

- **Panels**: Built from `Build.box()` calls (lines 265–267) with colored accent strips.
- **Conduit**: Cylinder behind each panel (line 268).
- **LED display**: `buttons.led()` at `game.gd:272` — shows countdown timer, "..." during resolve, "ZAP" during zap.
- **Status lamp**: Sphere above each panel, color-coded by state (line 326–337).
- **Turn marker**: 3-segment bolt shape floating above active player (line 338–354).
- **Glowing ring**: Torus at player's feet (line 356–367).
- **Spotlight**: `SpotLight3D` following active player (line 368–376).
- **Garage clutter**: workbench, pegboard, bucket, bookcase, washer, dryer, barrel, cardboard boxes, sedan car (lines 215–228).
- **Sign**: `Build.board("FUSE BOX", ...)` at line 229.

### Materials

- All materials created via `Build.mat()` (line 108 of `build.gd`) — warm palette grading, triplanar texturing, soft toon lighting (line 142–158).
- Switch knob: red `CapsuleMesh` (line 309–317).
- Switch arm: `CylinderMesh` rod (line 298–307).
- Panel accent strips: colored `BoxMesh` (lines 266–267).
- Glass pane: `Color(0.7, 0.9, 1.0, 0.22)` with transparency (line 249).

### Audio

| Sound | File | When |
|-------|------|------|
| `zap` | `games/fuse_box/zap.ogg` | On zap, at switch position, 4.0 m unit size (line 1043, 1247–1264). |
| `clunk` | `games/fuse_box/clunk.ogg` | When a new switch row appears (line 1075). |
| `announce_big` | From `Audio.ui()` | When your turn starts (line 1007). |

- Sounds loaded from raw bytes at `games/fuse_box/<name>.ogg` (line 1251).
- `AudioStreamPlayer3D` with random pitch 0.92–1.08 (line 1260).
- Voices echo in the garage via `echo_zone()` (line 209).

### HUD

- Minimal: only round timer and "ROUND n of 3" (line 588–607 of `round_mode.gd`).
- `hud()` overrides `lines = []` (line 1170–1173) — no bottom-line prompts.
- "YOUR TURN" banner: yellow text at top of screen, 46–64 px font, pops in with size animation (line 1164–1166).
- Panel LED: countdown timer (green > 2 s, red < 2 s), "..." during resolve, "ZAP" flashing (line 816–834).

## Bots

### Bot names (line 98–99)

Sparky, Volt, Fuse, Amp, Ohm, Watt, Breaker, Socket, Dimmer, Relay, Coil, Diode, Joule, Spark, Tesla.

### Bot behavior (`bot_input`, line 1293–1322)

When it's not their turn: mill about the bleachers (line 1318–1322).

When it's their turn (at a panel):
1. Pick a random unflipped switch as target (line 1305–1310).
2. Aim at the switch (line 1312).
3. After a random think time (`bot_think`, 0.5–2.3 s, 8% chance of 9 s hesitation) (line 653), press the switch via `_press_switch()` (line 1315).

### Lab bots (`_spawn_my_bots`, line 1334)

Lab scenarios spawn bots with peer IDs starting at 940. Bots are placed at bleacher spots
(line 1339). They use the same `bot_input()` logic but can be overridden by lab scenarios.

### Special lab bot behavior

- **fb_turns**: bots avoid the bad switch to keep the round going (line 1508).
- **fb_noslap**: bot 940 stands behind the host and spams slap/grab/use (line 1368–1375).
- **fb_wall**: two bots charge the glass wall (line 1376–1389).

## Lab Scenarios

All defined in `META.labs` (line 62) and run via `./lab.sh`:

| Lab | Description |
|-----|-------------|
| `fb_zap` | Bad switch zaps, panel resets, victim sent behind glass. |
| `fb_safe` | Safe switch passes the turn, swaps who's at the panel. |
| `fb_noslap` | Slapping/grabbing the active player does nothing. |
| `fb_wall` | Waiting players can't get through the glass. |
| `fb_turns` | Active players reach panel and return; two panels at once. |
| `fb_match` | 8 bots, full match ends with one winner. |
| `fb_big` | 16 players, three panels. |
| `fb_buttons` | Switch button mechanics: only your turn, only unflipped, only at your panel, from orbit camera. |
| `fb_overtime` | Timeout with 3 left ends in overtime with one winner. |
| `fb_double` | Two last players zapped in one tick share the round. |

**Endless labs** (`LAB_ENDLESS`, line 91): `fb_zap`, `fb_safe`, `fb_noslap`, `fb_wall`, `fb_turns`, `fb_buttons` — rounds never end.

**Solo labs** (`LAB_SOLO`, line 90): `fb_zap`, `fb_safe`, `fb_noslap`, `fb_wall`, `fb_buttons` — one panel, host goes first.

## Port Risks

### 1. World Buttons system (`scripts/world_buttons.gd`)

The switch interaction relies on a custom world-button system not present in Unity. Key aspects:
- **Raycast-based picking**: Camera raycast against physics layer 22 (line 336–355 of `world_buttons.gd`).
- **Reach check**: 3 m from player body (line 53).
- **Line of sight**: Ray from player head (0.65 m above center) to button, excluding other players (line 490–503).
- **One-sided buttons**: Can only press from the front of the face (line 347).
- **Input masking**: `{grab}` and `{use}` are stripped from inputs during gameplay (line 839–844 of `game.gd`).
- **Rate limiting**: 8 presses per second per player (line 54).
- **Hover state**: Client sends hover target to server via reliable RPC (line 547–550).

**Port note**: This entire system needs to be rewritten in C# for Unity. The raycast picking,
reach check, line-of-sight, and input masking are the core mechanics.

### 2. Jolt physics behavior

- **Zap launch**: `apply_central_impulse(away * 6.5 + Vector3.UP * 5.0) * p.mass` (line 921).
  The exact impulse vector and mass scaling may behave differently in Unity's physics.
- **Fence system**: `_fence_tick` continuously checks and repositions players (line 859–882).
  This is a kinematic teleport that may need tuning for Unity's tick rate.
- **Knock state**: `p.knock(2.2)` (line 920) — player's knock timer affects physics.

### 3. Godot-specific APIs used

- **`BaseMaterial3D.SHADING_MODE_UNSHADED`** (lines 332, 341, 362): Status lamp, marker, ring materials.
  In Unity: use unlit/transparent shader.
- **`OmniLight3D`** (line 234): Ceiling bulb. In Unity: point light.
- **`SpotLight3D`** (line 368): Spotlight following active player. In Unity: spotlight.
- **`Label3D`** (lines 197–206, 244–258, etc.): 3D text for LED displays. In Unity: canvas text or world-space text.
- **`MeshInstance3D`** with `BoxMesh`, `CylinderMesh`, `CapsuleMesh`, `SphereMesh`, `TorusMesh`, `MeshInstance3D`: All geometry is code-built (lines 278–324). In Unity: create corresponding meshes programmatically.
- **`StandardMaterial3D`** with `emission_enabled` (line 184): World button materials. In Unity: HDRP/URP with emission.
- **`CanvasLayer`** (lines 1137, 1220): UI overlay for "YOUR TURN" banner and blackout. In Unity: UI canvas.
- **`PhysicsDirectSpaceState3D`** (line 1514): World button raycast pick. In Unity: `Physics.Raycast`.
- **`echo_zone`** (line 209): Voice reverb area. In Unity: audio reverb zones.
- **`Interp.drawn_pos()`** (line 1108): Physics-interpolated positions. In Unity: use Unity's built-in interpolation or sync position deltas.

### 4. State synchronization

- **Compact state dict** sent every 0.5 s (line 964–987): panel on/off, switch count, flipped mask, current player, timer, stage, bad switch index, player name, turn timer, message.
- **Bitmask** for flipped switches (line 971–974): each bit represents a switch state.
- **Zap event** with entity ID for lightning bolt targeting (line 1025–1031).
- **Client-side interpolation** of lever animations (line 1078): `lerp` with exponential decay.

### 5. Procedural geometry

All level geometry is built from code in `build_static()` / `_build_panel()` / `_build_glass()`.
No `.tscn` scene files. Every box, cylinder, mesh, and material is created programmatically.
Porting requires recreating all `Build.box()`, `Build.cyl()`, `Build.collider()`, etc. calls
as Unity equivalents.

### 6. Turn panel selection

`panels_needed()` (line 404–411) and `_wake_panels()` (line 695–709) dynamically activate panels
based on player count. Panels shut off between turns (line 639–642). This dynamic panel lifecycle
needs to be tracked in Unity.

### 7. Overtime system

Overtime is triggered when the round clock expires with 2+ players alive (line 522–528).
Panels reset to 2 switches, turns shorten to 3 s. A 20 s cap (`OVERTIME_MAX`) forces a winner
via `overtime_pick()` (line 532–542), which prefers the player with the most safe flips.
