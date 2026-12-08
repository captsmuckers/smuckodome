> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08, against commit e8aa66a.
> Every file:line citation below was read directly from the code at that commit.

# Fire Wars — Unity Port Notes

Mode id `fire`, file `scripts/modes/firefighters.gd` (1695 lines). Registered in the built-in
mode table at `scripts/game.gd:37`. Design summary: `DESIGN.md:146-156`.

## Summary

Two teams (RED and BLUE) face each other across a street with a chain-link fence down the
middle (`scripts/modes/firefighters.gd:2-10`). Nobody crosses the fence: molotovs fly over it,
water goes through it, cats squeeze through (`firefighters.gd:209-210`).

What players do:

- **Attack**: restock molotovs at your team's crate (a world button: aim + click, hold to fill
  up to 3; `firefighters.gd:4-5`, `277-282`), then tap throw (RMB/RB) to lob one where the
  camera looks — look up = higher = further (`firefighters.gd:5`, `354-357`). A bottle that
  hits a window lights that room; a wall hit lights the nearest room; a miss leaves a burning
  ground puddle (`firefighters.gd:433-479`).
- **Defend**: take one of your team's tethered hoses with Use (E/X), hold throw to spray
  (`firefighters.gd:5-6`, `551`). Water takes fire intensity off rooms (`SPRAY_RATE` 0.4/s,
  `firefighters.gd:37`, `740-750`), knocks enemies flat after 0.8 s of soaking and smashes the
  bottles they carry (`firefighters.gd:38`, `759-787`, `791-797`).
- **Cats**: cats jump out of burning windows (`firefighters.gd:8`, `802-820`). Carry or throw
  one into the cat lady's basket on the fence for +3% house repair (`CAT_REPAIR`,
  `firefighters.gd:36`, `841-852`).

Win condition (`firefighters.gd:9-10`, `1055-1067`): each house has 100% health
(`HP_MAX`, `firefighters.gd:16`). Every burning room drains it (0.25%/s just-lit up to
0.6%/s fully ablaze, `firefighters.gd:17-18`, `393-394`). Most house left after the round
clock (default 90 s, `ROUND_TIME` `firefighters.gd:15`) wins; a house at 0% burns down and
loses on the spot; both in the same tick is a draw (`firefighters.gd:419-422`, `1059-1067`).
Exactly equal health (within 0.001) is a draw (`firefighters.gd:1064-1066`).

Solo/empty team: with nobody on a team, a "neighbour" lobs molotovs for them every 7-10 s
(`firefighters.gd:869-892`).

Pre-match settings (`firefighters.gd:152-158`): `round_time` (60/90/120, default 90, read on
the server in `build_static` at `firefighters.gd:165`) and the shared BOTS row
(`{"use": "bots"}`, `firefighters.gd:157`; shared row at `scripts/prematch_settings.gd:42`).

## Files

| File | Role |
|------|------|
| `scripts/modes/firefighters.gd` | The whole mode: level build, fire sim, tools, cats, HUD, results, labs, bots. Extends `scripts/modes/mode.gd` (line 1). |
| `scripts/modes/mode.gd` | Base class: `build_static`/`server_start`/`server_tick` contract (lines 2-3, 75-85), teams (615-657), respawn (207-215), awards (352-390), lab helpers (690-729), world-button plumbing (801-844). |
| `scripts/game.gd` | Mode host: registers `"fire"` (line 37), entity spawn/despawn sync (240-298), 30 Hz snapshots (718-792), input RPCs (690-705), fx/sfx/announce broadcast (1073-1129), pre-mode tick wiring `wb_pre`/`wb_post` (368-380). |
| `scripts/world_buttons.gd` | The MOLOTOVS crate button: aim-and-click world buttons (add at 115, LEDs at 216, press at 426, hold-to-use tick at 361, input masking at 382). |
| `scripts/entities/prop.gd` | `RigidBody3D` prop entity: rooms, hoses, molotovs, cats, ground fires. Splat-on-contact (257-273), `net_flags` packing (253), hose stream visual (412-455), `hop` AI for landed cats (319-323). |
| `scripts/entities/player.gd` | Player body: input bits consumed in `_server_step` (321-332), `knock()` (296-298), `aim`/`aim_flat` (132-133), `throw_at()` used by the cat bot (1780-1802). |
| `scripts/build.gd` | Level geometry helpers: `box` (433), `cyl` (462), `paint` (605), `model` (284), `collider` (291), `barrier` player-only layer 2 (705), `fence_line` (305), `surround` (326). |
| `scripts/fx.gd` | One-shot bursts `fire`/`steam`/`molotov`/`splash`/`poof` (134-205), carried `Fire` effect for rooms/ground/wick (208-313, `drive` at 290), `Water` hose-stream visual (316+). |
| `scripts/audio.gd` | `Audio.at()` positional one-shots (132-136), `Audio.loop_player()` for the hose_spray loop (157-174), `tally` for lab sound checks (44). |
| `scripts/bot_brain.gd` | Shared bot helpers: `skill()` (24-31), `mem()` (46-53), `steer()` with stuck handling (68-110), `driven()` (59-62), `unstuck()` (119-126). |
| `scripts/model_hull.gd` | `ModelHull.solid()` (148) — convex-hull collider fitted to the firetruck model (`firefighters.gd:199`). |
| `scripts/interp.gd` | `Interp.drawn_pos()` (17-18) — physics-interpolated position for the landing reticle (`firefighters.gd:1032`). |
| `scripts/intros.gd` | The "fire" how-to-play card (102-115). |
| `scripts/clips.gd` | Pre-match gameplay clip settings: `"fire": {"rev": 1}` (line 32). |
| `scripts/ui/credits.gd` | `"fire": "Fire Wars"` display name (line 14). |
| `scripts/hitbox_audit.gd` | Collider-vs-mesh audit budget for fire: `[15.0, 5.0, 0.0]` m² (line 42). |
| `scripts/mode_settings_lab.gd` | `fire_settings` lab probe: checks the round clock changed (100-101). |
| `scripts/bots_lab.gd` | `bots_fire` / `bots_off_fire` labs (header 1-15). |
| `lab.sh` | Maps `hose|hose_up|molotov|fire_*` to the fire mode (line 10); lab list includes `fire_1v1 fire_3v3 fire_8v8 fire_cat fire_wall fire_bots` and `bots_fire` (line 91); `fire_bots` gets a 420 s budget (line 92); `fire_settings` (line 87). |
| `tools/test_changed.sh` | Editing `firefighters.gd` runs the `fire` mode's labs (line 130). |
| `DESIGN.md` | Fire Wars design section (146-156). |
| `docs/briefs/PADS_AUDIT.md` | History: the crate ring and cat pad became world buttons / a basket (226-251). |
| `docs/designs/bots.md` | Bot status table row for Fire Wars (line 37), `fire_bots` lab (71), bot-round timings (75-77). |
| `docs/designs/sound_audit.md` | `molotov` splat sound fix (line 117). |
| `audio/molotov/molotov_0..3.ogg` | Bottle break: glass + fire whoomph, 4 variants (played via `splat_fx`, `firefighters.gd:344`). |
| `audio/whoosh/whoosh_0..7.ogg` | Throw whoosh, 8 variants (`firefighters.gd:642`). |
| `audio/hose_spray/hose_spray_0.ogg` | Hose spray loop (`firefighters.gd:974`). |
| `audio/fire/`, `audio/steam/`, `audio/poof/`, `audio/clunk/`, `audio/announce/`, `audio/announce_big/` | Fire crackle, extinguish steam, cat-rescue poof, button-refusal clunk, callout sounds. |

