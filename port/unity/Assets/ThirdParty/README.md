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

### A fresh worktree, or "BUILD ... refused"

A client build is refused when this folder was made by older setup code than the branch has (`Editor/SetupCheck.cs`: it compares
`setup_stamp.txt` with the `ThirdPartySetup*.cs` sources). After a merge that touches one of those files, once per worktree:

    Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.ThirdPartySetup.Run

It copies in what's new from the downloads folder and the Asset Store cache, makes the prefabs again and writes the stamp (some five
minutes when the packs are there already). Then build. The mode is `-nographics`: no display needed.

A new worktree starts with this folder empty but for this README. Quicker than importing everything: copy the folder from a worktree on
the same machine that has it (`cp -r --reflink=auto OTHER/port/unity/Assets/ThirdParty/. port/unity/Assets/ThirdParty/`, with no Unity
open on either), and its `port/unity/Library/` too if that worktree is on a near commit, then run the line above. Afterwards
`git status` must show nothing under `Packages/` or `ProjectSettings/`.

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

`ThirdPartySetup.Run` copies her catwalk set in by itself from the downloads folder's `mixamo/` (`SMUCKO_PC_RUN`;
`ThirdPartySetup.MixamoFetch`): Catwalk Walk Forward, Catwalk Walk Stop, Catwalk Walk Start Backwards 180L / 180R, Catwalk
Idle, Female Start Walking (and any of the older clips found loose there). Her walk clips keep their root motion as a
curve (`MixamoRootMotion`): she moves by it on the start and stop clips and at the loop's measured stride while cruising
(Game/Entities/Lilith.Walk.cs), so her feet don't slide. `LilithStudio.MeasureWalk` prints each walk clip's root motion at
her size (the numbers in Core `BarRules`: loop 1.016 m/s, start 1.79 m in 1.867 s, stop 0.892 m in 1.933 s, played at
`WalkPace` 0.85). The 180 turn-around starts are imported but unused (her walks always start from a ~90 degree stance).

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

