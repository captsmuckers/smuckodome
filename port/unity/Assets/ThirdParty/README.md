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