There is no `scripts/modes/firefighters/` helper directory — the mode is one file. Models used
are shared Kenney assets: `characters/character-female-b` (cat lady, `firefighters.gd:191`),
`car/firetruck` (`firefighters.gd:198-199`), `survival/box-large` (crate, `:272`),
`nature/plant_bushLarge` (`:286`), `suburban/fence` (`:284`).

## State (server-side variables that matter)

All in `scripts/modes/firefighters.gd`:

| Variable | Line | Purpose |
|----------|------|---------|
| `fire[team][room]` | 51 | Fire intensity 0..1 per room (6 rooms per house: 3 ground `ROOM_Y[0]`, 3 upstairs `ROOM_Y[1]`, `firefighters.gd:24-25`). |
| `soot[team][room]` | 52 | 0..1 scorch left on the wall (visual only). |
| `igniter[team][room]` | 53 | Peer id who lit the room (0 = none). |
| `rooms[team][room]` | 54 | The frozen window prop entity per room (visual carrier). |
| `_spread_t[team][room]` | 55 | Countdown to the next spread attempt. |
| `hp[2]` | 56 | House health per team (100.0 start). |
| `hoses` | 57 | All hose prop entities (both teams). |
| `ground_fires` | 58 | `eid -> {"t": life left, "by": peer}` burning puddles. |
| `cats` | 59 | `eid -> {"t", "team", "jumped", "landed"}` live cats. |
| `_burned` | 60 | -1 none; 0/1 team whose house burned down; 2 = both (draw). |
| `_t` | 61 | Mode clock (seconds since start). |
| `_soak` | 62 | `peer -> seconds of water on them` (knock threshold). |
| `_burn_cd` | 63 | `peer -> time` torch-immune cooldown (1.2 s, `firefighters.gd:485`). |
| `_neighbor_t` / `_neighbor_told` | 64-65 | Solo-neighbour throw timer / one-shot. |
| `_cat_t` | 66 | Countdown to the next cat spawn (14-20 s, `firefighters.gd:805`). |
| `_told` | 67 | One-shot callout flags ("start", "60", "15", "half0/1"). |
| `ammo` | 69 | `peer -> molotov bottles` (start full: `AMMO_MAX` 3, `firefighters.gd:40`, `559-560`). |
| `_refill` | 70 | `peer -> seconds` toward the next crate bottle (`REFILL_T` 0.45, `firefighters.gd:41`). |
| `_throw_cd` | 71 | `peer -> seconds` throw cooldown (`THROW_CD` 0.5, `firefighters.gd:42`). |
| `_prev_b` | 72 | `peer -> last input bits` (for press edges). |
| `held_hose` | 73 | `peer -> hose prop` currently held. |
| `_st_t` | 74 | Timer for the 0.1 s client state sync. |
| `arson` | 76 | `peer -> % of the enemy house burned` (award). |
| `put_out` | 77 | `peer -> fires extinguished` (award). |
| `hosed` / `hosed_mates` | 78-79 | Enemies / teammates knocked flat with water (award / shame). |
| `torched` | 80 | People set on fire (award). |
| `own_goals` | 81 | Own-house ignitions (shame). |
| `caught` | 82 | Cats grabbed (not in results, tracked). |
| `rescued_by` | 83 | Cats delivered to the basket (award). |
| `thrown` | 84 | Molotovs thrown (lab metric). |
| `smashed` | 85 | Bottles knocked out of enemy hands (award-adjacent, lab metric). |
| `hits[2]` | 86 | Molotovs that lit a room, by thrower team. |
| `stocked` | 628 | `peer -> bottles taken from the crate` (lab metric). |

