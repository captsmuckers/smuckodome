# Suburban Disaster

A wobbly physics party game. One cursed neighborhood, lots of short modes.
Built with Godot 4.7 (Jolt physics), everything defined in GDScript text files.

## Modes
Each mode is built around a different verb, and most are co-op: work together, blame each other.
See **DESIGN.md** for the full re-assessment of every idea (what was merged, cut, or parked).

| Mode | Verb | Goal |
|---|---|---|
| Lobby | hang out | Slap friends, joyride the cart/chair/mower/tub/hot tub. Stand on a pad to vote. |
| Moving Day | carry (co-op) | Get everything into the truck: furniture, a cake, and sleeping Grandma (don't wake her). |
| Elevator of Doom | balance (co-op) | 20 floors. The platform tilts toward the weight, so spread out. Fallen players throw pies. |
| Bomb Squad | throw/dunk (co-op) | Bombs fall on a birthday party. Dunk them in the pool. Hot hands: pass it on. |
| Ragdoll Firefighters | spray (co-op) | Hoses buck unless two people hold them. Fires spread. Catch the cats. |
| Duct Tape Bridge | build (co-op) | Tape junk across a storm drain, then get everyone, the grill and the cooler over. |
| Hot Tub Rally | crew ride (co-op) | One driver, three paddlers. Paddle in sync. Shove your crewmates overboard. |
| Tug of War | pull (teams) | RED vs BLUE. Heave in sync, slap them off the rope, tape it to your stump. Trucks in the final round. |
| Neighbor Siege | launch (teams) | Tape a fort round your gnome, then stomp the seesaw catapult together: 1 stomper = short, 2 = on target, 3+ = long. Ride the bucket to invade. First to 3 gnomes. |
| Cart Derby | ram (free-for-all) | Carts and mowers on a garage roof. Wrecked players throw pies. |

### Shared systems
- **Vehicles** (`scripts/entities/vehicle.gd`): cart, mower, office chair, bathtub, hot tub (4 seats), tow truck.
  Steer toward the stick, Jump = boost, Slap = ram, Use = get in (driver, or crew if taken) / out.
  Crew: Jump = paddle (in sync = faster), Slap = shove a crewmate overboard. Big hits throw people out.
- **Duct tape** (`game.tape()`): hold something against something else, press Use. Use again with nothing new to stick
  it to = rip the tape. Modes can make tape flex (`tape_flex_deg`) and snap when a one-end piece is overloaded (`tape_snap_load`).
- **Tools** (`tool` prop data, `mode.on_tool()`): held props with their own Slap action, like the hose.
- **Pies** (`mode.stock_pies()`, `splat` props): thrown junk that knocks people over. Used for heckler balconies.
- **Teams** (`mode.team_of()`, `team_spawn_data()`): balanced RED/BLUE with hats.
- **Lives / scores / rankings / spectator benching** in `mode.gd`. **FX**: boom, poof, splash, splat, fire, steam, tape.


## Controls
| | Keyboard/mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Jump (boost in vehicles) | Space | A |
| Grab (hold; a yellow GRAB marker shows the target) | E, Shift, LMB | RT, RB |
| Slap / throw while holding / ram in vehicles / spray (hold) with a hose | F, RMB | X, LT |
| Use: get in/out of vehicles, tape held object (or rip its tape) | Q | Y |
| Jump while holding the rope = HEAVE; Jump as hot tub crew = PADDLE | Space | A |
| Leave | Esc twice | Start twice |

Solo players get double carrying strength so every mode can be tried alone.

## Control lab
`./lab.sh` runs scripted scenarios headless and prints metrics. Control scenarios (turn, carry_box, carry_cake,
carry_couch, slap, throw, drive, tape) run in the lab mode. Mode scenarios run inside their mode: hose, hose_up (fires
put out), bridge, bridge_cantilever, bridge_idle (tape holds or snaps), tub, tub_crew (solo vs paddling crew run),
tug (rope stability), siege / siege_solo / siege_ride (catapult range). Run it after touching player/vehicle/tape code. `./lab.sh tub_crew` runs one.

## Networking
The server simulates all physics; clients only send inputs and draw what the server sends.
Default port **7777/UDP**.

```
# Dedicated server (no window)
godot --headless --path . -- --server --port=7777
SuburbanDisaster.exe --headless -- --server --port=7777     # exported build on Windows

# Player
godot --path .            # menu: enter the server address, Join
```

Other flags (after `--`): `--host` (host & play), `--join=ADDR`, `--name=X`, `--mode=moving|elevator|bombs|fire|bridge|hottub|tug|siege|derby|lab`,
`--short` (15 s rounds), `--bot` (random inputs), `--debug` (status every 4 s).

## Layout
- `scripts/net.gd` connection + roster (autoload `Net`)
- `scripts/game.gd` entity spawning, snapshots, input routing, round flow
- `scripts/entities/` player (wobbly self-righting rigid body), prop (anything breakable), kinematic (moving obstacles)
- `scripts/modes/` one file per mode; `mode.gd` is the base class
- `scripts/build.gd` geometry helpers; levels are built in code

## Adding a mode
1. Copy a mode in `scripts/modes/`, extend `mode.gd`.
2. `build_static()` makes level geometry (runs on every peer, must be deterministic).
3. `server_start()` spawns props; `server_tick()` runs rules; `is_over()` / `results_text()` end the round.
4. Register it in `MODES` in `game.gd` and add a pad in `lobby.gd`.
