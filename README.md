# Suburban Disaster

A wobbly physics party game. One cursed neighborhood, lots of short modes.
Built with Godot 4.7 (Jolt physics), everything defined in GDScript text files.

## Modes
Each mode is built around a different verb.

| Mode | Verb | Goal |
|---|---|---|
| Lobby | hang out | Slap friends, joyride the cart/chair/mower/tub. Stand on a pad to vote. |
| Moving Day | carry (co-op) | Get everything into the truck: furniture, a cake, and sleeping Grandma (don't wake her). |
| Elevator of Doom | survive (FFA) | 20 floors, one terrible event per floor. Fall off and you're out. |
| Hot Potato | throw & dodge (FFA) | Bombs burn your hands, so throw them at friends. Blown off the deck = lose a life. |
| Cart Derby | drive & ram (FFA) | Shopping carts on a garage roof. Hard crashes throw you out. Last cart rolling wins. |

### Shared systems for upcoming modes
- **Vehicles** (`scripts/entities/vehicle.gd`): cart, mower, office chair, bathtub, tow truck presets.
  Steer toward the stick direction, Jump = boost, Slap = ram, Use = get in/out, big hits eject you.
- **Duct tape** (`game.tape()`): hold an object against another and press Use to weld them (modes with `allow_tape`).
  Base for Furniture Mechs, Trebuchet Neighbors, Garage Rockets, Duct Tape Bridge, Cardboard Castle Siege.
- **Lives / scores / rankings / spectator benching** in `mode.gd`.
- **FX** (`game.fx("boom"|"poof"|"splash"|"tape", pos)`).

Planned: Mower Sumo, Office Chair Grand Prix, Bathtub Rally, Tow Truck Tug of War (vehicles);
Furniture Mechs, Trebuchet Neighbors, Garage Rockets, Duct Tape Bridge, Cardboard Castle Siege (tape);
Aquarium Transfer, Inflatable Fight Club, Ragdoll Firefighters.

## Controls
| | Keyboard/mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Jump (boost in vehicles) | Space | A |
| Grab (hold; a yellow GRAB marker shows the target) | E, Shift, LMB | RT, RB |
| Slap / throw while holding / ram in vehicles | F, RMB | X, LT |
| Use: get in/out of vehicles, tape held object | Q | Y |
| Leave | Esc twice | Start twice |

Solo players get double carrying strength so every mode can be tried alone.

## Control lab
`./lab.sh` runs scripted scenarios headless (turn, carry_box, carry_cake, carry_couch, slap, throw, drive, tape)
and prints feel metrics (turn time, stop slide, how steady carried objects stay, throw distance...).
Run it after touching player/vehicle code.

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

Other flags (after `--`): `--host` (host & play), `--join=ADDR`, `--name=X`, `--mode=moving|elevator|hotpotato|derby|lab`,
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