Client-only state: `_st` (`peer -> [ammo, held hose eid]`, line 88), `_cam_set` (89),
`_reticle` (90), `_bottles` (91), `_spray_snd` (960).

Lab/bot state: `_lab_dummies` (1116), `_bots` (1117), `_hose_s` (1118), `_lab_phase` (1173),
`_lab_cat_tries` (1627).

## Flow

### Level build (`build_static`, `firefighters.gd:163-206`)

Runs on **every peer** and must be deterministic (base-class contract, `scripts/modes/mode.gd:2-3`).
The server reads the `round_time` setting here (`firefighters.gd:164-165`, before game.gd's
short-rounds cut at `scripts/game.gd:191-192`). Builds:

- Hard walls round the map (`wall_in`, `firefighters.gd:166`; `scripts/modes/mode.gd:227-244`).
- Grass + asphalt street, team-coloured curbs, fence stripe, "RED SIDE"/"BLUE SIDE" road paint
  (`firefighters.gd:167-176`).
- Two houses (`_build_house`, `firefighters.gd:225-291`): walls, 30° roof slabs + attic,
  chimney, 6 windows with shutters (the room slots), door, path, 3 hydrants, the molotov crate
  (model + collider + bottles), side fence lines, bushes, and a `GPUParticlesCollisionBox3D`
  per house (client only, `firefighters.gd:287-291`).
- The fence (`_build_fence`, `firefighters.gd:211-222`): a player-only `Build.barrier`
  (layer 2, 48 x 14 x 0.5 at z=0) plus visual chain-link, posts and team pennants.
- The cat lady: post + wicker basket + pink cushion + two "+3%" LEDs, one per side
  (`firefighters.gd:179-190`), the `character-female-b` model with an idle animation
  (`:191-193`), and a collider (`:194`).
- A parked firetruck: `car/firetruck` model + `ModelHull.solid` convex collider
  (`firefighters.gd:198-199`).
- A ground-level `GPUParticlesCollisionBox3D` for spray splashes (client only,
  `firefighters.gd:200-205`), and `Build.surround` scenery (`:206`).

### `server_start` (`firefighters.gd:296-318`)

Server only. For each team: 6 room props (frozen invisible spheres with `"fx": "window"`,
`firefighters.gd:303-307`, health forced to 0 at `:306`) and `hose_count(team size)` hoses
(`firefighters.gd:308-316`; count = `clamp(ceil(n/2), 1, 3)`, `firefighters.gd:127-128`,
team size from `_team_size_at_start` `:322-332`). In non-`fire_*` labs, cats are disabled
(`_cat_t = 1e9`, `firefighters.gd:317-318`).

### `server_tick` (`firefighters.gd:514-535`)

Order each physics tick (game.gd calls `wb_pre` → `mode.server_tick` → `wb_post`,
`scripts/game.gd:368-380`):

1. `super.server_tick` — countdown `time_left` (`scripts/modes/mode.gd:83-85`).
2. `_lab_tick` — labs/bots write this tick's inputs before tools read them (`:517`).
3. `_callouts` — start / 60 s / 15 s announcements (`:538-547`).
4. `_tools_tick` — molotov ammo, hose take/drop, throw, wrong-side respawn (`:552-589`).
5. `_fires_tick` — grow, drain house HP, spread, soot, room visuals, half-house callout,
   burned-down check (`:386-422`).
6. `_ground_fires_tick` — puddle life, torching players who stand in them (`:495-509`).
7. `_hoses_tick` — tether forces, spray, hose state for the stream visual (`:685-714`).
8. `_cat_tick` — cat spawns, jump, landing, basket rescue, expiry (`:802-855`).
9. `_neighbor_tick` — solo practice: neighbour lobs for an empty team (`:870-892`).
10. Soak decay, `_lab_war_end`, and every 0.1 s the `_c_state` ammo/hose sync (`:525-535`).

### Round / match end

- `is_over()` — clock at 0 or a house burned down (`firefighters.gd:1055-1056`). game.gd
  detects it and shows results (`scripts/game.gd:386-387`).
- `winner()` — burned house loses; both = draw; else higher HP wins, |diff| < 0.001 = draw
  (`firefighters.gd:1059-1067`).
- `results_text()` — winner line + awards: Arsonist, Fire chief, Water cannon, Human torch
  maker, Cat rescuer; shame: OWN GOAL, Friendly fire hose (`firefighters.gd:1081-1105`). The
  winning team gets "Won Fire Wars" via `note_all` (`:1094`).
- `hud()` — timer + two house-health bars (`firefighters.gd:1070-1078`).

## Networking

### The mode's own RPC

| RPC | Direction | Reliability | Carries | Notes |
|-----|-----------|-------------|---------|-------|
| `_c_state(st)` (`firefighters.gd:906-908`) | Server → all clients | `unreliable_ordered` | `{peer -> [ammo, held hose eid]}` | Sent every 0.1 s from `server_tick` (`:528-535`) through `_fx_all` (`:898-903`), which runs the method locally on a non-dedicated host and `rpc_id`s every other peer. Drives the prompts (`prompt_for`, `:912-931`), the in-hand bottle meshes (`_bottles_tick`, `:982-1009`) and the reticle (`_reticle_tick`, `:1012-1050`). |

That is the only `@rpc` in the file (verified by grep). Everything else rides on game.gd /
world_buttons.gd plumbing:

### Entity + effect sync (scripts/game.gd)

