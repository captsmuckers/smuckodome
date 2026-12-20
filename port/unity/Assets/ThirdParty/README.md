# Assets/ThirdParty: licensed art packs (NOT in git)

Everything in this folder except this README is git-ignored. **Paid or licensed packs must never enter the public
repo** (the GitHub repo is public): don't `git add -f` anything here, don't move pack files elsewhere under Assets/,
and don't commit prefabs, materials or textures made from them outside this folder.

The game builds and runs with this folder empty: every model has a fallback (the code-made box, or nothing).

## Layout

    Assets/ThirdParty/
      <PackName>/                     the pack as imported (meshes, textures, materials), untouched
      Resources/Models/<group>/<name>.prefab
                                      one prefab per model the code asks for

The code asks for models by name, e.g. `casino/slot_machine` = `Resources/Models/casino/slot_machine.prefab`
(`Game/World/Models.cs`). Make each one a prefab (or prefab variant) of the pack's model, upright, facing +Z, any
scale and pivot: the code measures its bounds, fits it into the space it is given and sits it on the floor.

## Using a model from code

- `Build.BoxOrModel("group/name", parent, size, pos, color, rot)`: the box as before (collider and all); with the model
  installed the box stops drawing and the model is fitted into it (uniform scale, bottom-centre on the box's floor).
- `Build.Model(parent, "group/name", pos, fit, yaw)`: the model alone (Godot's build.gd `model`), or null; pair it with
  `Build.Collider`.

Nothing loads on a dedicated server or a `-nographics` run, so gameplay and tests never depend on a pack.

## Getting packs onto a machine

Copy the packs in by hand (or from a private store) on each machine that builds a release. Release builds made
without them fall back to boxes. Record what is installed and its licence in `Assets/ThirdParty/PACKS.txt` (also
git-ignored).

## The player avatar (BoZo Modular Characters)

Import any BoZo Modular Characters pack (Everyday is the base) headless, then wire it up:

    Unity -batchmode -nographics -quit -projectPath port/unity -importPackage "<...>/BoZo Modular Characters - Everyday Pack.unitypackage"
    Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.ThirdPartySetup.Run
    git checkout port/unity/Packages port/unity/ProjectSettings   (the import adds shadergraph to the manifest and its
                                                                   AutoIncludeShaders script edits GraphicsSettings)

`ThirdPartySetup.Run` moves `Assets/BoZo_*` here, deletes the pack's Demo, its editor tools and
BoZo_AutoIncludeShaders, and writes `Resources/Models/avatar/base.prefab` (textures baked at 1024) plus
`Resources/Models/avatar/keep/*.mat`, which keep the shaders the pack finds by name in player builds. With the base
installed, every player draws as a BoZo character (Game/Entities/AvatarSkin.cs). `--no-avatar` keeps the Kenney one.

## The casino bartender (Vampire Girl by triangle, Fab)

Import the Unity package headless (it lands in `Assets/triangle_3`, git-ignored too), then wire it up:

    Unity -batchmode -nographics -quit -projectPath port/unity -importPackage "<...>/vampire_girl_122_unity.unitypackage"
    Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.ThirdPartySetup.Run
    git status   (expect no change under Packages/ or ProjectSettings/; revert any)

`ThirdPartySetup.Run` moves `Assets/triangle_3` here, deletes the HDRP scene, volume profile, shader graphs, the
pack's prefabs and the Underwear / Nightwear / AllPartsTogether variants, converts her materials to URP Lit in place
(full-resolution textures; baked helpers in `triangle_3/.../Baked`: MetallicGloss maps, the hair's base+alpha, the
violet iris) and writes `Resources/Models/lilith/base.prefab` (Humanoid). She stands behind EARL'S counter in
Earl's place (Game/Entities/Lilith.cs); without her, Earl's Kenney model is back. Studio pictures to compare with
the store's renders (needs a display, e.g. Xvfb; reverts nothing itself, so `git checkout port/unity/ProjectSettings`
after a graphics editor run):

    Unity -batchmode -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.LilithStudio.Shots -- --out=DIR

### Lilith's animations (Mixamo)

Copy the Mixamo FBX clips she uses into `Assets/ThirdParty/Mixamo/` as `X Bot@<Clip Name>.fbx` (the clip takes the
name after the @; the list is `Lilith.Actions` / `Lilith.Moods` in Game/Entities/Lilith.cs), then run
`ThirdPartySetup.Run`: it imports them as Humanoids (root motion baked, idles looped) and writes
`Resources/Models/lilith/anim.controller`. Without them she has a procedural idle.

## LILITH'S bar (Bar Pub Tavern Kit, Brick Project Studio)

Import the kit headless (it lands in `Assets/Brick Project Studio`, git-ignored too; it also rewrites
`Packages/manifest.json` and `ProjectSettings/ProjectSettings.asset` for its old Built-in project: revert both), then
run `ThirdPartySetup.Run`. It moves the kit here, drops its demo scenes and first-person scripts, converts its
Standard / legacy materials to URP Lit in place (flames to URP particles; emission and the drinks' metallic liquids
toned down for the casino's bloom) and writes `Resources/Models/bar/*.prefab` (ThirdPartySetup.BarKit.cs `BarPieces`;
no colliders, no scripts; the back cabinets carry `slot_k` markers on their shelves). The casino then dresses the bar
from them (App/Casino/CasinoRoom.BarKit.cs) over its own colliding boxes, and the served drinks use the kit's glasses
(PropBody "model"). Without the kit the code-made bar is drawn.

## Lilith serving, talking, and the demo (2026-12-19)

- **Serving** (no pack needed for the rules): every order is a 4-6 s routine (Core `BarRules.ServePlan`; Unity
  `BarTable.Serve.cs`): station, make it, carry it over, slide it. With the Mixamo clips she animates it; without, the
  drink still comes out on time.
- **Talking**: chat at the counter and push-to-talk near it reach her (`BarTalk.cs`). The server runs Core
  `BartenderHost` (`BarBrain.cs` HostBrain) at `--bartender=auto|full|compact|prerender|off` (default auto; off in
  tests and headless runs unless the flag is given). The sidecar is a per-user install (`tools/bartender/install.sh`);
  without it she answers with scripted text. Builds ship `tools/bartender/{manifest.tsv,persona.json,rhubarb_to_arkit.json}`
  in `StreamingAssets/bartender`.
- **Demo** (`--lilith-demo=DIR`, a `--host --mode=lobby` run): plays the pre-rendered set in DIR (`demo.json` + wavs +
  cues). DIR is copied at start into `Assets/ThirdParty/LilithDemo/` (editor) or the build's
  `StreamingAssets/lilith_demo/`; both are git-ignored. Never commit the demo audio.
