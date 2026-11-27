# Suburban Disaster

A wobbly physics party game. One cursed neighborhood, lots of short modes.
Built with Godot 4.7 (Jolt physics), everything defined in GDScript text files.

## Modes
| Mode | Goal |
|---|---|
| Lobby | Hang out, slap friends. Stand on a pad to vote; when everyone's on a pad the vote starts. |
| Moving Day | Carry the furniture into the truck. Paid for whatever survives. Heavy stuff needs 2+ people. |
| Wedding Cake | Carry a $5,000 cake past sprinklers, a plank over a ditch and a golden retriever to the altar. |
| Grandma Express | Carry sleeping Grandma across a busy street to bingo. Jostle her and she wakes up swinging. |
| Elevator of Doom | 20 floors, one terrible event per floor. Fall off and you're out. Last one standing wins. |

Coming next: Cart Derby, Mower Sumo, Office Chair Grand Prix, Bathtub Rally, Tow Truck Tug of War,
Furniture Mechs, Trebuchet Neighbors, Garage Rockets, Duct Tape Bridge, Cardboard Castle Siege,
Aquarium Transfer, Hot Potato Bomb Squad, Inflatable Fight Club, Ragdoll Firefighters.

## Controls
| | Keyboard/mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Jump | Space | A |
| Grab (hold) | E, Shift, LMB | RT, RB |
| Slap / throw while grabbing | F, RMB | X, LT |
| Leave | Esc twice | Start twice |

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

Other flags (after `--`): `--host` (host & play), `--join=ADDR`, `--name=X`, `--mode=moving|cake|grandma|elevator`,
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