| RPC | Direction | Reliability | Carries |
|-----|-----------|-------------|---------|
| `_c_spawn(id, kind, xf, data)` (`game.gd:250-253`) | Server → clients | reliable | Full entity spawn (rooms, hoses, molotovs, cats, ground fires) with the data dict. |
| `_c_despawn(id)` (`game.gd:289-298`) | Server → clients | reliable | Entity removal. |
| `_c_snap(ids, f, fl)` (`game.gd:781-792`) | Server → clients | `unreliable_ordered`, priority 1 | 30 Hz snapshots (`SNAP_INTERVAL`, `game.gd:47`): per entity id, position + quaternion + `net_flags`, chunked 32 per packet (`game.gd:712`), full refresh every 30 snapshots (`game.gd:713`). Teleports > 8 m snap instead of slide (`game.gd:778`, `789-791`). |
| `_c_fx(kind, pos, size)` (`game.gd:1080-1084`) | Server → clients | unreliable | One-shot effect (fire/steam/poof/molotov). |
| `_c_sfx(event, pos, size, pitch, ui)` (`game.gd:1102-1107`) | Server → clients | unreliable | Positional sound (whoosh, molotov). |
| `_c_announce(text, big)` (`game.gd:1126-1129`) | Server → clients | reliable | Big callouts (`_say`, `firefighters.gd:1615-1618`). |
| `_s_input` / `_s_input_ex` (`game.gd:690-705`) | Clients → server | `unreliable_ordered`, priority 1 | `{m, r, a, b, pc, gd, td, o}` per player per frame. |

`net_flags` for props packs `health*100 | state << 8` (`scripts/entities/prop.gd:253`): the
mode writes `r.health = fire intensity` and `r.state = soot*100` (`firefighters.gd:412-413`),
and the hose's `state` encodes spray-on + aim height (`firefighters.gd:714`, decoded in
`scripts/entities/prop.gd:437-438`). Player `net_flags` bits are packed at
`scripts/entities/player.gd:311`.

### World-button RPCs (scripts/world_buttons.gd)

The crate is pressed through this system: the client raycasts its camera against the button's
picker volume (layer 23, `world_buttons.gd:52`, pick at `:336-355`, client loop `:711-745`)
and sends `s_press`; the server validates and calls the mode's `on_button`/`on_hold`.

| RPC | Direction | Reliability | Carries |
|-----|-----------|-------------|---------|
| `s_press(tid, bid)` (`world_buttons.gd:591-596`) | Client → server | reliable | Which button was pressed. |
| `s_hover(key)` (`:599-602`) | Client → server | reliable | What the player aims at. |
| `s_hello()` (`:605-608`) | Client → server | reliable | Late joiner asks for all LED states. |
| `_c_press(key, pid)` (`:641-646`) | Server → clients | reliable | Press animation (client predicts its own). |
| `_c_nope(key, why)` (`:649-653`) | Server → clients | reliable | Refusal clunk sound. |
| `_c_led(key, text, col)` (`:656-658`) | Server → clients | reliable | LED text (e.g. "MOLOTOVS", "+3%"). |
| `_c_leds(d)` (`:661-664`) | Server → clients | reliable | Bulk LED sync. |
| `_c_flash(key, text, secs, col)` (`:667-675`) | Server → clients | reliable | One-player LED flash ("FULL 3/3", `firefighters.gd:599-601`). |

Server-side press validation (`_check`, `world_buttons.gd:457-494`): rate limit 8/s (`:54`),
player exists, reach 3 m (`:53`), line of sight from the head (`:498-504`), team match
(`:487-488`), cooldown, and the mode's `button_enabled` (`:491-493`; the crate refuses when
full or holding a hose, `firefighters.gd:593-596`). While a player hovers a button, the
`{grab}`/`{use}` bits are masked out of their input so a crate click doesn't also slap
(`MASK = 2 | 8`, `world_buttons.gd:56`, `398-404`). Hold-to-fill runs through
`world_buttons.tick` → `on_hold` (`world_buttons.gd:361-377`, `firefighters.gd:611-617`).

## Physics and entities used

Everything dynamic is a `scripts/entities/prop.gd` (`RigidBody3D`) or a player. No joints, no
vehicles, no areas are used by this mode.

- **Rooms** (`firefighters.gd:303-307`): frozen (`FREEZE_MODE_STATIC`) props, one invisible
  collision-less sphere part each, `"fx": "window"`, `nograb`, `fragility: 0`. They are pure
  visual carriers: `health` = fire intensity, `state` = soot (drives `Fx.Fire.drive`,
  `scripts/entities/prop.gd:373-374`, `scripts/fx.gd:290`).
- **Hoses** (`firefighters.gd:310-316`): props with two cylinder parts, mass 6,
  `"tool": "hose"`, an `anchor` (hydrant top) for the tether line visual
  (`scripts/entities/prop.gd:186-195`, `375-385`), `nograb`, status label "RED HOSE".
  - Taken (`_take_hose`, `firefighters.gd:655-662`): switched to `FREEZE_MODE_KINEMATIC`,
    `freeze = true`, `collision_layer = 0`, `collision_mask = 0` (no physics while held);
    placed in front of the holder each tick (`_place_hose`, `:679-682`).
  - Dropped (`_drop_hose`, `:665-675`): back to layer 1 / mask 1, unfrozen, zero velocity.
  - Tether: a spring force pulls the hose (or the holder, 1800 N vs 900 N) back inside
    `TETHER` 15 m of the anchor (`firefighters.gd:697-707`).
  - `on_prop_fell` resets a dropped hose to its home (`firefighters.gd:858-864`).
