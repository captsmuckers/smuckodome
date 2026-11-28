# SmuckoDome: rules for working in this repo

Physics party game, Godot 4.7.2 + Jolt, all GDScript (levels are built in code). Server-authoritative ENet
multiplayer. See README.md (overview, controls, networking) and DESIGN.md (every mode, controls per game).

Add-on mini-games: `games/<id>/` folders (docs/MINIGAMES.md, AGENTS.md). Jobs for other agents: `jobs/`.

## Hard rules
- **Never open a visible window that steals focus or plays sound unasked.** Test headless. If you need to *see*
  something, take a screenshot run (it is muted automatically):
  `godot --path . --resolution 1280x720 -- --host --port=$LAB_PORT --name=Smucko --mode=MODE --no-intro --screenshot=/path/shot.png --shot-delay=4`
  (`--cam=x,y,z,tx,ty,tz` aims the camera). The window closes by itself.
- **Use your own ports.** The user's game uses 9960-9980. Each session/worktree must set its own `LAB_PORT`
  (e.g. 7810, 7820, 7830...) for `./lab.sh` and any `--host` / `--server` test runs, so parallel sessions don't collide.
- **Do not publish, push, tag or touch GitHub releases.** Commit on your branch only. The orchestrating session
  merges and publishes.
- **Never kill a `godot --path /home/smucko/Projects/smuckodome` process you didn't start**: that's the user playing.

## Shared files (coordinate; keep changes minimal and explain them in your commit message)
- Core: `scripts/game.gd`, `scripts/entities/player.gd`, `scripts/entities/prop.gd`, `scripts/entities/vehicle.gd`,
  `scripts/modes/mode.gd`, `scripts/net.gd`, `scripts/build.gd`, `scripts/ui/*`, `scripts/controls.gd`.
  Prefer mode-only solutions (e.g. a held prop with meta `tool` routes right-click to `mode.on_tool`).
- `scripts/intros.gd`: edit only your mode's card. `lab.sh`: only add your scenarios. `DESIGN.md`: only your section.
- `scripts/modes/lobby.gd` and the lobby/vote UI belong to the orchestrating session.

## How things work (short)
- Controls: orbit camera; client sends `m` (camera-relative world move), `r` (raw stick), `a` (aim), `b` buttons
  (1 jump, 2 grab/LMB/RT, 4 slap/throw/RMB/RB, 8 use/E/X, 16 sprint, 32 brake/LT). Throws use the aim.
- Modes: `build_static()` runs on every peer (deterministic visuals/colliders); `server_start/server_tick` on the
  server. Client prompts: implement `prompt_for(player) -> String` in the mode. How-to-play card: `scripts/intros.gd`.
- Visuals: Kenney CC0 models via `Build.model(...)` / prop data `"model": "kit/name"` (see scripts/models.gd);
  physics stays on simple shapes. Sounds: `audio/<event>/*.ogg`, `Audio.at(event, pos)`.
- Tests: `./lab.sh` (all) or `./lab.sh <scenario>`; add a `--lab=` scenario for anything you tune. All must pass.
- Results/awards: `award(lines, dict, "Title: %s (%d ...)", "fame"|"shame")`, `note_all(ids, title)` for wins.

## Parallel work in progress (2026-11-28, after the second playtest; see PLAYTEST_NOTES.md)
Each session owns one area; touch other areas only minimally and say so in the commit message.
| Area | Owner session | LAB_PORT |
|---|---|---|
| Grab / carry / place / throw (player.gd grab code, prop.gd grab bits) | grab-overhaul | 7810 |
| Duct Tape Bridge (tape_bridge.gd) | bridge | 7820 |
| Neighbor Siege (neighbor_siege.gd) | siege-rework | 7830 |
| Hot Tub Rally (hot_tub_rally.gd) | hottub | 7840 |
| Fire Wars (firefighters.gd) | firewars | 7850 |
| Cul-de-sac Cup (kart_race.gd) | kart | 7860 |
| Elevator of Doom (elevator.gd) | elevator | 7870 |
| Bumper balls, replacing Cart Derby | bumper | 7880 |
| Moving Day review (moving_day.gd) | moving-review | 7890 |
| games/lawn_chairs, games/grandmas_nap, games/cookout_line | lawn-chairs, grandmas-nap, cookout-line | 7900, 7910, 7920 |
| Lunch Wars (new mode) | the Neighbor Siege design session | 7930 |
| Lobby, vote menu, cosmetics/shop, wallets, release | orchestrator | 7799 |
- Mode sessions: don't rewrite grab code in player.gd. If your game needs grab behaviour, use mode hooks or
  write down exactly what you need in your report; the grab-overhaul session owns that code.
- Don't edit scripts/modes/lobby.gd: tell the orchestrator what to add or rename in the vote list.
