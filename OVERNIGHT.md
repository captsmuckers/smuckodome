# Overnight report (2026-11-28 → 29)

## Ready to publish (on master, NOT published)
Publishing was blocked by the permission check while you were away: a public release is your call.
When you're ready:
```
tools/publish.sh minor
```
then restart the server app. This update is ~60 MB once (it now ships Godot's processed models and
textures; without them, friends' games would have shown the old characters with the new hats).

## What's in it (v0.8.0)
- **New look** (all 5 options): warm lighting + Low/Medium/High graphics setting; painted surfaces,
  soft toon shading and ink outlines ("toy diorama"); far fewer floating labels; new human-proportioned
  characters (all 12 looks and every bought wearable carried over and refitted).
  Before/after images: `docs/look/*.png`.
- **New games:** Line Tower Wars, Team Line Tower Wars, Backyard Poker, Backyard Blackjack.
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

## Still being built (Mario-Party-style, will be on master when done)
Sprinkler Jump (free-for-all: merged, all its tests + net smoke pass), Driveway Hockey (teams: merged, tests + net smoke pass), Hose Down (1 vs all: merged, tests + net smoke pass). Next batch: Mow Your Stripes (teams: merged, tests + net smoke pass), Driveway Avalanche (1 vs all: merged, tests + net smoke pass), Yard Sale (free-for-all: merged, tests + net smoke pass). All 10 FUTURE_GAMES ideas are now built.

## Untested by humans
Everything above has only been played by bots. Watch for: poker readability with many players,
Lunch Wars pacing, Tower Wars balance, frame rate on friends' mid-range PCs with the new look.
