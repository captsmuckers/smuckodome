# SmuckoDome: notes for AI agents (Claude, Gemini, Codex, local models)

SmuckoDome is a physics party game: Godot 4.7.2, Jolt physics, all GDScript, levels built in code,
server-authoritative multiplayer.

## If you were asked to add a mini-game
Read **docs/MINIGAMES.md** and follow it. Short version:
- `tools/new_game.sh <id> "<NAME>" "<type>" "<your name>"` creates `games/<id>/game.gd`, a working example.
- Change **only** files in `games/<id>/`.
- `LAB_PORT=<7800-7999> tools/check_game.sh <id> --no-shot` must end with `READY FOR REVIEW`.
- Commit on your own branch. Never push, tag, publish or touch releases unless your human says so.

## Hard rules (everyone)
- Never open a visible game window that steals focus or plays sound. Test headless
  (`godot --headless ...`), or take a muted screenshot run that closes itself (`--screenshot=...`).
- Use your own `LAB_PORT` (7800-7999). Ports 9960-9980 belong to the real game and server.
- Never kill a `godot` process you didn't start; that's someone playing.
- Don't put personal emails, tokens or keys in the repository.
- Original work only: party-game *ideas* are fine, but don't copy another game's names, characters,
  art or levels.

## Map
- `scripts/game.gd` networking + mode loading, `scripts/entities/` player/prop/vehicle,
  `scripts/modes/` built-in games, `scripts/modes/round_mode.gd` best-of-3 base, `games/` add-on games,
  `scripts/registry.gd` add-on discovery, `scripts/ui/` menus and HUD, `scripts/intros.gd` how-to-play cards.
- README.md (overview, networking), DESIGN.md (every built-in mode), FUTURE_GAMES.md + jobs/ (ideas
  waiting to be built).
