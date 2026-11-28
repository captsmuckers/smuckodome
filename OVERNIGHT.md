# Overnight report (2026-11-28 → 29)

## Published: v0.8.0 (2026-11-29)
Live on GitHub. Restart start-server.bat on the server to pull it. Friends' games download ~60 MB once
(it now ships Godot's processed models and textures).

## What's in it (v0.8.0)
- **New look** (all 5 options): warm lighting + Low/Medium/High graphics setting; painted surfaces,
  soft toon shading and ink outlines ("toy diorama"); far fewer floating labels; new human-proportioned
  characters (all 12 looks and every bought wearable carried over and refitted).
  Before/after images: `docs/look/*.png`.
- **New games:** Line Tower Wars, Team Line Tower Wars, Backyard Poker, Backyard Blackjack, plus 6 Mario-Party-style
  games: Sprinkler Jump, Driveway Hockey, Hose Down, Mow Your Stripes, Driveway Avalanche, Yard Sale.
- **Fixes:** network snapshots fit one packet (less stutter online); the grab overhaul had broken
  Cookout Line and Lawn Chairs (fixed); Fire Wars rendered solid brown with the outline style (fixed);
  the update would have shipped a dark sky (fixed); flaky kart/tub tests fixed.
- **Tests:** all 115 built-in scenarios, all 6 add-on games' own tests, and a 3-bot network run of all
  19 games pass. New tools: `tools/net_smoke.sh`, `tools/all_tests.sh`.

## Decisions made on your behalf (details in each commit message)
- Characters: switched to Kenney Animated Characters, one body type for all looks; dark skins recoloured warmer.
- Style: toon + outlines (picked over textured-plain and toon-without-outlines); outlines off on Low.
- Lighting: Filmic tonemap (AgX looked grey on Kenney colours); procedural sky (no downloads).
- Labels: no permanent floating text; signs/ground paint; name tags within ~11 m, teammates always.
- Poker/blackjack: play chips only, winners earn Smuckbucks like any game; Grandma is dealer/pit boss.
- Tower Wars: build with a menu on the tile you stand on; bots fill empty yards.

## Since v0.8.0 (on master, not published)
- **4 more games (batch 2), all merged; each passes its own tests and a 6-bot network run:** Patio Panic (FFA),
  Fuse Box (FFA), Ready or Not (1 vs All hide and seek), Bucket Brigade (Teams).
- Fixes: Hot Tub vote picture (no RED DRIVER banner, shows the tubs); 4 add-on games showed "MODE" instead of
  their name on the HUD; round results were shown twice.
- Hot Tub Rally now has 3 courses that rotate each match: Maple Hill Drive (stuck spots fixed), Storm Drain Run
  (creek with a jump, a ramp/pipe split and banked hairpins), The Back Nine (golf course: sand traps, pond, carts).
- **Text + voice chat:** Enter chat, Y team chat, hold T to talk (proximity 3D voice, team-only option), Settings > Voice.
- **Watch Bots:** main menu > Watch Bots (pick a game + 2-12 bots) or `tools/watch.sh [mode] [bots]`; "Watch only"
  to spectate friends. Q/E cycle players, F free camera.
- Prompts/hints switch live between keyboard/mouse and controller wording; Settings tabs no longer overflow.
- **Voice effects** (ghost when out, muffled in water, zapped, helium balloon in Yard Sale; Grandma hears you).
- **JUST A LAMP** (prop hunt, 1 vs All): disguise as house/yard objects; hunters grab or throw tennis balls.
- **Lobby toy yard:** garage karts, toy rack (balloons, paint marker, foam rocket, blower), hoop, bowling, cornhole, tin cans.
- 6 design docs in docs/designs/ (not built yet).
- Not yet run since these last merges: the full test suite + network run of every game.

## Untested by humans
Everything above has only been played by bots. Watch for: poker readability with many players,
Lunch Wars pacing, Tower Wars balance, frame rate on friends' mid-range PCs with the new look.