- **Molotovs** (`_molotov`, `firefighters.gd:339-350`): props, mass 1.2, `"splat": true`,
  `"splat_fx": "molotov"`, `"fx": "wick"` (a small flame on the neck), `life: 12`,
  `adamp: 1.0`, `nograb`, spawned with `vel`. Splat works via `contact_monitor` +
  `body_entered` (`scripts/entities/prop.gd:135-138`), armed only after being thrown or
  spawned flying (`:227-233`), then `_on_splat` (`:257-273`) calls `game.on_splat` →
  the mode's `on_splat` (`firefighters.gd:434-479`) and despawns the bottle.
  Launch velocity: `throw_vel` = flat 9.5 m/s along the camera + up (4.0 + pitch*9.0)
  (`firefighters.gd:43-45`, `354-357`); hand offset 0.7 forward + 0.5 up (`:360-363`).
- **Ground fires** (`firefighters.gd:470-473`): frozen invisible sphere props with
  `"fx": "ground"`, tracked in `ground_fires` with a 6 s life; they torch players within
  1.3 m (`:495-509`).
- **Cats** (`firefighters.gd:814-819`): props, mass 4, frozen until they jump at t > 4 s
  (`:828-831`), then grabbable (`grabbers` meta); on landing they get `ai = "hop"`
  (`:839`, hop impulses in `scripts/entities/prop.gd:319-323`). Basket check is a flat
  distance + height window around `BASKET` (`firefighters.gd:843-852`).
- **Static level**: `Build.box`/`Build.cyl` create `StaticBody3D` on layer 1 with box/cylinder
  shapes (`scripts/build.gd:433-489`); `Build.collider` is an invisible solid box
  (`:291-301`); `Build.barrier` is a player-only wall on **layer 2** (`:705-716`) — used for
  the fence and the map walls, so thrown bottles and water pass it.
- **World-button pickers**: `StaticBody3D` on **layer 23** (`1 << 22`,
  `scripts/world_buttons.gd:52`, `130-146`); the crate uses a sphere picker
  (`"sphere": true`, `firefighters.gd:280`).
- **Raycasts**: spray and the landing reticle use `PhysicsDirectSpaceState3D.intersect_ray`
  with `collision_mask = 1` (`firefighters.gd:727-739`, `1034-1049`) and
  `intersect_shape` with a `SphereShape3D` for the water push (`:762-768`).
- **Particle collision**: `GPUParticlesCollisionBox3D` for the spray and house boxes
  (`firefighters.gd:200-205`, `287-291`) — visual only, client only.
- **Firetruck**: `ModelHull.solid` builds a convex-piece hull from the model mesh with a
  fallback box list (`firefighters.gd:199`, `scripts/model_hull.gd:148`).

Forces/impulses that will need retuning in Unity: spray push 2600 N (enemy) / 1600 N
(mate) / mass-scaled for props (`firefighters.gd:775`, `787`), hose kickback 120 N
(`:722`), tether 900/1800 N (`:700`, `:707`), torch impulse (`:488`), cat jump impulse
(`:831`), splat player impulse (`scripts/entities/prop.gd:266`).

## Player input used

Input bits are packed client-side (`scripts/game.gd:642-659`): 1 jump, 2 grab, 4 slap,
8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch; plus `m` (move), `a` (camera
aim vector), `o` (camera origin). The mode reads `game.inputs[pid]["b"]` and `p.aim`:

| Input | Where used | Action |
|-------|-----------|--------|
| `{grab}` (2) | world button `s_press` (masked from mode input while hovering, `scripts/world_buttons.gd:56`, `398-404`) | Take a bottle from the crate (click) / keep filling (hold, `firefighters.gd:605-617`). Also the normal grab button for carrying cats. |
| `{slap}` (4) | `_tools_tick` (`firefighters.gd:585-586`) | Lob a molotov (edge-triggered, 0.5 s cooldown). |
| `{slap}` (4) held | `_hoses_tick` (`firefighters.gd:708-713`) | Spray the hose while held. |
| `{use}` (8) | `_tools_tick` (`firefighters.gd:575-584`) | Take a free hose within 2 m / drop the held one (edge-triggered). |
| `{jump}` (1), `{sprint}` (16) | player movement | The `fire_wall` lab sprints + jumps at the fence (`firefighters.gd:1190`). |
| aim (`a`) | `_throw` (`:639-641`), `_spray` (`:724`), `_place_hose` (`:680`) | Throw direction, spray height, hose facing. |

Notes:

- While armed or hosing, `slap_cd` is held up so the throw button doesn't also slap people
  (`firefighters.gd:587-589`).
- `busy` = knocked, in a vehicle, or holding a grab target: no tool actions then
  (`firefighters.gd:574-579`).
- A player found on the enemy side of the fence (`z * _f(team) > 0.4`) has their hose dropped
  and is respawned (`firefighters.gd:569-573`).
- Contextual prompts come from `prompt_for` (`firefighters.gd:912-931`): "spray / drop hose"
  while holding, "take HOSE" near one, "molotov n/3" otherwise.
- The how-to-play card is `scripts/intros.gd:102-115`.

## Visuals / audio built

All in code; no scenes.

- **Houses** (`_build_house`, `firefighters.gd:225-291`): wall box, two 30° roof slabs +
  attic fill + chimney, floor trim, corner boards, 6 windows (dark pane, sill, lintel, mullion,
  two shutters), door + step + awning, team-coloured path, hydrants (3 cylinders each), crate
  (`survival/box-large` model + collider + 5 green bottle cylinders), side `fence_line`s, two
  bushes. Team colours `HOUSE_COLORS`/`ROOF_COLORS` (`:48-49`).
- **Fence** (`:211-222`): translucent chain-link box, top rail, 17 posts, 16 x 2 team pennants.
- **Street**: grass, asphalt (with painted edge lines via `Build.box` surface matching,
  `scripts/build.gd:454-455`), team curbs, fence stripe, "RED SIDE"/"BLUE SIDE" `Build.paint`
  labels (`firefighters.gd:175-176`).