- **Serving** (no pack needed for the rules; 2026-12-20 no time target): every order is the whole routine at her slow
  pace (Core `BarRules.WalkTime` / `ServePlan`; Unity `BarTable.Serve.cs`): station, make it, carry it over, slide it,
  linger, walk home, all on the server's clock. Her walks follow paths inside the aisle behind the counter
  (`BarTable.PathBetween`; the lab `BarAisleClearance` checks them against the bar's colliders, and a run with
  `--lilith-clearance` logs the worst clearance to the kit's meshes). With the Mixamo clips she animates it and holds the
  real thing (the drink's kit glass, the bottle she pours from); without, the drink still comes out on time.
- **Ordering** (2026-12-20): no drink buttons. Players order by talking to her (chat at the counter, push-to-talk near it);
  the server takes the drink from her brain's action call or the player's words (Core `BarMenu`). The drinks and prices are
  chalked on the board on the back wall.
- **Talking**: chat at the counter and push-to-talk near it reach her (`BarTalk.cs`). The server runs Core
  `BartenderHost` (`BarBrain.cs` HostBrain) at `--bartender=auto|full|compact|prerender|off` (default auto; off in
  tests and headless runs unless the flag is given). The sidecar is a per-user install (`tools/bartender/install.sh`);
  without it she answers with scripted text. Builds ship `tools/bartender/{manifest.tsv,persona.json,rhubarb_to_arkit.json}`
  in `StreamingAssets/bartender`.
- **Demo** (`--lilith-demo=DIR`, a `--host --mode=lobby` run): plays the pre-rendered set in DIR (`demo.json` + wavs +
  cues). The HUD is hidden in it (`--lilith-demo-hud` keeps it); it runs as long as her serving needs (~2 minutes). DIR is copied at start into `Assets/ThirdParty/LilithDemo/` (editor) or the build's
  `StreamingAssets/lilith_demo/`; both are git-ignored. Never commit the demo audio.

## Import pass 1 (2026-12-19): props for LILITH'S, the casino tables, the kart

`ThirdPartySetup.Run` now starts by copying the sources in itself (`ThirdPartySetup.Fetch.cs`), so a fresh machine needs
no editor import dialogs and nothing outside this folder changes:

- from the downloads folder (`SMUCKO_PC_RUN`, default `~/Projects/smuckodome-shots/pc_run`, its `assets/` and `assets2/`):
  the Sketchfab / Poly Haven zips unpacked as they are into `Sketchfab/<name>/` and `PolyHaven/dartboard/` (glTF,
  imported by glTFast);
- from the Asset Store cache (`SMUCKO_ASSET_STORE`, default the editor's own, e.g. `~/.local/share/unity3d/Asset Store-5.x`)
  and the downloads folder's `.unitypackage` files: only the listed files are read straight out of the package (models,
  materials, textures, prefabs, with their .meta), into `KartingMicrogame/` and `DinerInterior/`. No scripts, scenes or
  project settings, so Packages/ and ProjectSettings/ stay as they are (still check `git status`).

A source already copied (its folder exists) or not on the machine is skipped. Then `ThirdPartySetup.Props.cs` writes:

| Model | From | Used by |
|---|---|---|
| `bar/jukebox` | 1950s Diner Interior (Atlas Kits, Fab): the "Starlane" jukebox, converted to URP Lit | THE LOUNGE's jukebox (its NEXT SONG button and play zone as before) |
| `bar/pool_table`, `bar/pool_lamp` | "Pool Table Traditional" by fizyman (Sketchfab, CC BY 4.0): the table with its balls and cues; its lamp on its own. Opaque URP Lit (the source is alpha-blended with transmission) | LILITH'S pool corner, south of the bar (CasinoRoom.Billiards.cs; set dressing; its collider is made on every peer) |
| `bar/dartboard` | Poly Haven "Dartboard" (CC0) | the east wall by the pool table; the Rec Room's west wall (in place of the code-made rings) |
| `casino/blackjack_table` | "Blackjack Table" by Ravi Jangid (Sketchfab, CC BY 4.0) | Grandma's table, stretched to the consoles' arc (BlackjackTable.TableFit) |
| `casino/roulette_table` | "Roulette Table" by Notto (Sketchfab, CC BY 4.0): the body only (its 37-number layout and wheel don't match the game's 19-pocket roulette), brass and dark wood in URP Lit | the betting table's body under the game's own felt and squares |
| `car/gokart` | Unity's Karting Microgame (Asset Store): the classic kart's body and wheels | every kart in Kart (the kart data's `"model"`; VehicleBody.UseModel) |

Vehicle model conventions (Game/Entities/VehicleLook.cs): renderers named `tint*` take the vehicle's colour, children
`wheel_fl / fr / rl / rr` (pivots at the wheel centres) roll and the front ones steer, a child `seat` marks where a
seated rider's centre is drawn. Generated materials go to `Generated/`. Without any of these the game draws its old
shapes (the pool table: a plain code-made table, no dartboard by it). The CC BY credits ship with the code
(`SmuckoDome/Resources/Credits/models_thirdparty.txt`, on the Credits page under MODELS (CC BY)).

Contact sheet of the props (needs a display, e.g. Xvfb): `LilithStudio.BarSheet -- --out=DIR --group=bar|casino|car`.

## Import pass 2 (2026-12-20): Deadline's zombies, Sentai's mech, the effects, paint splats

`ThirdPartySetup.Run` copies these in too (`ThirdPartySetup.Fetch.cs`; same rules: only the listed files, no runtime
scripts, nothing outside this folder), then `ThirdPartySetup.Pass2.cs` makes the prefabs. On a fresh machine run it
**twice**: Cartoon FX's shaders (`.cfxrshader`) are made by its own editor-only importer, which compiles on the first run
and imports them on the next editor start.

| Source | Folder | Made | Used by |
|---|---|---|---|
| FREE Shirtless Zombie (Studio New Punch, Asset Store) | `ShirtlessZombie/` (its URP materials) | `Models/deadline/zombie_0..2` (Humanoid; as it comes, pale, dark: `Generated/zombie_*`) | every Deadline coworker (Modes/Deadline/ZedLook.cs; the CEO is always zombie_0) |
| Mixamo zombie clips + Scary Zombie Pack (`pc_run/zombie-mixamo/`), Zombie Monster Animations FREE (Kevin Iglesias, Asset Store) | `ZombieMixamo/`, `KevinIglesiasZombie/` | `Models/deadline/zombie.controller`: states idle0.., walk0.., run0.., attack0.., tear0.., bite0.., hit0, death0.., crawl0.., rise0.., scream0 (`ThirdPartySetup.ZedClips`) | ZedLook picks by the crowd state; deaths play where they fall |
| Giant Mech Pilot (SKULLVERTEX, Asset Store): Mech.fbx, its material and textures | `GiantMech/` | `Models/sentai/mech` (Generic rig, its idle pose baked, 11.5 m, URP Lit) | DAI-YARDOH (Modes/Sentai/Look/MechSkin.cs: its bones follow the code robot's limbs) |
| Cartoon FX Remaster Free (Jean Moreno): its shaders, graphics, meshes, editor importer, prefabs | `CartoonFX/` | `Models/fx/*` (`ThirdPartySetup.FxSources`) | Game/World/FxTable.cs (the one event -> effect table) |
| Magic Effects FREE (Hovl Studio): materials (converted to URP Particles/Unlit in place), models, prefabs, textures | `HovlMagic/` | `Models/fx/magic_*`, `smoke_puff`, `sparks`, `dust_ground` | FxTable: Lunch Wars, Tower Wars, Siege |
| Free Surface Decals (`pc_run/assets2/freesurfacedecals5pack.unitypackage`, Fab): the paint splatter | `SurfaceDecals/` | `Models/decal/paint_splat` (a face-up quad; the albedo whitened in `Generated/paint_splat_white.png`, the game tints it) | Paintball's splats on walls and floors |

Left out on purpose: the Stylized Zombie Low Poly (ArtStore3D) reads as a cartoon kid (cap, shorts, big head) and Kevin
Iglesias' model is a grey mannequin (their clips are used); Cartoon FX's runtime scripts, its upgrade check and its text
effects (no screen text); the decal pack's editor script (it rebinds materials on every import).

**FxTable** (Game/World/FxTable.cs): rows "mode:event" then "event" -> an effect prefab and its scale. The events: every
`Game.Fx(kind)` (GameSession.Fx: poof, boom, splash, splat, steam, fire, impacts..., now networked as game.gd did); Deadline's
blood on a zombie hit, its explosions and smoke; Sentai's booms, sparks, dust and hits; Paintball's landing burst (team
colour); Lunch Wars' shot hits and spell zones; Tower Wars' shot landings and pest pops; Kart's poofs (cartoon). `Play`
returns false when the row's pack isn't installed and the caller draws its old look (or nothing, as before). At most 48 run
at once.

## Map pass 1 (2026-12-20): Paintball's five maps and Deadline

`ThirdPartySetup.Run` copies these in too (`ThirdPartySetup.MapsPb.cs` `MapPackages`, fetched by `Fetch`; only the listed
folders: no scenes, lighting data, demo scripts or project settings), converts their Built-in materials to URP Lit in place
(the Industrial Set's Legacy Bumped Specular ones get the metallic workflow, smoothness from the albedo's alpha, at most 0.3:
grimy, not shiny) and makes the tiling surfaces and the pieces:

| Source (Asset Store cache) | Folder | Made |
|---|---|---|
| RPG/FPS Game Assets Industrial Set v2.0 (Dmitrii Kutsenko) | `IndustrialSet/` | `Models/kit/*`: container (+ open), concrete fence / panel / low fence, jersey barrier, dumpster, barrels and drums, pallets, bags on a pallet, wooden crates, generator, electric boxes, AC unit, oil tank, pipe, hangars, shed. `Models/surface/`: grass, asphalt, road, concrete (3), chainlink |
| Sci-Fi Construction Kit Modular (Sickhead Games) | `SciFiWarehouse/` | `Models/lab/*`: shelving racks, crates, barrel, loaded pallets, cart, extinguisher, bin, security cam, wall / hanging lights, exit sign, fuse boxes, duct, pipes, pillar, walls, floor tile, catwalk. `Models/surface/`: floor_tile, grating, ceiling_tiles |
| Low Poly Vehicle Series 1 Police (CASTLE BRAVO) | `PoliceVehicles/` | `Models/kit/police_*` (patrol car, interceptor, command car, motorcycle, barricade, crowd fences), `kit/cone` |
| Free Pack - Weapon Crate (PolyOne Studio) | `WeaponCrate/` | `Models/kit/weapon_crate*` (made, not placed yet) |
| Military FREE (ithappy) | `MilitaryFree/` | `Models/kit/*`: sandbag walls and bags (barrier_*, sandbags*), tyres, crates, watchtower, tent, target, hedgehog, hummer |

How the levels use them (`Game/World/Dress.cs`; every call is a no-op without the pack, so the old boxes draw):

- `Dress.Skin(box, "surface")`: the box keeps its shape and draws a pack surface laid in metres (its own UV-in-metres cube mesh;
  cylinders get their texture scaled).
- `Dress.Fit(box, "kit/x")` / `FitAligned`: the box stops drawing (`forceRenderingOff`, so a Deadline door's `SetClosed` can't
  bring it back) and the piece is stretched into it, so the collider's silhouette (sightlines, cover height) is the piece's.
- `Dress.Tile(box, "kit/x", seg)`: a row of pieces along the box's long side (fences, container decks, racks).
- Paintball (`Modes/Paintball/Maps/PbKit.cs` `KitOf`): the Godot (Kenney) names the maps ask for map to kit pieces, fitted to
  the same colliders (cars -> the police cars over the car boxes, the van -> a container, trash cans -> bins, benches -> jersey
  barriers, barrels / cones / tyres, the paint bucket -> a drum under the team lid). Heckler decks are container rows, fences
  concrete panels, hedges a sandbag wall (grass maps) or a jersey barrier (the others) through PropBody's `model_stretch`.
- Deadline (`Modes/Deadline/FloorBuild.cs`, `FloorBuild.Dress.cs`): lab tiles / worn concrete floors, concrete walls, the
  cubicle islands as loaded pallets, the vault's racks, server cabinets, the AUGMENTOR as a generator, the reception desk as a
  checkpoint of jersey barriers, the BLACK BUDGET box as a lab crate; wall fittings along the inside walls (kept 2.2 m from every
  button, wall-buy, perk, trap panel and window); outside, visual only: the lot and roads, a police cordon on the east road,
  containers, dumpsters, a hangar, an oil tank and a concrete fence round it all.

Not covered by any installed pack (they keep their old look): trees, bushes and lilies, the neighbours (Paintball); office
furniture (desks, chairs, monitors: Deadline's loose props), wood planks (decks, treehouse, framed walls), port-a-potties,
playground pieces, civilian cars (the police set stands in), inflatable paintball bunkers.

## Map pass 2 (2026-12-20, made on the gaming PC): Kart's tracks and Sentai's city

`ThirdPartySetup.Run` copies four free kits in (`ThirdPartySetup.MapsKart.cs` `KartMapPackages`, fetched with map pass 1's
`MapPackages` by `Fetch`; models, materials, textures, prefabs and the
packs' own shader graphs only), then `ThirdPartySetup.MapsKart.cs` makes the prefabs (look C, cartoony; no Kenney, no
Quaternius). It also marks two keywords in Idyllic's Vegetation graph Predefined (it re-declares URP's
`_MAIN_LIGHT_SHADOWS` / `_CASCADE`, which otherwise fails every build with two shader errors).

| Source | Folder | Made | Used by |
|---|---|---|---|
| Cartoon City FREE (ithappy, Asset Store) | `CartoonCity/` | `kart/bld/*` (eco blocks, twisted tower, their night-light versions), `kart/car/*` (cars with their wheels), bushes, bins; `sentai/bld/*`, `sentai/car_*`, `sentai/fountain` | Kart's shops, the neon city's towers (lit windows), parked and crossing cars; DAI-YARDOH's city |
| ANIMA PROXIMA Low Poly Racing Track Starter Pack (Asset Store) | `AnimaRacing/` | `kart/toycar/gate-finish`, `kart/bld/grandstand`, the beach-town shop, hotels and towers, `kart/suburban/building-type-*` (the houses), street lamp, skyline clusters | the start gate and grandstands, the houses along the streets, shops |
| RPG Tiny Fantasy Forest PBR (Dungeon Mason, Asset Store) | `TinyForest/` | `kart/rock/*` (mountains, cliffs), `kart/suburban/tree-large`, `kart/haunted/stump` | rocks |
| Idyllic Fantasy Nature (Edenity, Asset Store) | `IdyllicNature/` | `kart/nature/*` (broadleaf trees, firs, bushes, flowers, lilies, boulders), `kart/haunted/nature/*` (purple and red willows), `sentai/tree*` | every track's trees and shrubs; Ghoul Manor's willows; Mount Kaboom's boulders; Star Station's asteroid ring; Sentai's parks |

How the game finds them: a Kart track asks for its old model names (`nature/tree_oak`, `suburban/building-type-a`,
`car/sedan`, `toycar/gate-finish`...); `TrackView.Model` looks for `kart/<theme>/<name>`, then `kart/<name>`, then the
name itself, so other modes asking for the same names (Paintball, Lunch Wars) are unchanged. Box buildings
(`KitView.Shop` / `BuildingBlock`, the neon towers, Sentai's city) take the installed kit building whose shape is
closest to the box (`Models.BestFit`, chosen by place so every peer agrees) and stretch it in
(`Build.BoxOrModel(..., stretch: true)`). Every collider is the game's own box or cylinder, as before; every random draw
is kept. Without the kits everything draws as before.

## Rokoko mocap: her sultry idles, the player's seated idles (2026-12-20)

`ThirdPartySetup.Run` (Fetch) takes only the listed takes out of the downloads folder's `Rokoko_Free_Mocap_FBX_263.zip`
(Rokoko Studio's free mocap, git-ignored like Mixamo; `ThirdPartySetup.RokokoFetch`) into `Rokoko/Rokoko@<name>.fbx`.
The clip setup (`ThirdPartySetup.Mixamo.cs`, `RokokoClips`) trims each long take to a loop chosen with
`LilithKnee.Loops` (the window whose end pose meets its start, calm hands), its root's walk and turn locked (she stays on
her spot facing her way; the hips keep their sway):

| Take | Loop (s) | Used by |
|---|---|---|
| GentleSwayingDancing | 1.2-9.2 | her neutral / happy idles (a slow hip-led sway) |
| Flirty | 4.6-13.4 | her happy idles and talk gestures |
| HeadTilts | 11.6-19.8 | her neutral / bored idles |
| LookingTouchingMirrorReflection | 7.8-16.4 | her bored / annoyed idles (a look at herself, a touch of her hair) |
| Leaning_Idle01 | 5.6-17.6 | fetched, not used: a wall lean (one foot up the wall), nothing to lean on at her post |
| Sitting_Idle01 / 02 | 8.6-16.6 / 6.0-14.0 | `Resources/Models/avatar/sit.controller`: the player's seated idle (AvatarSkin) |

Her controller (`lilith/anim.controller`) gets every Mixamo and Rokoko clip but the Sitting ones. Without the zip nothing
changes: her idle sets skip clips that aren't installed, and a seated player keeps the copied Kenney pose.

## Bartender clips and props (2026-12-20): ActorCore, The Mighty Cat, GVOZDY's rag, the Boston shaker

**Licences:** ActorCore motions, The Mighty Cat's Bartender Animation Pack (bought), GVOZDY's Rag and BethlehemAssets'
Boston Shaker are like the Asset Store and Mixamo content: they may ship inside the built game, never as raw files. So
they live only here (git-ignored), copied in by `ThirdPartySetup.Fetch` (no scripts, scenes, prefabs we don't use, nor
any package's `Packages/manifest.json`):

| Source | Folder | Taken | Used by |
|---|---|---|---|
| ActorCore (the downloads folder's `Transfer-Animations/*.zip`) | `ActorCore/` | `ActorCore@BarChatLean.fbx`, `ActorCore@TalkFem.fbx` (their longest take: each file starts with a one-frame T-pose take) | her chat lean (hands IK'd on the counter) and her talk mix |
| Bartender Animation Pack (The Mighty Cat) | `MightyCat/` | the `AS_Bartender_*.FBX` takes (no MightyCat_Queen, scripts, prefabs, Special_Pistol) | pours, the rag chores, the counter idle and leans, approve / no, the shaker flair |
| Rag (GVOZDY) | `Rag/` | Geometry, Materials, Prefabs, Textures | `bar/rag` (the red one darkened toward the bar's blood red, URP Lit): in her hand for wiping, drying and polishing; it lies on the counter by the wipe point between chores |
| Boston Shaker (BethlehemAssets) | `BostonShaker/` | Meshes, Prefabs, its three finish materials | `bar/shaker` (assembled, polished steel: it catches the amber lights; brass disappears into them), `bar/shaker_nested` |
| Human Dance Animations FREE (Kevin Iglesias) | `KevinIglesiasHuman/` | `HumanF@Idle01.fbx` only | her neutral idles (as `HumanF_Idle01`) |

Clips are named without the pack's prefix (`Serve_Pour_Drink_01`...); their root's walk and turn are locked (in place),
idles and leans loop (`ThirdPartySetup.BarLoops`). Picked by the studio audits (LilithKnee: knees, motion): see the
bartender_clips delivery notes. Without these packs she plays the Mixamo set as before.

## Kart ground pass (2026-12-20, made on the gaming PC): the tracks' floors and atmosphere

Asset Store packs: they may ship inside the built game, never as raw files, so they live only here (git-ignored),
copied in by `ThirdPartySetup.Fetch` (`KartMapPackages`: models, materials, textures, prefabs, the packs' own shaders;
no scenes, demo scripts, terrain samples, lightmaps, HDRP or render-pipeline sub-packages, nor any `Packages/manifest.json`)
and made into pieces by `ThirdPartySetup.KartGround` (ThirdPartySetup.MapsKart.Ground.cs):

| Source | Folder | Taken | Used by |
|---|---|---|---|
| Idyllic Fantasy Nature (already in) | `IdyllicNature/` | its ground textures, grass, flowers, meadows, stones, plants, cliffs, boulders | `surface/kart_grass`, `kart_grass_worn`, `kart_dirt`, `kart_moon`; the made `kart_verge`, `kart_worn`; `kart/scatter/*`; the basalt `kart/volcano/cliff_*`, `boulder_*` |
| RekindledFX Lava (RekindledFX) | `RekindledLava/` | `Shaders/LavaFlow.shader` (hand-written URP), `Materials/Lava.mat` (no ember script) | `surface/kart_lava`: Mount Kaboom's pools and channel, flowing in world space |
| Stylized Lava materials (Rob luo) | `StylizedLava/` | Lava01, 04, 05: base colour, normal, emission | `surface/kart_lava_rock` (black rock, glowing cracks); the made `kart_crust` (cooled crust) |
| Free Lava Shader (AYproduct) | `FreeLavaShader/` | its Magma graph and textures | fetched, not used yet |
| Free Pack - Rocks Stylized (PolyOne Studio) | `PolyOneRocks/` | Model, Prefabs, Texture, its material | `kart/volcano/rock_*` (darkened) |
| Inferno World Free (ithappy) | `InfernoWorld/` | Prefabs (buildings, decorations, mountains, props, rocks, statues), Meshes, Materials, Textures, its Lava graph | Mount Kaboom's ruins: columns, the tower, the knight, braziers, the mountains round the valley |
| Halloween Pack Cemetery Snap (Mumifier Studio) | `HalloweenCemetery/` | FBX, Materials, Prefabs, Texture | Ghoul Manor: gravestones, crosses, the crypt, fence and gate, street lamps, spooky trees, pumpkins, candles, toadstools |
| Stylized Halloween Asset Pack (WillowBoxArt) | `WillowHalloween/` | Meshes, Models, Prefabs, Textures, its atlas material (Standard -> URP Lit) | Ghoul Manor's spectators (skeleton, mummy, witch, zombie, ghosts, cat) and the cauldron |
| Fantasy landscape (Pxltiger) | `FantasyTown/` | the Town's Tavern, House1-3, Wall_tower1-2 prefabs, FBXs, Materials, Textures (Standard -> URP Lit) | `kart/haunted/manor`: the tavern darkened toward violet, stretched into the manor's box; its wall tower |
| Free Demo of Low Poly Space Alien Worlds (Draftpunk Studios) | `SpaceAlienWorlds/` | Space Forest prefabs, models, texture | Star Station: rocks, crystals, plants, trees, mountains, the planet, the antenna |
| RTS Sci-Fi Game Assets v1 (Dmitrii Kutsenko) | `RtsScifi/` | Structures and Turrets (prefabs, FBX, textures; Standard -> URP Lit; no sounds) | Star Station's structures and turret |
| Star Sparrow Modular Spaceship (Ebal Studios) | `StarSparrow/` | Materials, Meshes, the example and module prefabs, its URP colorize shader graph, Textures (no Legacy folder) | ships parked by the hangar and flying circuits overhead |
| City Traffic Lights Pack FREE (Tarbo Studios) | `TarboTrafficLights/` | the black signal heads (meshes, prefabs, texture, its material: Standard -> URP Lit) | `kart/start/signal`: the start lights on every track's gate (TrackView.Start.cs lays its own glowing lenses over them; without it, plain black heads) |
| Hovl Magic, Cartoon FX (already in) | `HovlMagic/` | the smoke and sparks loops (recoloured, looping) | `kart/fx/crater_smoke`, `steam`, `mist`, `embers` |

Fetched for this pass but not used (available for later): Terrain Asset Pack Terrain Sample (realistic, not look C),
Stylize Free Props Trees (Erbeilo3D), Pro Nature Biome Starter Pack, Cracked stone filled with lava, Stylized Lava PBR
Texture (318 MB), 3D Scifi Kit Starter Kit (834 MB), Stylized City Asset Pack (Marpa), Free Halloween Pumpkin Props, Dark
Fantasy Kit Lite, Modular House Pack 1: they stay in the store cache, nothing of them is copied here.

Without these, every track draws exactly as before (Neon City's wet road, glowing lines, grid and chevrons are made in
code and draw either way). Every collider and every game random draw is unchanged: the dressing is visual only, with its
own seeded System.Random.

## Kart: SMUCKODOME SPEEDWAY (2026-12-21)

Track "court" is a grand prix circuit made in code (`Modes/Kart/Tracks/SpeedwayView*.cs`: road, kerbs, stands and their crowd, pits,
paddock, boards, tyre walls, hills, balloons). From the packs above it only takes pieces they already make: the broadleaf trees and firs
(`kart/nature/*`), the skyline clusters, the vans in the paddock (`kart/car/delivery`, `truck`), the spare karts in the garages
(`car/gokart`), the cones (`kit/cone`) and the start gate with its signals. Without the packs the trees and vans are plain shapes and
the skyline and spare karts are left out; every collider is the same.

## LILITH'S lounge (2026-12-20): her own gothic room off the casino

`ThirdPartySetup.Run` copies the seventh haul's gothic packs in (`ThirdPartySetup.Lounge.cs` `LoungePackages`, fetched by
`Fetch`: only models, materials, textures, prefabs and the flame shaders; no scenes, demo scripts, the packs' nested pipeline
`.unitypackage`s, nor any `Packages/manifest.json`), converts their Built-in materials to URP Lit in place, and makes
`Resources/Models/lounge/*` and the lounge's surfaces `Resources/Models/surface/lounge_*.mat`:

| Source (Asset Store cache) | Folder | Made |
|---|---|---|
| Elegant Interior Decor (Pegasus Studios; URP) | `ElegantDecor/` (its own `Resources/` folder lands here, outside any Resources path) | `lounge/chandelier`, `sconce`, `candle_stand`, `pillar_lamp`, `royal_table`, `wine_bottle`, `wine_glass`, `vase`, `door`, `painting` (the frame; our own portraits go in it: `SmuckoDome/Resources/Lounge`, `tools/lounge_art/make_paintings.py`), `painting_rose`. The pack's five portraits are not fetched, and the setup deletes them where they are: they look like photographs of people |
| Free Vintage Victorian Wallpaper Pack (Nowe; URP) | `VictorianWallpaper/` | surfaces `lounge_wallpaper` (red-gold), `lounge_wallpaper_dark` (dark green), `lounge_floor` (dark wood), `lounge_baseboard` |
| Animated Candles & Lanterns (PolyKebap; URP, its flame shader; no FaceCamera script) | `PolyKebapCandles/` | `lounge/candle_red`, `candle_black`, `candle_short`, `tealight`, `candelabra` (silver set), `candelabra_b`, `candle_set`, `lantern` |
| Candle Flame Shader (Neko Legends; its URP flame shader; the wax / skull / holders' own shaders aren't in the pack: URP Lit from their textures) | `NekoCandle/` | `lounge/skull_candle` (her counter), `lounge/candelabra3` (gold three-arm) |
| Old Classical Chair (SimViz; Unity 5 Standard -> URP Lit) | `OldClassicalChair/` | `lounge/armchair` (the red velvet armchairs), `lounge/stool` (made, not used: it's a low footstool) |
| Bedroom Set - Interior (Geniuscrate): the curtains only | `BedroomCurtains/` | `lounge/drape` (curtain A, dyed blood-red velvet: `Generated/lounge_velvet_*.mat`) |
| Cheval Mirror (AK Studio Art; Standard -> URP Lit; not its nested URP/HDRP packages) | `ChevalMirror/` | `lounge/cheval` (old glass in a corner) |
| Antique Vanity Desk Set (Pixelwhat; Standard -> URP Lit) | `VanityDesk/` | `lounge/vanity` |

Checked and left out: **Magic Mirror Lite** (Digital Ruby) is Built-in only (`OnWillRenderObject` + `Camera.Render`, CG surface
shaders), so the mirror is our own (`Game/World/PlanarMirror.cs` + `Shaders/Mirror.shader`, in the repo: no pack needed);
**Flooded Grounds**' church pieces are exterior building modules (the arches and columns are code-made stone instead).

How the game uses them (`App/Casino/CasinoRoom.Lounge.cs`, `CasinoRoom.Decor.cs` BuildBar, `LoungeTable.cs`; every call falls
back to shapes): THE LOUNGE east of the main room (room x 15.4-25, z -5..9, a 5 m ceiling) through a doorway in the main room's
east wall (EARL'S old spot is open casino floor now): stone pilasters and a pointed arch, the drapes, the LILITH'S neon over it.
Wallpaper over dark wainscot, the dark floor with a blood-red runner, the chandelier and eight sconces, paintings, candles on the
counter (the skull candle by her spot), the snug's booth, three velvet armchairs round the royal table, the Cheval mirror and the
vanity in the corners, the pool table and dartboard, the humidor, a drink ledge, the lounge's own jukebox (the Starlane, facing in).
The bar (Bar Pub Tavern Kit as before for the back bar, taps, glass rack, glassware, register, chalk board) sits in an alcove on
the east wall: a smaller black-topped counter (5 stools), three gothic bays behind her, the side bays backlit bottle walls (red
and amber), the middle one the mirror: `PlanarMirror` renders the room from the reflected eye at 512 px wide, only while the
local viewer is in the lounge (or a pinned `--shot-cam` is), with a culling mask without layer 21, where her body (or Earl's)
is put: the vampire has no reflection, but what she holds floats in the glass.

## Kart's weapons (2026-12-21): the hooks' items

`ThirdPartySetup.Fetch` also takes a few meshes and palettes out of five packs in the Asset Store cache
(`ThirdPartySetup.KartItems.cs` `KartItemPackages`: no prefabs, scenes or scripts), and `KartItems` (or the menu's "Make the Kart
weapons") writes one prefab per item, barrel to +Z, at `Resources/Models/kart/item/<id>`. The guns are thin and near-black, so each
gets one material from a lifted, stronger-colored copy of its palette (`Generated/kart_*.png` / `.mat`), a little of it glowing:

| Source (Asset Store cache) | Folder | Made |
|---|---|---|
| Low Poly Weapons VOL1 (Simon Mercuzot) | `LowPolyWeaponsVol1/` | `kart/item/shotgun` (Benelli M4: BAD MANNERS, and the gun on every red hook), `uzis` (Uzi: DRIVE-BY), `rpg` (RPG-7: BLUNT MESSAGE) |
| Low Poly Weapon Series V 1 (CASTLE BRAVO) | `WeaponSeriesV/` | `kart/item/mines` (Land Mine A: WATCH YOUR STEP) |
| Low Poly Character Series 1 SWAT (CASTLE BRAVO) | `SwatSeries1/` | `kart/item/shield` (Ballistic Shield A: NOT TODAY) |
| Karting Microgame (Unity) | `KartingRocket/` | `kart/item/strapon` (its rocket: STRAP-ON ROCKET) |
| Military FREE (ithappy; already in) | `MilitaryFree/` | `kart/item/minigun` (Machine_gun_004: MEAT GRINDER), `gunship` (Helicopter_001: TOP DOG TAX), `tank` (Tank_006: BIGGER PROBLEM), `truck` (Hummer_003: the arms truck) |
| Police Vehicle Series 1 (CASTLE BRAVO; already in) | `PoliceVehicles/` | `kart/item/police` (Patrol Car A: SNITCH) |
| Low Poly Weapons VOL1, once more | `LowPolyWeaponsVol1b/` | `kart/item/smoke` (the smoke grenade: SMOKE SHOW) |
| Weapons FREE (ithappy) | `WeaponsFree/` | `kart/item/revolver` (pistol_001: STICK-UP) |

How the game uses them: `Modes/Kart/Items/KartWeaponArt.cs` sizes them (far oversize) and has a code-made stand-in for each; the
rails, chains, lamps, drums, gas bottles, molotov, speaker, the flying rocket, Clingy's missile, the
flamethrower, the safe, the sticky bomb, oil and fire are always code-made. The Fantasy
Armory's chains, the factory's crane and gas bottle and the industrial drum were looked at and left out: the code-made ones take a
track's colors (`KartRailTheme`) and match the cartoony karts. Effects: Cartoon FX's sparks and fire (`kart:sparks`, `kart:fire`).

## THE YARD (2026-12-23): the back lot of a roadhouse

Each area has its own setup file: `ThirdPartySetup.YardLot / .YardGarage / .YardToys / .YardGames.cs` (its packages, its pieces
`yard/<name>`); `ThirdPartySetup.Yard.cs` calls them and has what everybody may use:

| Source | Folder | Made |
|---|---|---|
| Poly Haven models (CC0; `tools/yard_models.sh` puts them, glTF with 1k textures, into the downloads folder's `assets3/`) | `PolyHaven/<id>/` | `yard/barrel_stove`, `fire_pit`, `plastic_chair`, `folding_chair`, `table`, `picnic_table`, `bench`, `sofa`, `metal_stool`, `boombox`, `beer_crate_a / _b`, `can`, `spray_can`, `trashbag`, `trash_can`, `trash_can_rust`, `cardboard_box`, `propane`, `generator`, `tool_chest`, `tool_cart`, `hand_truck`, `tyre`, `wheelchair`, `wine_barrel`, `barrel_old`, `chalkboard`, `mirror`, `wall_lamp`, `lamp_industrial`, `lamp_caged`, `security_light` |
| Idyllic Fantasy Nature (already in) | `IdyllicNature/` | `yard/tree_a..d`, `bush_a / _b`, `weeds_a..c`: copies with dusty, dark leaves (the pack's leaves shine bright green in any light) |
| Office Pack - Free (nappin) | `OfficePack/` | `yard/office_chair` |
| Karting Microgame (already in) | `KartingMicrogame/` | `yard/kart`: `car/gokart` with a third of its triangles (`MeshLighter`), for the four in the garage |

Scanned models are heavy (3,000 to 40,000 triangles): `FarMeshes` gives each mesh its own coarser versions (Unity's Mesh LOD), and
they are sized for things you walk up to, not for rows of fifty. Looked at in the yard's evening light and left out: Poly Haven's
chain-link fence (too heavy; `surface/chainlink` does it), fire escape, buoy, electricity poles, street lamp (Victorian); the Apartment
Kit's bathtub (a corner shower). Sketchfab needs an account, so its models are not fetched.

The other vehicles are code-made (`App/Yard/YardVehicles.cs`) until a model of their name is there: `yard/mower`, `yard/cart`, `yard/chair`,
`yard/bathtub`, `yard/hottub`. Such a model stands on the ground facing +Z, is stretched into the vehicle's box, and has the children
`wheel_fl / fr / rl / rr` and `seat` (see above).

How the lot uses the packs: `App/Yard/YardLot.cs` (walls, containers, tin halls, roadhouse, trees, bulbs) and `YardLook.cs` (the evening).
Without them the yard draws its plain shapes, in the same evening light.

## The casino floor (2026-12-23)

`ThirdPartySetup.Run` copies two owned packs in from the Asset Store cache (`ThirdPartySetup.Casino.cs` `CasinoPackages`: models,
materials, textures and prefabs; no scripts, characters, scenes or project settings) and makes `Resources/Models/casino/*`:

| Source | Folder | Made |
|---|---|---|
| Casino FREE (ithappy; URP as it comes) | `CasinoFree/` | `slot_a`, `slot_b`, `slot_aquarium`, `column`, `palm`, `rope_post`, `rope`, `rope_slope`, `couch`, `chair`, `safe`, `safe_door`, `gold_bar`, `cash_note / _bundle / _stack / _roll / _counter`, `atm`, `lamp` |
| PBR Little Games Pack (Ferocious Industries; its two materials to URP Lit in place, textures at 2048) | `LittleGames/` | `chip_black / _blue / _green / _red`, `die_white`, `die_red`, `deck`, `card_table`, `card_0` to `card_51` (suit = c / 13: spades, hearts, diamonds, clubs; the ace first) |

`AssetSync` also brings six CC0 models of the repository's own into `Assets/External` (`food/hot-dog`, `donut-sprinkles`, `pie`,
`burger`, `cake-birthday`; `furniture/toilet`): `Bld.Model(parent, "food/pie", ...)`.

The casino's wood, brass, steel, leather, felt and carpet are not here: they are CC0, in git (`Resources/Casino/Kit`, used by
`App/Casino/CasinoKit.cs`), so the machines look right without any pack.
