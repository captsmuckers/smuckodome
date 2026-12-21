# SmuckoDome Unity port: conventions

Paste this file, CHEATSHEET.md and the card into every port task. HARNESS.md is the test loop. INVENTORY.md is the queue.
Engine: **Unity 6000.3.30f1 (Unity 6.3 LTS)**, C# 9, .NET Standard 2.1. Networking: **FishNet 4.7.4** (UPM git URL, never
copied). Clients: Windows + Linux. Servers: Windows, Linux, Docker (Unity Dedicated Server build). Windows builds use
**Mono** (IL2CPP for Windows needs a Windows host; the build VM is Linux); start Linux on Mono too.

## Layout and assemblies

| Path | Assembly / namespace | What | References |
| --- | --- | --- | --- |
| `port/core/<Area>/` | `SmuckoDome.Core` / `SmuckoDome.Core.<Area>` | Engine-free logic. Also a Unity local package (`file:../../core`). `noEngineReferences`. Areas so far: `Gd` (Godot compat), `Rng`, `Procgen`, `Blackjack`, `Modes`, `Settings`, `Economy`, `Records`, `Bots`, `Net`, `Platform`. A new area = a new folder; one game's rules = `Core/<GameName>/` (e.g. `Core/Artillery`). | nothing |
| `port/dotnet/`, `port/tests/`, `port/golden/` | (harness) | dotnet build + NUnit golden tests | |
| `port/unity/Assets/SmuckoDome/Net/` | `SmuckoDome.Net` | `INetFacade` over FishNet, message ids, the FishNet implementation. Only assembly that may use `FishNet.*`. | Core, FishNet.Runtime |
| `.../Game/` | `SmuckoDome.Game` (`.Modes`, `.Entities`, `.World`, `.WorldButtons`, `.Bots`, `.Space`, `.UI`, `.Snapshots`, `.Platform`) | Everything shared that touches the engine: GameSession, entities, Build, mode bases, world buttons, HUD/UI, camera | Core, Net, Unity.InputSystem, Unity.TextMeshPro |
| `.../Modes/<Mode>/` | `SmuckoDome.Modes.<Mode>` (one asmdef per mode, e.g. `SmuckoDome.Modes.GrandmasNap`) | One mode's engine code. Its pure rules live in `Core/<Mode>/`. | Core, Game, Net |
| `.../Modes/Casino/` | `SmuckoDome.Modes.Casino` | The casino area and tables | Core, Game, Net |
| `.../App/` | `SmuckoDome.App` | Entry point, ModeRegistry (lists every mode) | everything |
| `.../Editor/` | `SmuckoDome.Editor` | Build scripts (editor only) | Core, Game, App |
| `.../Tests/EditMode`, `PlayMode` | `SmuckoDome.Tests.*` | Unity tests (engine code); pure logic is tested with dotnet instead | |

Mode ids, folder names and class names: Godot id `grandmas_nap` -> folder `Modes/GrandmasNap/`, class `GrandmasNapMode`,
core rules `Core/GrandmasNap/`. Built-in ids keep their short names (`fire` -> `Modes/Fire/FireMode`).

## Code style

- C# standard naming: `PascalCase` types, methods, properties, public fields, constants; `camelCase` locals and
  parameters; `_camelCase` private fields. GDScript `round_points` becomes `RoundPoints`, `_phase_t` becomes `_phaseT`.
  Keep the GDScript word order so a reviewer can find it (`pname_of` -> `PNameOf`, `on_player_fell` -> `OnPlayerFell`).