- **Cat lady**: post, wicker basket (12 slats), pink cushion, two `+3%` LEDs facing each side
  (`firefighters.gd:181-190`), `character-female-b` model playing "idle" (`:191-193`).
- **Firetruck**: `car/firetruck` model + hull collider (`:198-199`).
- **Room fire**: `Fx.Fire` "window" kind — flames, halo, smoke, embers, glow and soot meshes
  driven by `health` (intensity) and `state` (soot) (`scripts/fx.gd:210-313`,
  `scripts/entities/prop.gd:373-374`). Ignite/extinguish bursts: `game.fx("fire", ...)`
  (`firefighters.gd:376`, `:440`, `:490`) and `game.fx("steam", ...)` (`:381`).
- **Molotov**: wick flame on the bottle (`"fx": "wick"`, `firefighters.gd:344`;
  `scripts/fx.gd:231-236`), orange burst on splat (`splat_fx`, `scripts/fx.gd:158-161`).
- **Hose stream**: `Fx.Water` — an `ImmediateMesh` tube with a custom shader + drops/splash/
  mist GPU particles, cut short at the first world hit (`scripts/fx.gd:316-390+`,
  `scripts/entities/prop.gd:431-455`). The hose line from anchor to nozzle is a stretched
  cylinder (`scripts/entities/prop.gd:375-385`).
- **Landing reticle**: an unshaded orange `TorusMesh` placed by simulating the throw arc
  1/30 s steps with raycasts, oriented to the hit normal (`firefighters.gd:1012-1050`).
- **Bottles in hand**: a small emissive green `CylinderMesh` per player, shown when ammo > 0
  and no hose held (`firefighters.gd:982-1009`).
- **Cat rescue**: `game.fx("poof", ...)` (`firefighters.gd:850`).
- **Labels**: prop status labels ("MEOW!! / *zoomies*" for cats, `firefighters.gd:818`;
  "RED HOSE" for hoses, `:314`), crate LED "MOLOTOVS" (`:281-282`), basket LEDs "+3%"
  (`:189-190`). Held hoses hide their sign (`firefighters.gd:948-956`).
- **HUD**: timer + two house bars (`hud()`, `firefighters.gd:1070-1078`); big callouts via
  `game.announce` (`_say`, `:1615-1618`): start, ONE MINUTE, 15 SECONDS!, house half gone,
  CAT!, OWN GOAL, CAT SAVED +3%, house burned down (`:414-422`, `:466`, `:538-547`, `:820`, `:849`).
- **Sounds**: throw whoosh (`game.sfx("whoosh", ...)`, `firefighters.gd:642`;
  `audio/whoosh/`), bottle break (`splat_fx: "molotov"`, `:344`; `audio/molotov/` glass +
  whoomph, 4 variants), hose spray loop per hose (`_spray_sounds`, `:963-979`;
  `Audio.loop_player`, `scripts/audio.gd:157-174`; `audio/hose_spray/`), fire/steam/poof
  one-shots via `game.fx` (`scripts/game.gd:1073-1077`), button-refusal clunk
  (`scripts/world_buttons.gd:649-653`), announce sounds (`audio/announce/`,
  `audio/announce_big/`).

## Bots

Two bot paths, both built on the same brain:

1. **Lab bots** (`_lab_war`, `firefighters.gd:1362-1406`): dummy player bodies spawned by the
   lab (`_dummy`, `:1166-1170`) driven by `_bot_input` each tick.
2. **Networked / filler bots** (`bot_input`, `firefighters.gd:1630-1645`): the server calls
   this for `--bot` clients (`scripts/spectator.gd:222-242`) and BOTS-ON fillers
   (`scripts/bots.gd`). It wraps `_bot_input` with per-bot skill (`BotBrain.skill`,
   `scripts/bot_brain.gd:24-31`; aim spread scaled by `err_k = lerp(1.7, 0.6, skill)`,
   `firefighters.gd:1637`) plus cat duty.

### The brain (`_bot_input`, `firefighters.gd:1457-1544`)

- Grabs something or is knocked: stand still (`:1464-1467`).
- Finds the worst-burning room of its own team (`:1468-1473`).
- **Hose duty**: bot #k hoses while more than k rooms burn and a hose is free
  (`:1476-1478`); sticks to one room until it's out (`:1485-1490`); walks to the nearest free
  hose, taps `{use}` to take it (`:1492-1499`), walks to a spray spot in front of the room
  (closer for upstairs, `:1500`) and sprays with `_hose_aim` (`:1500-1506`). Drops the hose
  when the fires are out (`:1507-1508`).
- **Fence duel**: holding a hose and an enemy is across the fence within 7 m: spray them
  (`:1480-1483`).
- **Restock**: out of bottles (or mid-restock), walk to the crate, aim at it with
  `buttons.aim_at`, hold the button until full (`:1509-1519`).
- **Throw**: pick a random not-yet-burning enemy room (`:1520-1529`), walk to a standing spot
  (`_steer` slides around crates/hydrants, `:1557-1576`), aim with `_throw_aim` (the inverse
  of `throw_vel`, `:1348-1357`) plus skill-scaled yaw/pitch error, and throw once still
  (`:1530-1544`).

### Cat duty (`_bot_cat`, `firefighters.gd:1648-1687`)

The team's last bot, if skilled enough (skill >= 0.45) and off cooldown: find a landed cat on
its side nobody holds, walk to it (`BotBrain.steer`, `scripts/bot_brain.gd:68-110`), grab it
(bit 2), carry it to the basket and `p.throw_at(BASKET)` (`firefighters.gd:1652-1660`,
`scripts/entities/player.gd:1780-1802`).

