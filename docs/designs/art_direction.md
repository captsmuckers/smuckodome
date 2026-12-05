# Art direction: moving off the low-poly look (reference, 2026-12-04)

Status: **exploring, nothing converted.** The default look in the game is unchanged.

## What the owner wants
- "I'd like it if we moved off the cheap blocky look and the kids/toys design. This is a game for me and my friend
  to play on a weekend while drinking, not for children to play."
- Picked direction: **stylized and chunky, but with real detail and shading: Fall Guys, Overwatch, Sea of Thieves.**
- Didn't like any current Lunch Wars toy models (Kenney, Quaternius, primitives) or the toy packs shown. The Lunch
  Wars model swap is on hold until the art direction is settled (its kids/toys theme may change too).

## Style test (in game, same cameras)
![overview](art/style_overview.jpg)

| | What it is | Assets / licence |
|---|---|---|
| Current | soft toon shading, ink outlines, Filmic tonemap | Kenney, CC0 |
| A `glossy` (Fall Guys) | glossy plastic/clearcoat, soft shadows, SSAO + SSIL, saturated sky, no outlines | current assets |
| B `hero` (Overwatch) | stylized PBR, strong rim light, warm sun + cool fill, AgX, heavy SSAO + SSIL, painted ground darkening | current assets |
| C `painted` (Sea of Thieves) | soft cel shading, golden-hour sun, light shafts (volumetric fog), rich grade | current assets |
| **D** (recommended so far) | B lighting + Quaternius character (Universal Base Characters + Modular Outfits + Universal Animation Library) + Stylized Nature trees/bush | all CC0 |
| E | C lighting + the same new assets | all CC0 |

![D](art/style_D_hero_quaternius.jpg)
![E](art/style_E_painted_quaternius.jpg)

**Finding: the models matter far more than the lighting.** A-C change the mood but Kenney's flat blocky models stay
toy-like under any shading; only D/E read as detailed and adult. D's problems: the free outfits are fantasy only (no
modern clothes) and the houses/fence are still Kenney, so old and new clash.

Try them: `--art=glossy|hero|painted`, `--art-char=res://tools/art_test/peasant_male.glb`, `--art-props`,
`--art-tour=<dir>` (code on branch `worktree-agent-a05de12abba6fb67f`: `scripts/art_look.gd`, a 5-line hook in
`scripts/lighting.gd`, test assets in `tools/art_test/`). Downloaded Quaternius packs (871 MB, CC0) were in the
session scratchpad, not in git.

## Paid packs that fit the direction (prices 2026-12-04; nothing bought)
| Pack | Price | Link | Notes |
|---|---|---|---|
| Stylized Casual Characters (JustCreate) | $49.99 | https://www.fab.com/listings/3513c9b4-5352-4add-8807-9cfea038da66 | modern clothes, Fortnite-like; Epic/Mixamo rig; no animations |
| Suburban Stylized Pack (nosense) | $39.99 | https://www.fab.com/listings/ccd66b16-11cf-4409-a4f6-6656d13d1e3d | best suburb match: houses + 200+ props; Unreal/Unity package, needs FBX export |
| Quaternius paid "Source" tiers (Universal Base Characters, Outfits, Downtown City, Animation Library 2) | $15-20 each | https://quaternius.itch.io/universal-base-characters | CC0 even when paid, repo-safe; 120+ animations |
| Adventure Male 01 (Lab3 Studio) | $49.99 | https://www.fab.com/listings/d285ee79-e3b3-4715-92c6-439e4db12a98 | UE5 skeleton, facial blendshapes |
| Stylized Sporty Humans (3N 3D Nodo) | $30 | https://assetstore.unity.com/packages/3d/characters/humanoids/stylized-sporty-humans-pack-299379 | Unity licence; rig details not listed |

Free gaps: no free modern-clothes stylized characters; no free stylized suburban house kit. Mixamo is fine in a
shipped game but its raw files must stay out of the public repo.

Earlier toy-pack research (now off-direction, kept for reference): `art/lw_toy_packs_paid.md`,
![kenney toys](art/lw_models_kenney.jpg)

## Licences and the public repo
- The repo (captsmuckers/smuckodome) is **public**, and every release's content.pck is a public download.
- Free CC0 / CC-BY assets can go anywhere (CC-BY needs a credit line in models/CREDITS.txt).
- Paid packs (Fab, Unity, Synty...) allow shipping inside a game but not handing out the raw files. Plan: keep paid
  files in a private folder/repo that's never committed, copy them in at build time, ship them inside content.pck.
- Extra protection: Godot **PCK encryption** (AES-256). Needs custom-built export templates with the key compiled in
  (one-time ~1-2 h build for Windows + Linux, redone on Godot upgrades), `encrypt_pck` in export_presets.cfg and the
  key in `tools/pack.gd` (PCKPacker.pck_start with a key). Cost: everyone (friends + server) installs the new game
  once by hand; auto-update works after. The key lives in the binary, so it stops casual extraction, not a determined
  hacker. Fab/Unity don't require it; **avoid CGTrader** (its licence demands extraction protection).
- Synty's licence bans feeding its files to AI training / model-generation tools.

## Performance notes
The VM has no GPU (software rendering), so FPS couldn't be measured. Expected costs on a real GPU: SSIL and volumetric
light shafts ~1-2 ms each at 1080p (High setting only); the fill light is nearly free; skip SDFGI. Detailed characters
are ~18k triangles / 65 bones vs ~1-2k for Kenney: fine for 12 players on a GPU with LODs. **Test with 12 bots on the
owner's PC before converting anything.**

## Conversion plan (if we go)
1. Base lighting (~0.5 day): preset B becomes the default; Settings > Video gets it.
2. Characters (3-5 days): 6+ looks, animation mapping (carry, crouch, sit, drive, fall), wearables refit to the head
   bone, team tinting, name-tag height, builds. 12-player test on the owner's PC.
3. Lobby + casino (4-7 days): trees/bushes easy; houses need the paid suburban kit or a custom kit; textured
   materials with normal maps for code-built boxes.
4. Each game (1-3 days each), most played first: Lunch Wars, Tower Wars, Deadline, kart, paintball.
Total ~3-6 weeks of agent time; first visible milestone (characters + lobby) ~1.5-2 weeks. Likely needs Git LFS or
compressed textures as the repo grows. Do it together with PCK encryption so there's only one forced client update.

## Open questions for the owner
- Which candidate (or a reference closer to what you picture)?
- Buy the two Fab packs (~$90: modern characters + suburb)?
- Lunch Wars' theme once the toys go (office crews, tailgate war, bar crews...)?