- One public type per file, file named after it (small records/enums for the same feature may share a file).
- Block-scoped namespaces (`namespace X { }`; file-scoped namespaces are C# 10). Four-space indents, braces on new lines.
- Every ported member gets a `/// <summary>` that names the GDScript source as `file.gd:line` (or `:a-b`).
- Keep every number exactly as written (`0.13`, not `0.130f` rounded or renamed). Comments explaining a number are copied.
- C# 9 only: no `record struct`, `global using`, file-scoped namespaces, `required`, raw strings, list patterns.
  `record` (class) and `init` are fine (the assemblies carry an `IsExternalInit` polyfill).
- Nullable reference types are ON in every SmuckoDome assembly (`csc.rsp` with `-nullable:enable` next to each asmdef;
  `<Nullable>enable</Nullable>` in port/dotnet). GDScript `null` checks become `?` types; Unity-assigned fields use `= null!`.
- `using` aliases for vectors: `using Vec3 = System.Numerics.Vector3;` in Game/Modes code that also sees UnityEngine.

## State: GDScript Dictionary and Array to typed C#

| GDScript shape | C# | Example |
| --- | --- | --- |
| Dictionary with fixed keys, mutated in place (a wallet, a bot's memory, a table seat) | `sealed class` with public fields named after the keys. Passed by reference, like the Dictionary was. | `Economy.Wallet` (wallet.gd:64) |
| Dictionary with fixed keys, built once and read (META, setting rows, a card, a weapon row) | `sealed record` with `init` properties | `ModeMeta`, `Settings.SettingRow` |
| Small value tuple (`[peer, title, kind]`, a card `[rank, suit]`, `[value, label]`) | `record` or `readonly struct`; a C# value tuple for private helpers | `Modes.Award(Peer, Title, Kind)` |
| Dictionary keyed by peer id / name / id **that is iterated** (scores, round wins, votes, ledger) | `GdDict<TKey, TValue>` (insertion order, erase-then-add goes to the end: GDScript's rules) | `RoundMachine.RoundWins` |
| Dictionary only looked up, never iterated | `Dictionary<TKey, TValue>` | a cache |
| Array of one kind | `List<T>`; `T[]` for fixed tables and packed arrays (`PackedInt32Array` -> `int[]`/`List<int>`) | |
| Network message `_c_state(d: Dictionary)` | a message class implementing `INetMessage` with typed fields | CHEATSHEET "Networking" |
| Truly free-form data | `GdDict<string, object?>` / `List<object?>` holding `long`, `double`, `string`, `bool`, null, nested lists/dicts | JSON files (`GdJson`), settings values, HUD extras, spawn data, lab reports |

`Dictionary<string, object>` (or `GdDict<string, object?>`) is acceptable ONLY at those loose boundaries. Convert to a
typed class at the boundary (`WalletRules.FromJson`) and work typed inside. Never use `dynamic`.
Loose numbers: JSON numbers are always `double`; use `GdVar.Int(x)` / `GdVar.Float(x)` exactly where GDScript wrote
`int(x)` / `float(x)`.

## Numbers and determinism

- GDScript `float` is 64-bit: `double`. `Vector2`, `Vector3`, `Color`, `Quaternion`, `AABB`, `Rect2` are 32-bit: in
  Core and in game logic use `System.Numerics.Vector2/3/Quaternion` and `Core.Gd.Rgba/Aabb/Rect2` (all `float`). Cast
  with `(float)` exactly where GDScript stored a float into a vector. Vector methods: `Core.Gd.GdVec` (`Normalized()` keeps
  zero at zero; System.Numerics `Vector3.Normalize` gives NaN).
- GDScript `int` is 64-bit: `long` for seeds, hashes, unix times, ticks, money totals, anything multiplied; `int` is fine
  for counts, indices, peer ids, cards.
- Math helpers come from `Core.Gd.GdMath` (round half away from zero, `posmod`, `fposmod`, `wrapf`, `snappedf`,
  `move_toward`, `lerp_angle`, `ease`, `smoothstep`...). Never `Math.Round(x)` without `MidpointRounding.AwayFromZero`,
  never `Math.IEEERemainder`.
- Text players or tests see: `GdFormat.F("%s scored %d", name, n)` and `GdFormat.Str(x)`. Never `string.Format`,
  interpolation or `ToString()` on numbers (culture, and .NET rounds ties differently). The process sets
  `CultureInfo.DefaultThreadCurrentCulture = InvariantCulture` at boot anyway. String compares: `string.CompareOrdinal`.
- Random: `Core.Rng.GodotRng` for `RandomNumberGenerator`, `Core.Procgen.Seeded` for seeded.gd, `Core.Rng.GodotGlobalRandom`
  for global `randi()/randf()/shuffle()/pick_random()` (passed in, never a static the code reaches for). Never
  `System.Random`, `UnityEngine.Random`, `Guid`, or `HashSet` iteration where order decides anything. Keep the order and
  number of draws (HARNESS.md "Traps").
- Sorting: `GdSort.Custom(list, (a, b) => ...)` with the GDScript lambda as written (stable; identical to Godot for 16
  items or fewer). Never `List.Sort` or LINQ `OrderBy` for ported sorts.
- Iteration order: iterate `List`s and `GdDict`s, never `Dictionary`/`HashSet`, when order can matter.
- `BuildStatic` (level building) must give the same result on every peer: only seeded randomness, no wall clock.

## Coordinates (Godot space everywhere in game logic)

All game logic (Core and every mode) keeps **Godot coordinates**: right-handed, +Y up, **-Z forward**, yaw = rotation
about +Y in radians, counter-clockwise from above. Ported numbers stay exactly as in GDScript. Only engine adapters
convert, in one place: `SmuckoDome.Game.Space.GdSpace` (`(x, y, z)` -> Unity `(x, y, -z)`, yaw `a` -> Unity `-a` degrees,
quaternion `(x, y, z, w)` -> `(-x, -y, z, w)`, euler degrees `(x, y, z)` -> `(-x, -y, z)`). Entities, `Build`,
`IPhysicsQuery` and the camera rig take and return Godot-space `System.Numerics` vectors. A mode file never contains
`UnityEngine.Vector3`; only visual/UI code does, and it gets its numbers through `GdSpace`.

## Engine rules

- **Simulation ticks at 60 Hz** from the server tick (FishNet TimeManager; Godot `physics_ticks_per_second=60`), never
  from `Update`. `ModeBase.ServerTick(dt)` = Godot `server_tick`. Client drawing = `ClientFrame(dt)` (Godot `_process`).
- **Physics**: Unity PhysX (built in). Every Jolt-tuned value is re-tuned by feel later; port the number as-is first and
  mark the line `// TUNE: Jolt value`.
- **Interpolation**: networked rigidbodies use `Rigidbody.interpolation = Interpolate`. In `Update`, `transform` is
  where the body is drawn (Godot `Interp.drawn`); in the tick, `Rigidbody.position` is the physics pose
  (`global_transform`). See CHEATSHEET "Interp".
- **Input**: the new Input System, one `InputActionAsset` (Assets/SmuckoDome/Game/Input/SmuckoDome.inputactions, phase 2)
  with the Godot action names: `move_left/right/up/down` (one Vector2 `move`), `jump`, `grab`, `slap`, `use`, `sprint`,
  `brake`, `rotate`, `reload`, `crouch`, plus camera `look`. Only `Game/Input` reads devices; it produces the
  `InputFrame` the GDScript built in game.gd:620-688. Modes read `InputFrame`, never `Keyboard.current`/`Input`.
- **UI: UI Toolkit** for all screen UI (menus, HUD, pre-match, results card, vote menu, shop, settings, server panel).
  Why: everything is built in code, and Godot's Box/Container layouts map directly onto UI Toolkit's flexbox
  (`HBoxContainer` -> `VisualElement` with `flex-direction: row`); the theme (scripts/ui/theme.gd) becomes one USS file;
  no prefabs or RectTransform anchors to hand-place; it scales cleanly at any resolution. uGUI stays only because FishNet
  depends on it. **World text** (Godot `Label3D`: name tags, boards, LEDs, machine screens) uses **TextMeshPro 3D**
  (`TextMeshPro`, not the canvas version). Unity 6.3 also has world-space UI Toolkit panels: allowed for a machine's
  interactive screen, decided per case by Claude. Owner rules still hold: no new on-screen text lines, information goes
  on machines and tables (diegetic), no floor pads, aim + LEFT CLICK buttons.
- **Levels are built in code** (`Build.*`), as in Godot. One scene: `Assets/SmuckoDome/Scenes/Boot.unity`.
- **Networking** only through `INetFacade` (CHEATSHEET "Networking"). Server-authoritative; clients send input and
  requests; every request is re-checked on the server.
- **No LINQ in hot paths** (anything that runs per tick or per frame, snapshot code, physics callbacks): plain loops.
  LINQ is fine in setup, tests and tools. No allocations per tick in snapshot/HUD code (reuse lists).
- **Assets**: models (.glb), sounds (.ogg) and textures stay where they are in the Godot tree until phase 2 decides the
  import path; never copy them into the repo twice.

## Hard rules

1. No behaviour changes. Port what the GDScript does, bugs included; write `// GODOT-BUG?` and add it to the UNSURE list.
2. Never define or change an interface, a public signature, a message id or a namespace a card did not ask for. Fill bodies.
3. `port/core` never references UnityEngine, UnityEditor, FishNet or Godot (`port/run_checks.sh` fails the build).
4. Game logic is in Godot space; only `GdSpace` converts.
5. Every player-visible string goes through `GdFormat`; every Godot math helper through `GdMath`/`GdVec`.
6. Random draws: the same generator, the same order, the same count as the GDScript.
7. Ordered dictionaries are `GdDict`; ported sorts are `GdSort.Custom`.
8. Never edit `port/golden/` or `port/tests/Harness/`; never loosen a tolerance to pass.
9. Never touch ports 9960-9980 or a process you did not start; Unity test servers take every port from `LAB_PORT` .. +19 (Tests/PlayMode/LabPort.cs; VM default 7850-7869, the PC sets 7800).
10. End every task with the UNSURE list.