`_hose_aim` (`firefighters.gd:1593-1607`) searches camera pitches so the simulated spray arc
(`Prop.spray_points`, `scripts/entities/prop.gd:418-428`) lands closest to the target.

## Labs

Run with `./lab.sh <name>`; `lab.sh:10` routes `hose|hose_up|molotov|fire_*` to the fire mode.
Results print as `LAB <name> {...}` and the process quits (`scripts/modes/mode.gd:721-729`).

| Lab | Code | What it checks |
|-----|------|----------------|
| `hose` | `firefighters.gd:1121-1137`, `1141-1155` | Host takes a hose (Use) and sprays a burning ground-floor window: held flag, spraying state, fire goes out (`out_after_s`), holder pushed by kickback. |
| `hose_up` | same, room 4 | Same for an upstairs window (stepped back). |
| `molotov` | `firefighters.gd:1156-1157`, `1280-1338`, `1342-1344` | Host throws over the fence at BLUE room 1; a BLUE dummy takes a hose and puts it out. Checks `lit_room`, `over_fence`, `out_after_s`, `blue_hp`, `put_out_by_dummy`, and that the whoosh + molotov sounds played (`Audio.tally`, needs `LAB_SFX=1`). |
| `fire_wall` | `firefighters.gd:1158-1159`, `1176-1232` | Sprint + jump at the fence for 4 s (must never cross, `crossed` false); standing at the crate gives nothing (`idle_ammo` 0); a dummy's click gives 1 bottle; holding fills to 3 (`stock_full_s`); a click when full is refused (`full_press` = "disabled"); the enemy team's crate refuses (`enemy_crate` = "team"). |
| `fire_cat` | `firefighters.gd:1160-1161`, `1237-1269`, `1272-1277` | A cat lying on the ground does nothing (`hp_after_ground` stays 80); a cat thrown into the basket gives +3% (`hp_after_basket` = 83) and credits Cat rescuer (`rescued` = 1). |
| `fire_1v1` / `fire_3v3` / `fire_8v8` | `firefighters.gd:1162-1163`, `1362-1406`, `1410-1449` | Bots play a whole round. Checks: nobody crossed the fence, `stocked > 0`, and each team got `hose_count(team size)` hoses. Reports thrown/put-out/hose-seconds/hits/smashed/torched/cats-saved per team. |
| `fire_bots` | `firefighters.gd:1385-1387`, `1445-1448` | Same but through the networked-bot brain (`bot_input`). Stricter pass: both teams throw >= 4, >= 2 fires out total, both hose > 3 s. 420 s budget (`lab.sh:92`). |
| `fire_demo` | `firefighters.gd:1114`, `1370-1371`, `1391-1406` | Not in `lab.sh`: manual screenshot run. 3v3 bots, both houses kept burning (6 rooms forced to 0.75), HP pinned at 100, never ends; the host hoses the upstairs middle window. |
| `fire_settings` | `scripts/mode_settings_lab.gd:100-101`, `lab.sh:87` | The pre-match `round_time` setting actually changes the mode's clock. |
| `bots_fire` / `bots_off_fire` | `scripts/bots_lab.gd:1-15`, `lab.sh:91` | BOTS ON: a solo host's match fills with bots that move and the match ends. BOTS OFF: no bot body ever appears. |
| `hitbox_fit_fire` | `scripts/hitbox_audit.gd:42`, `lab.sh:91` | Collider-vs-mesh audit; fire's budget is [15, 5, 0] m² of stray collider (mostly the truck). |

Lab scaffolding helpers: `lab_run`/`lab_tick`/`lab_report` (`scripts/modes/mode.gd:700-729`),
`buttons.aim_at`/`buttons.press`/`buttons.pos_of` for scripted button presses
(`scripts/world_buttons.gd:571-573`, `426-446`, `304-311`).

## Port risks

### 1. Jolt / Godot physics behaviour

- **Force and impulse tuning is load-bearing**: spray push (2600/1600 N, `firefighters.gd:775`),
  tether springs (900/1800 N, `:700`, `:707`), kickback (120 N, `:722`), torch impulse
  (`:488`), water push on props (`minf(mass, 20) * 30`, `:787`). Unity's PhysX will need
  re-tuning of every one of these; the knock thresholds (0.8 s enemy / 0.9 s mate soak,
  `:38-39`) assume these force levels.
- **Freeze modes**: the mode flips hoses between `FREEZE_MODE_STATIC` (rooms),
  `FREEZE_MODE_KINEMATIC` (held hose, `:657`) and dynamic (dropped, `:673`), and toggles
  `collision_layer`/`collision_mask` to 0 while held (`:659-660`). Unity rigidbodies have
  `isKinematic` but not the same freeze-mode/mask juggling; plan an explicit state machine.
- **`contact_monitor` splat**: molotovs splat via Godot's contact reporting
  (`scripts/entities/prop.gd:135-138`, `227-233`, `257-273`), including the "armed only after
  thrown" rule. Unity collision callbacks (`OnCollisionEnter`) differ; the arming logic
  (grabbers meta, `was_held`) must be reimplemented.
- **Physics interpolation**: the reticle uses `Interp.drawn_pos` (`firefighters.gd:1032`,
  `scripts/interp.gd:17-18`) and respawn calls `reset_physics_interpolation`
  (`scripts/modes/mode.gd:212`). Unity's `Rigidbody.interpolation` + manual teleport handling
  is the equivalent.
- **Raycasts everywhere**: spray occlusion (`firefighters.gd:727-739`), water shape queries
  (`:762-768`), reticle arc (`:1034-1049`), button sight lines
  (`scripts/world_buttons.gd:498-504`). Straightforward in Unity (`Physics.Raycast`,
  `Physics.OverlapSphere`) but the collision masks (layer 1 world, layer 2 players-only,
  layer 23 button pickers) must be mapped.

