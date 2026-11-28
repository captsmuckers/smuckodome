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

## Parallel work in progress (overnight 2026-11-28/29; the user is asleep)
**Decide, don't wait.** The user approved the orchestrator and every session to make design decisions on
their behalf tonight. Never stop to wait for an answer: pick the option you'd recommend, note it under a
"Decisions made" heading in your final report, and keep going. Cross-cutting questions (other sessions'
files, the lobby, releases) go to the orchestrator by SendMessage; if no reply comes, decide and continue.
| Area | Owner session | LAB_PORT |
|---|---|---|
| Lighting / sky / post-processing / graphics settings (game.gd `_setup_view`, video.gd, settings.gd video page) | look-lighting | 7810 |
| Surfaces + art style: materials, textures, shaders, palette (build.gd, models.gd, new shader/texture files); swapping primitive boxes for models in modes | look-style | 7820 |
| Floating labels: name tags, world signs, prop status labels, HUD markers (Build.label call sites, prop.gd/player.gd label code, hud) | look-labels | 7830 |
| Characters: body models, looks, animations, refitting wearables (looks.gd, player.gd `_build_model`/animation, cosmetics.gd, models/characters) | look-characters | 7840 |
| Line Tower Wars (new mode) | ltw | 7850 |
| Team Line Tower Wars (new mode) | team-ltw | 7860 |
| Lobby, vote menu, shop/wallets, merges, releases, bug-hunting | orchestrator | 7799 |
- Mode files may be touched by several look-* sessions: keep edits surgical (only the lines your area owns),
  the orchestrator merges. Don't reformat files.
- Don't edit scripts/modes/lobby.gd: tell the orchestrator what to list.
