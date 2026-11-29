# Handoff: SmuckoDome development moves to the dev VM

Written 2026-11-28 by the orchestrator session on the owner's main PC for the new session on the dev VM
(CachyOS, 12 vCPU, 16 GB, no GPU). Read this, then `CLAUDE.md`, `README.md`, `docs/briefs/ROADMAP_feel_and_net.md`.

## Machines
| Machine | Role |
|---|---|
| **Prod game server** | A dedicated headless Windows machine in a rack. It only runs the SmuckoDome room manager (`start-server.bat`). It updates itself from the latest **GitHub release** when the owner restarts it. Never connect tests to it. |
| **Owner's PC** | Where the owner plays. Old dev box; repo at `~/Projects/smuckodome`. |
| **Dev VM (you)** | All development, tests, agents and builds from now on. Publishing still goes through GitHub releases. |

**Publishing = deploying to friends.** `tools/publish.sh` pushes master, tags and makes a GitHub release; the prod
server takes it on its next restart. Only publish when the owner says so (they decide; they restart the server).

## Hard rules (also in CLAUDE.md and the owner's memory)
- Commits use `smucko <178247864+captsmuckers@users.noreply.github.com>`. Never put the owner's personal email or
  other personal details in the repo (it's public on GitHub) or in requests to outside services.
- Paid/licensed assets never go in the repo. Kenney (CC0) is fine.
- Each session/agent uses its own `LAB_PORT` (7810, 7820 ...). Never use 9960-9980 for tests.
- Don't kill a godot process you didn't start. Use process-specific kills (by PID); `pkill -f` patterns can match
  your own shell (exit 144) and leftover test servers on a port make every later test on that port silently fail.
- On the VM there's no screen to steal: windowed `--screenshot` runs go through `xvfb-run -a godot ...` (software
  Vulkan via lavapipe; slower). `tools/check_game.sh` and `tools/level_shots.sh` take screenshots; wrap them in
  `xvfb-run -a` or pass `--no-shot`.
- Decide small design questions yourself and list them under "Decisions made"; ask the owner about anything
  product-shaped (what to build, publishing, cutting games).

## Setup on the VM
1. The repo is already at `~/Projects/smuckodome` (copied from the PC with its unpushed commits; `origin` is
   GitHub). Don't clone over it. Work on master; push only as part of a publish the owner OKs.
2. Export templates are already in `~/.local/share/godot/export_templates/4.7.2.stable` (copied from the PC).
3. Kenney All-in-1 zip: `~/handoff/` (only needed to import new kits into `models/`).
4. `cd ~/Projects/smuckodome && godot --headless --path . --import` (builds the `.godot` cache).
5. Smoke check: `LAB_PORT=7810 ./lab.sh vote` and `xvfb-run -a godot --path . --resolution 1280x720 -- --host
   --port=7810 --name=Dev --mode=lobby --no-intro --screenshot=/tmp/shot.png --shot-delay=5`.
6. Full check: `LAB_PORT=7810 tools/all_tests.sh` (built-in labs + every add-on's check; a scenario with no
   result is a failure) then `BOTS=4 LAB_PORT=7810 tools/net_smoke.sh 40` (every mode over real ENet).
7. The owner's Claude memory notes are in `~/handoff/memory/`; copy them into your session's memory folder.

## Dev servers and clients on the VM (keep them off the prod ports)
- One bare game server: `godot --headless --path . -- --server --port=7811 --mode=lobby`
- A full room manager like prod: `godot --headless --path . -- --directory --port=7900 --rooms=7901-7909 --http-port=7910`
  (lobbies list/create over UDP 7900, one process per lobby on 7901-7909). List them:
  `godot --headless --path . -- --browse=127.0.0.1:7900`.
- Clients: `godot --path . -- --join=127.0.0.1 --port=7811 --name=X`; bots: add `--bot` (and `--headless`).
  Spectate: `--spectate`. Watch a bot match: `tools/watch.sh [mode] [bots] --port=7812`.
- Lag testing: `--fake-lag=120,25,2` on a joining client (ms round trip, jitter, loss %).
- No secrets, keys or dev/prod config differ: clients find servers by the address typed in the menu (saved in
  `user://settings.cfg [net]`); the only prod values are the prod hostname (in the friends' settings, not the repo)
  and the GitHub repo the prod server updates from (`--update-from=captsmuckers/smuckodome`). Wallets and their
  signing key live in each server's `user://` (dev servers get their own; never copy prod's).
- The owner's friends play on prod only. The owner may join the VM's dev server from their PC to playtest
  (LAN 192.168.40.21; the PC is on another subnet but routed; the VM runs ufw, open only the ports needed).

## State of master (all merged, tests run on the PC)
Published: **v0.9.1** (Big Rick, five game-bug fixes). Merged after it, unpublished:
- Grab overhaul **Phase A** (fake lag, loss-proof taps, crosshair, placement bug fixes, red never drops,
  hold-to-drop, holder/held collision). Plan: `docs/briefs/fable_grab_review_answer.md`.
- **Smucko's casino** M0-M4 (cellar doors, chips, Earl's bar + drunk system, slots, roulette, craps, Big Spin,
  snail derby, pachinko, peg drop, blackjack, karaoke). M5 drop-in poker not built. Visuals are placeholders the
  owner may replace later (each machine's look is in one place: `scripts/lobby/casino/layout.gd`).
- **The Floor Is Lava**, **Duck Duck Goose** (owner still reviewing its design; tunables in one block).
- Hot Tub Rally and Hose Down **parked** (`lobby.PARKED`); release builds default to borderless fullscreen.
- Full test run on all of this: see the last commits / rerun step 6 above.

## Merged at the end of the PC session (not yet fully tested together)
- **Deadline** (co-op zombie office shift; vote picture taken). Owner should check difficulty and ~13-15 min length.
- **Critter Court**: built through M4, playable with bots, but NOT cleanly ready: `critter_match_2` (2 v 2) fails
  about 1 run in 10 (one round ended after 1.1 s; the lab's average also stops at the first failing round), and it
  has no `level.png` yet (take it with `xvfb-run -a tools/check_game.sh critter_court`). Last commit is WIP.
- **First job on the VM:** run the full `tools/all_tests.sh` + `net_smoke.sh` on master (the PC's last full run
  was cut short by the handoff), fix what fails, take Critter Court's picture.

## Next work (in order), details in `docs/briefs/ROADMAP_feel_and_net.md`
1. **Champion crown**: the Hall of Fame (party ledger) leader wears a gold crown (earned only, not in the shop)
   and a gold CHAMPION title over the name tag, **in the lobby only**; moves live to the new leader.
2. **Game fixes from `docs/briefs/fable_games_review_answer.md`**: 6 agents (shared round machine + engine;
   vote menu + lobby incl. one "Tower Wars" entry and Poker/Blackjack out to the casino; 4 game groups that also
   rewrite their how-to-play cards). Owner decisions are at the top of that file and in the roadmap.
3. **Net step 1** (counters + F3 overlay, server hygiene, voice sequence/jitter buffer, binary input), **Net
   step 2** (binary tick-stamped snapshots, paced spawns, channel split), **grab Phase B** (client-side pick,
   ghost, arc; own-set 60 Hz). Then a friends playtest, then Phase C.
4. Designs not built yet: furniture mechs (`docs/designs/furniture_mechs.md`, needs Phase B-D first).

## Reviews from an outside model (Fable)
`docs/briefs/fable_*_review.md` are the briefs we sent; `*_answer.md` are its answers. The owner pastes new
answers in; turn them into roadmap items.
