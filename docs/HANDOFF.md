# SmuckoDome: session handoff (2026-11-29)

This is for the next Claude Code session working on SmuckoDome on the dev VM. Read this first, then `CLAUDE.md`. The owner's playtest checklist is `docs/briefs/PLAYTEST_2026-11-28.md`. Private details (the prod host, IPs, domain, the owner's email) are **not** in this public repo. They're in the session memory notes under `~/.claude/projects/-home-main/memory/`, which load automatically.

## Where things stand (updated 2026-11-29 late: the owner ran out of weekly tokens; all agents STOPPED)
- **Live:** **v0.10.2** (casino playtest fixes). The prod server is updated to it.
- **master** (pushed, 01e3254 + the docs commit after it) holds everything merged for **v0.10.3**, NOT yet released:
  - test runner: `tools/test_changed.sh` (targeted, parallel), `tools/lab_parallel.sh`; `--full` ~37 min vs ~2.5 h before. Use `--full` before a release.
  - games-review phase 1: round machine (sudden death, overtime hooks, leavers, 1-vs-All points, countdown freeze, benched joiners, 1 s slap-knock immunity), payouts (fame 20 / shame 10, length pay, MVP, `pay:N`, no titles to bots), team identity (tint, YOU ARE RED, camera turn), world buttons (`scripts/world_buttons.gd`) + core input masking, Siege pads -> buttons.
  - lobby/vote menu: one TOWER WARS entry (type picked on its card), player ranges grey games out (host override), QUICK/MEDIUM/LONG tags, Random skips LONG, click selects / VOTE button votes, details panel fixed height, Poker/Blackjack/Ready or Not parked, vote window 20 s, intro 10 s (5 s seen), lobby cap 16, wheel doesn't zoom under menus.
  - main menu WHAT'S NEW card (reads the running version's GitHub release notes; `tools/publish.sh` no longer adds the Players/Server boilerplate).
  - Tower Wars RTS controls (free cursor, ghost placement, tooltips, sends on the card; Team LTW kept at 20 min by the owner's rule).
  - casino: enter-to-play ([LMB] Play, then buttons), no floating text, craps moved, Peg Drop z-fight fix, own title hidden in machine cameras.
  - phase 2 group B: karts + paintball (trampolines, arena cage, two-handed grip, fair lightning, bucket button, overtime).
- **Unmerged agent branches (each in `.claude/worktrees/agent-<id>`):**
  | Branch | What | State |
  |---|---|---|
  | `worktree-agent-a6ccf13ba69c1541d` | phase 2 group A: Moving Day, Elevator (now FFA), Fire Wars, Tape Bridge, Tug, Siege | 5 commits, master merged; was finishing a Tape Bridge rule when stopped. Needs its tests run, then merge. **Tell the lobby:** elevator's vote tag -> "Free-for-all" (lobby.gd GAMES) and its built-in ranges. |
  | `worktree-agent-a582bf3739edfc6e6` | group C: Sprinkler Jump, Sumo, Lawn Chairs, Yard Sale, Patio Panic, Fuse Box (timer + YOUR TURN) | 8 commits, master merged; was in its final test run. Likely mergeable after a targeted run. |
  | `worktree-agent-a3961dbb690aedc5c` | group D: Nap, Avalanche, Just a Lamp, Hockey (no floor text), Cookout (flaky bots lab), Mow (spawn-on-a-bot fix), Bucket | 8 commits + a WIP commit (b310786, 3 files, UNTESTED). Check the WIP, test, merge. Hockey floor text + cookout_bots may be unfinished: check. |
  | `worktree-agent-a8f08fe03c5b3f4fe` | group E: Critter Court (owner notes), Deadline (pads -> buttons, wedged bot), Big Rick, Duck Duck Goose (flaky ddg_roast) | only a WIP commit (05b1980, ~500 lines in 6 files, UNTESTED, mid-edit). Treat as a draft: review/finish or redo. |
  | `worktree-agent-a04b8712807a7f911` | music: 30 tracks, music by place/game, crossfades, Settings > Credits, `audio/music.txt` manifest, `tools/add_music.sh` | 5 commits, done except its final report; **replace/merge with the owner's picks (below) before merging.** |
  | `worktree-agent-a24b12c837dcac39d` | docs/designs/lunch_wars_moba.md (final, owner answers in) | merge the doc any time |
  | `worktree-agent-a4fa2d435dd86698d` | docs/designs/floor_is_lava_skyrise.md (final) | merge the doc any time |
  | `worktree-agent-af4d3dad621ab8170` | docs/briefs/PADS_AUDIT.md | merge the doc any time |
- **The owner's music picks** (2026-11-29): the folder `SmuckoDome-Audio/` at the repo root (git-ignored locally via .git/info/exclude: never commit the raw MP3s). All Kevin MacLeod (incompetech.com), **CC-BY 4.0**; its `Credits` file has the credit text. Its `Audio info` file maps tracks to places:
  - Marty Gots a Plan: Just a Lamp, Grandma's Nap, Fuse Box · Arroz Con Pollo: Casino · The Builder: Duct Tape Bridge, Yard Sale · Jaunty Gumption: Patio Panic, Yoga Ball Sumo · Master of the Feast: Mow Your Stripes, Sprinkler Jump · Trouble with Tribals: Neighbor Siege, Tug of War · Call to Adventure: Cookout Line · Five Armies: Lunch Wars · Crusade: Tower Wars · The Entertainer: Duck Duck Goose · Circus of Freaks: Floor Is Lava · Hillbilly Swing: Lawn Chairs · Surf Shimmy: racing games · Hot Pursuit: Elevator of Doom · Rhinoceros: Paintball · Blue Ska: login (main menu) and lobby · "Random, Claude decides": Balloon Game, Still Pickin, Derp Nugget, Galway, Funin and Sunin (games without a pick).
  - All 21 listed tracks are in the folder (the owner added the last 4 on 2026-11-29).
  - To do: convert with the music branch's `tools/add_music.sh` (ogg, loudness-normalised), put them in `audio/music.txt` with these sets (the owner's picks win over the agent's), keep a few of the agent's tracks only where the owner left gaps, credit lines in audio/CREDITS.txt + the in-game credits.
- **Next, in the owner's order:** finish phase 2 (merge A-E), set lobby PLAYERS ranges from the agents' reports, `tools/test_changed.sh --full`, screenshot review, **publish v0.10.3 without asking** (standing rule). Then v0.10.4: the backlog in docs/briefs/PLAYTEST_2026-11-28.md ("Queued for v0.10.4": menu backdrop, shadow cascade line + character shadows, physics interpolation at 120 Hz, results screen redesign) + music + Lunch Wars MOBA phase A + Floor Is Lava skyrise + remaining pads.

## Machines and roles
| Machine | Role |
|---|---|
| Dev VM (this one, CachyOS, 12 vCPU, no GPU) | All development, tests and builds. Repo at `~/Projects/smuckodome`. Godot 4.7.2 (pacman `godot 4.7.2-2.1`); export templates are in `~/.local/share/godot/export_templates/4.7.2.stable`. |
| Prod game server (headless Windows, in a rack) | Runs the room manager (`start-server.bat`) and updates itself from the **latest GitHub release** on restart. Never point tests at it. |
| Owner's PC | Where the owner plays. It used to be the dev box; the old orchestrator session there has finished. |

## Owner preferences (also saved in memory)
- **Decide small design details yourself** and list them. Ask about anything product-shaped: what to build, publishing, cutting games. The owner did authorize the overnight autonomous work and publishing for the 2026-11-28 backlog. For a **new** direction, ask first.
- **No floor pads or mats.** Machines and objects get **physical buttons you aim at and press E** (casino: a keypad + LED + SPIN/PLAY/CASH OUT). Avoid pads in new designs everywhere.
- **No sentence text lines on screen.** Put info on the object (LEDs, signs) or in HUD widgets. Prompts are short key chips like `[LMB] grab · [RMB] throw`; goals go on the Tab how-to-play card.
- Card tables (poker, blackjack) **seat up to 6**, with physical cards and a button console at each place.
- They like reference-driven UI: Warcraft 3 for the Line Tower Wars HUD, League/Dota for Lunch Wars, *Gambling with Your Friends* for the casino. Their reference screenshots are in `~/Projects/smuckodome-shots/ref/`. **Never commit them**: they contain third-party footage and the repo is public.
- **Don't recreate other games' content** (maps, characters, names). When asked for, for example, a Call of Duty map, build an original map with the same feel instead. That's what Cul-de-Sac Showdown is.
- Commits: `smucko <178247864+captsmuckers@users.noreply.github.com>` (already set in the global git config). Never put the owner's personal details in the repo.

## How to work here
- **Tests:**
  - **Labs:** `LAB_PORT=78xx ./lab.sh [scenario...]`.
  - **What your change needs:** `LAB_PORT=7800 tools/test_changed.sh`. It maps the files changed since the last release tag (`--base REF` for another) to test groups, prints what runs and why, then runs it in parallel. `--dry-run` prints the plan only; `--files a.gd b.gd` plans for those files; `--full` is the whole pre-release suite (all labs, walls in every mode, every add-on game, net smoke, casino smoke). Files the mapping doesn't know fall back to `--full`; add them to `classify()` in the script. Measured 2026-11-29 on 12 vCPUs: `--full` takes **~37 min** (26 min parallel + 10 min for the serial list), against ~2.5 h for the old one-at-a-time all_tests + net_smoke + wall_audit. **Before a release, run `--full`** (it replaces all three).
    - Casino files -> `casino_*` + `drunk` + `unstuck_casino` + `walls_lobby` + casino smoke. A mode's script(s) or its intros card -> its labs (lab.sh `mode_of`), `walls_<mode>`, `unstuck_all`, a net smoke. `games/<id>/` -> the same plus `check_game.sh <id>`. Shared core (`game.gd`, `net.gd`, `entities/*`, `mode.gd`, `ui/*`...) -> the lab-mode control labs, vote/spectate/shop labs and a 30 s one-bot net smoke in every mode. Docs -> nothing.
  - **Parallel runner:** `tools/lab_parallel.sh [-j N] [--dry-run] [job...]`. Jobs are lab.sh scenarios, `game:<id>`, `net:<mode>` or `casino_smoke`; no jobs means every lab.sh scenario. Each worker calls `LAB_PORT=p ./lab.sh <s>` on its own port: `LAB_PORT`, +2, +4... (port+1 is kept for `bugreport_forward`), only 7800-7899, skipping busy ones. Workers default to `nproc` (`JOBS=` or `-j` to change). The SERIAL list at the top of the script (timing labs, each with its reason) runs alone at the end, then every failure is rerun alone: if it passes then it's reported as `FLAKY`, not as a failure. Logs are kept (the last line says where). Job durations go to `~/.cache/smuckodome/lab_times` so the longest start first next time. It uses every core: don't run it while other agents run labs.
  - **Everything:** `tools/all_tests.sh` (all labs + every add-on game, through the parallel runner, same report format). It took about 1 h 50 min one at a time; `JOBS=1` still does that.
  - Labs keep their wallet files, wallet key, backups, casino night board and kick-lab files per port (`user://wallets_lab_<port>/`..., see `Wallet.lab_tag()`), so parallel workers and other worktrees don't share them.
  - **Over the network:** `tools/net_smoke.sh`, about 32 min for all modes.
  - **Walls:** `tools/wall_audit.sh`.
  - **Casino:** `tools/casino_smoke.sh 60`.
  - **One add-on game:** `tools/check_game.sh <id> [--no-shot]`.
- **Ports:** each session or agent uses its own `LAB_PORT` (7800-7899). Never use 9960-9980, which prod uses, or 7900-7910, which are reserved for a dev room manager.
- **Screenshots:** there's no GPU, so wrap them in `xvfb-run -a godot --path . --resolution 1280x720 -- --host --port=... --mode=... --no-intro --screenshot=/abs.png --shot-delay=N`. Each takes 1-2 min, more under load; run them one at a time.
- **After any merge that touches `lab.sh`:**
  - On a conflict, run `python3 tools/labsh_union.py lab.sh`. It keeps the scenarios from both sides.
  - Then run `tools/labsh_check.sh` and check every scenario maps to the right mode.
  - Make sure `bumper_vote` is **not** in the list. It's retired, but the union script keeps bringing it back.
- **Never `pkill -f` a pattern.** It can match your own shell. Kill by PID.
- **Publishing:** `tools/publish.sh [patch|minor] "notes"` from a clean tree. It builds, pushes the current branch, tags and creates the GitHub release.
  - **Hotfix:** branch a worktree off the last release tag, cherry-pick the fixes and publish from there. That's how v0.9.2 and v0.9.3 were done.
  - If the tag push fails ("missing necessary objects"), it was a GitHub hiccup: `git push origin vX.Y.Z`, then `gh release create vX.Y.Z --verify-tag --latest --notes-file ... build/content.pck build/SmuckoDome-*.zip`.
  - Before publishing, run the full suite, net smoke and the wall audit; rerun flaky failures alone; review screenshots of changed UI.
- **Parallel agents:** use worktree isolation, give each its own port range, and run about 5 at once at most (the VM overloads and timing labs flake). Each agent merges master before finishing. The orchestrator merges into master, runs `tools/labsh_check.sh`, and looks at the agent's screenshots before reporting.

## Music (adding or swapping a track)
- Tracks are `.ogg` files in `audio/music/`. The manifest **`audio/music.txt`** has one line per track:
  `file | sets | title | author | source URL | licence | licence URL`. The game takes each set's tracks
  from it and Settings > Credits lists it, so a track needs nothing else.
- **Sets:** places `menu`, `lobby` (the backyard), `casino` (SMUCKO'S), `results` (a short sting played once);
  **a game's own id** (`siege`, `prop_hunt`...: that game plays the track); shared fallbacks `racing`, `party`
  (the default), `tense`, `sporty`, `sneaky`. One track can be in several sets (`siege,tug`). `scripts/music.gd`
  `set_for()`: a game's own manifest line wins, else the BUILTIN table, META `"music"`, else by game type.
- **The owner's picks (2026-11-29, Kevin MacLeod, CC BY 4.0, source MP3s in SmuckoDome-Audio/, not in git):**
  Blue Ska = menu + lobby, Arroz Con Pollo = casino, Surf Shimmy = racing (kart, hot tub, derby), Marty Gots a
  Plan = Just a Lamp / Grandma's Nap / Fuse Box, The Builder = Duct Tape Bridge / Yard Sale, Jaunty Gumption =
  Patio Panic / Yoga Ball Sumo, Master of the Feast = Mow Your Stripes / Sprinkler Jump, Trouble with Tribals =
  Neighbor Siege / Tug of War, Call to Adventure = Cookout Line, Five Armies = Lunch Wars, Crusade = both Tower
  Wars, The Entertainer = Duck Duck Goose, Circus of Freaks = Floor Is Lava, Hillbilly Swing = Lawn Chairs
  (starts at a random point each stop), Hot Pursuit = Elevator of Doom, Rhinoceros = Paintball. Their
  "Claude decides" five: Balloon Game = Moving Day, Galway = Fire Wars, Still Pickin = Hose Down, Funin and
  Sunin = Bucket Brigade, Derp Nugget = Big Rick. Games with no pick use the shared sets (party, sporty,
  sneaky, tense; blackjack / poker use casino). The exact CC BY lines are in audio/CREDITS.txt.
- **Add one:** `tools/add_music.sh <file-or-url> <set[,set]> "<title> | <author> | <source URL> | <licence> | <licence URL>"`.
  It checks the licence (CC0 or CC BY only), checks the file is audio, converts it the way the shipped
  tracks were (Ogg Vorbis about 80 kbps, -16 LUFS, cut to 150 s with a fade if longer; `--max=SEC` changes
  that), saves it to `audio/music/` and adds its manifest line. Then run
  `godot --headless --path . --import` and `LAB_PORT=78xx ./lab.sh music_pick`.
- **By hand:** drop a converted `.ogg` into `audio/music/` and add its line to `audio/music.txt`.
- **Remove or move one:** delete its line (and the file), or change its sets.
- `music_pick` fails if a file has no line, a line has no file, a field is missing, a set is neither a shared
  set nor a mode id, a shared set is empty, a mode resolves to a set with no tracks, or a game with its own
  line plays something else.
- A one-track set loops. A set of several plays a shuffled playlist with no track twice in a row (the yard
  and casino get a few seconds of quiet between tracks, GAP). Short Kenney loops repeat for about 80 s. Sets crossfade over 2 s. `Audio.music("")` stops at once.
- The content pack is downloaded on every update, so keep all the music under about 40 MB (it's ~39 MB now: the owner's 21 are ~29 MB).

## Known test debt
- **Flaky labs:** `voice_relay`, `voice_level` and `kart_items` flip between pass and fail on unchanged code. Rerun them alone before chasing.
- **`casino_dice`:** can exceed lab.sh's 240 s timeout on a loaded machine. It's on the parallel runner's SERIAL list, with `casino_load`.
- **Team-plan side effect:** with the team plan, labs that use lab-only bots (not in the roster) can end up with uneven teams (3v1 in cookout labs). Real games are fine.
- **Disconnect noise:** kicked or refused clients print "multiplayer instance isn't currently active" for a frame. Harmless.

## What changed this session (big picture; details in the playtest doc and DESIGN.md)
- **Casino** (`scripts/lobby/casino/`):
  - **Buttons:** a button framework (`buttons.gd`, `keypad.gd`) with every table on it, a per-table camera (`focus_xf`), and LEDs with no screen text.
  - **Tables:** slots (4), Big Spin, blackjack (6 places, `scripts/cards.gd`), poker (6 places, no-limit Hold'em), roulette, craps, snail derby, pachinko, Peg Drop (bowling ball), Earl's bar (+Pacifico), prize counter, cashier (Smuckbucks to chips 10:1, chips back 20:1 above a 1,000 floor).
  - **THE REC ROOM wing:** Hi-Lo, Balloon Pop, Keno, Treehouse Climb, Cross the Street.
  - Design notes are in `docs/designs/casino.md`.
- **Lunch Wars:** combat phase 1 (abilities, levels, SNACK SHACK items; `scripts/modes/lunch_combat.gd`), a MOBA-style HUD (`lunch_ui.gd`), packed network state, bots that push, break walls and steal. Design and phase 2 ideas are in `docs/designs/lunch_wars_combat.md`.
- **LTW and Team LTW:** a shared Warcraft 3-style HUD (`scripts/ui/ltw_hud.gd`) with a hotkey 1-9 command card. Team LTW has a street barrier so nobody crosses to the other team.
- **Paintball:** rebuilt as a shooter: aim-down-sights, spread, hitscan with tracers, lag compensation, health, ammo, reload (R), crouch and slide (C), 3 weapons, kill feed. A maps API (`scripts/modes/paintball/maps/*.gd`) with 5 rotating maps.
- **Siege:** one tower with HP, upgrades, BRACE, crossers sent home, a new HUD.
- **Fuse Box:** waiting players stand behind the glass, turns are clear, no pushing.
- **Smaller fixes:** Patio Panic's shove is a light bump; Big Rick's mouth is reachable and his keg works; Yoga Ball Sumo plays its stages in random order; Critter Court gets protection at round start.
- **Everywhere:**
  - the camera can look up to +40° and throws aim at the crosshair (`scripts/aim.gd`);
  - hard walls in every mode (`mode.wall_in`);
  - key-chip prompts (`hud.fill_chips` / `fill_prompt`);
  - the camera resets on every mode change.
- **Lobby:** host kick and vote kick (`scripts/kick.gd`), champion crown and dunce cap (`scripts/lobby/titles.gd`), team mixing (`scripts/teams.gd`), a vote menu with a VOTED row, a chip row in the corner.
- **Tools:** an in-game bug report (F8 / Esc) and UNSTUCK (Esc), with per-mode `unstuck_point` / `unstuck_allowed`. Reports go to `bug_reports.jsonl` next to `server.log`, and the server app has a "Bug reports" tab.

## Open questions for the owner
- The lobby is capped at **12 players** (`Net.MAX_PLAYERS`, so 6 a side). The big paintball maps support 8 a side, but raising the cap affects every mode (Team LTW has 6 yards per team). Left at 12.

## Possible next work (not started; ask the owner)
- Lunch Wars combat phase 2: recall, buyback, active items, KO bounties. See the design doc.
- Fable review follow-ups in `docs/briefs/ROADMAP_feel_and_net.md`:
  - **Net step 1/2:** counters and an F3 overlay, binary snapshots;
  - **grab Phase B/C:** client-side pick, ghost, arc;
  - **game fixes:** from `docs/briefs/fable_games_review_answer.md`.
- Siege "ideas not built" (gunner/loader abilities, fire-cracker ammo, a crumbling tower) are listed in the Siege merge commit message.
- Read prod bug reports from the server app's Bug reports tab once friends have played v0.10.1.

## Housekeeping
- `git worktree list` shows many leftover agent worktrees, under `.claude/worktrees/` and the PC's old paths (prunable). They're safe to clean up with `git worktree prune`, and `git worktree remove <path>` for the local ones whose branches are merged. Check each branch is merged into master first.
- Screenshots from this session are in `~/Projects/smuckodome-shots/`, outside the repo.