### 2. Godot-only APIs with no direct Unity equivalent

- `GPUParticles3D` / `GPUParticlesCollisionBox3D` (fire, smoke, spray, `firefighters.gd:200-205`,
  `287-291`) → Unity Particle Systems + particle collision modules.
- `ImmediateMesh` + inline shader for the water tube (`scripts/fx.gd:329-347`) → a Unity
  mesh/shader or a trail renderer.
- `Label3D` (status labels, LEDs, road paint) → Unity TextMeshPro world space.
- `TorusMesh`/`CylinderMesh`/`BoxMesh` built in code (`firefighters.gd:992-1026`) →
  `GameObject.CreatePrimitive` or procedural meshes.
- `StandardMaterial3D` with `emission_enabled`, `SHADING_MODE_UNSHADED`, `no_depth_test`,
  `transparency` (`firefighters.gd:998-1024`) → URP/HDRP materials.
- `OmniLight3D` in `Fx.Fire` (`scripts/fx.gd:256-261`, flicker at `:307-310`) → Unity point
  lights (many rooms burning = many lights; consider batching).
- `Tween` for puff animations (`scripts/fx.gd:179-183`) → DOTween or coroutines.
- `PhysicsDirectSpaceState3D`, `PhysicsRayQueryParameters3D`, `PhysicsShapeQueryParameters3D`,
  `SphereShape3D`, `get_rid()` (`firefighters.gd:727-768`, `1034-1049`) → Unity physics query
  structs.
- `Time.get_ticks_msec()` (`firefighters.gd:686`), `Engine.physics_ticks_per_second`
  (`:1640`), `OS.has_environment("FW_DEBUG")` (`:1616`) → Unity equivalents.
- Dynamic RPC dispatch via `callv("rpc_id", ...)` (`firefighters.gd:900-903`,
  `scripts/game.gd:1113-1117`) → Unity Networking (Netcode for GameObjects / NGO or Mirror)
  with explicit target/visibility.
- GDScript conveniences used heavily: `%` string formatting, `PackedStringArray.join`,
  `Array.filter` with lambdas (`firefighters.gd:123`), `snappedf`/`lerpf`/`clampf`/`minf`/
  `maxf`, dictionary `.get` with defaults, `match` statements (`:323-327`).

### 3. The world-button system

The crate interaction is not a simple trigger: it needs the whole
`scripts/world_buttons.gd` ported — camera raycast picking against layer-23 volumes, 3 m
reach, head-height line of sight, team gating, 8 presses/s rate limit, hold-to-use ticking,
input masking of `{grab}`/`{use}` while hovering, LED sync, and client-side press prediction
(`scripts/world_buttons.gd:52-58`, `336-355`, `361-421`, `426-494`, `711-745`). This is the
single biggest shared dependency of the mode.

### 4. Networking model

- Server-authoritative with 30 Hz unreliable snapshots + reliable spawn/despawn
  (`scripts/game.gd:47`, `250`, `289`, `781`). The mode's own `_c_state` is
  `unreliable_ordered` at 10 Hz (`firefighters.gd:528-535`, `906`). Unity's networking stack
  must reproduce: ordered-unreliable for transforms/state, reliable for spawns/announces,
  chunked packets (32 entities, `scripts/game.gd:712`), and teleport-vs-slide detection
  (`:778`, `789-791`).
- `net_flags` bit packing (prop health/state in one int, `scripts/entities/prop.gd:253`;
  player flags, `scripts/entities/player.gd:311`) is a compact wire format worth keeping.
- Input is sent every frame as unreliable-ordered with press counters to survive loss
  (`scripts/game.gd:686`, `690-705`; `scripts/press_track.gd`). The mode's edge-triggered
  actions (throw, hose take/drop) rely on `_prev_b` diffing (`firefighters.gd:556-557`), so
  lost/duplicated packets matter.

### 5. Deterministic level build on every peer

`build_static` runs on all peers and must produce identical geometry
(`scripts/modes/mode.gd:2-3`). It uses seeded helpers (`Build.surround(self, ..., 21, "nswe")`,
`firefighters.gd:206`) and no unseeded randomness. A Unity port that builds the level only on
the server (or streams it) changes this contract; if it builds on every peer, keep the RNG
seeded identically.

### 6. Team plumbing

Teams come from `scripts/teams.gd` via `team_plan` (`scripts/modes/mode.gd:615-631`), the
camera turn uses `home_dir` (`firefighters.gd:143-144`), and spawn data carries team hats
(`:135-139`). Hose count scales with the *starting* team size
(`_team_size_at_start`, `firefighters.gd:322-332`), which reads the team plan — a Unity port
needs the same "team size at round start" source.

### 7. Misc engine-specific behaviour

- The cat "hop" AI applies impulses on a timer inside the prop's `_physics_process`
  (`scripts/entities/prop.gd:319-323`).
- Splat arming depends on Godot's `grabbers` meta and `was_held` tracking
  (`scripts/entities/prop.gd:227-233`).
- The hose tether uses `apply_central_force` toward the anchor every tick
  (`firefighters.gd:697-707`) — a soft constraint, not a joint; Unity needs the same force
  model (or a Spring Joint) with matching stiffness.
- Dedicated servers skip all visuals (`Net.dedicated` guards throughout, e.g.
  `firefighters.gd:200`, `287`; `scripts/build.gd:285-286`, `306-307`) — keep a headless path.
- The `FW_DEBUG` env var gates callout logging (`firefighters.gd:1616-1617`).