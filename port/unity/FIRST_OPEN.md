# port/unity: first open

Editor: **Unity 6000.3.30f1** (6.3 LTS) with Linux + Windows Build Support (Mono) and Linux + Windows Dedicated Server.
The repo has no `ProjectSettings/` on purpose: Unity writes it on first open. Open `port/unity` from Unity Hub
(Add project from disk), let it import, then set the following and commit `ProjectSettings/`, `Packages/packages-lock.json`
and every `.meta` file Unity creates (including the ones it writes into `port/core/`: those keep the core package's GUIDs stable).

1. **Packages** resolve from `Packages/manifest.json`: FishNet 4.7.4 by git URL (needs `git` on PATH), the core package
   from `../../core`, Input System, Test Framework, uGUI (TextMeshPro is inside uGUI 2.0). If the editor offers newer
   versions of the Unity packages, take its recommended ones and commit the manifest.
2. **Player > Other Settings**: Active Input Handling = **Input System Package (New)** (Unity restarts). Scripting Backend =
   **Mono** for Windows and Linux. Api Compatibility Level = **.NET Standard 2.1**. Color Space = Linear.
3. **Physics** (Project Settings > Physics): Simulation Mode = **Script** (GameSession steps physics on the 60 Hz tick).
   Time > Fixed Timestep = **0.0166667** (60 Hz, Godot `physics_ticks_per_second=60`). Default Solver Iterations: leave.
4. **Tags and Layers**: add Unity layer 6 `Barrier` (Godot layer 2, player-only walls) and layer 7 `ButtonPick`
   (Godot layer 23), as listed in `Game/World/Build.cs` PhysicsLayers. In the Physics collision matrix, `ButtonPick`
   collides with nothing.
5. **Scenes**: create `Assets/SmuckoDome/Scenes/Boot.unity` with one GameObject holding `AppEntry`, a FishNet
   nothing else (no FishNet components: `Net/NetNode.cs` builds NetworkManager, Tugboat and TimeManager in code at
   60 Hz with PhysicsMode.Disabled); put it first in Build Profiles. Everything else is built in code.
6. **Build Profiles**: Windows, Linux, Windows Server, Linux Server (Dedicated Server). Product name "SmuckoDome".
   Builds go to `port/unity/Builds/` (git-ignored) through `SmuckoDome.Editor.BuildScripts`.
7. **Graphics**: URP (the 6.3 default template pipeline). Art stays as-is during the port (owner: port first, art after).
8. Check the console: the `csc.rsp` files next to each asmdef turn nullable annotations on. If you see CS8632 warnings
   ("nullable annotations ... outside a #nullable context"), the per-assembly csc.rsp was not picked up: tell Claude
   (the fallback is `#nullable enable` at the top of each file).

FishNet licence (LICENSE.md at tag 4.7.4): free, royalty-free use for games made with it, including commercial ones;
the only exclusion is building a competing networking product from it. We reference it by git URL and never copy
its source into this repo, so the public repo redistributes nothing of FishNet's.
