# SmuckoDome: session handoff (2026-11-29)

This is for the next Claude Code session working on SmuckoDome on the dev VM. Read this first, then `CLAUDE.md`. The owner's playtest checklist is `docs/briefs/PLAYTEST_2026-11-28.md`. Private details (the prod host, IPs, domain, the owner's email) are **not** in this public repo. They're in the session memory notes under `~/.claude/projects/-home-main/memory/`, which load automatically.

## Where things stand (updated 2026-12-03 afternoon)
- **Live:** **v0.22.0** (2026-12-04): FIL rebuilt (7 enclosed 25x15 m rooms + roof, 9 m floor-to-floor, 3 hatches/floor, 22 decoys, lava pauses 9->6 s, room-bounded camera via camera_rig cam_bounds(), quiet_go = no GO/OPEN text; labs lava_decoys, lava_cam); SENTAI v2 (one fight, 3 phases STREET/GIANT/FINAL FORM + SUPER GATTAI, city 70%, 7:00 fallback, hit-stop/launch/juggle/colour specials/RAINBOW BURST/3.6 s finisher, 17 new VO lines, view.gd + labs.gd split; labs sentai_hits/final/super; sentai_foot limit 120 s); casino (Back Room sign clear + annex wall posts gone, EARL'S L-bar + THE SNUG booth + jukebox (audio.skip_track), 19 sittable seats in casino/lounge.gd, standing NPCs removed except Earl, own title/tag hidden in casino, player.gd grab query skips layers 22-23; labs casino_lounge/bar/sign/selftag). Discord stayed OFF. Tell owner after playtest: Sentai title cards can stack, bot matches 4.3-5.3 min, FIL is 7 floors not 10; nits fixed 2026-12-05: no "[LMB] Sit" over your own seat, EARL'S rail says "[LMB] Order", sign subtitle without the "v" marks. casino_spectacle bj_paid_right flake fixed 2026-12-05 (a lab bug, not a payout bug: see Known test debt). v0.21.0: Sentai VOICEVOX voices (games/sentai/gen_voices.py, lab sentai_voices); vote menu: keyboard Space/Enter never press cards (accidental votes), Start now starts the SHOWN tile even mid-countdown (labs vote_override, pad_vote). Discord posted once for v0.21.0 by owner request, webhook back OFF (~/.config/smuckodome/discord_webhook.off). v0.20.1: FIL platformer feel (parkour only: momentum, variable jump, upright body, drop shadow; open: weaker air braking? shadow/upright in all modes?). v0.20.0: practice warm-up (V/Y ready, 5-min cap), paintball hitboxes from model triangles (tools/hitbox_audit.sh; other modes' oversized colliders listed in its report), sound passes (Sentai st_*, LW/Deadline/kart/casino, vehicles/TW/Fire Wars/Moving Day/small modes; one cap system in scripts/audio.gd). v0.19.0: SENTAI vs KAIJU M1 (games/sentai), derby ~60 s race. v0.18.1: fly-over follows map vote, kart cards, LW balance. v0.18.0: COSMIC COOKOUT pinball (Rec Room). v0.17.0: kart handling + Lunch Wars round 5. v0.16.0: Floor Is Lava tower, Deadline round 4, casino Back Room/derby/drinks/cigars. v0.15.0: map vote.
- **v0.23.0 live (2026-12-05):** sound pass 3 (paintball pnt_*, FIL fil_*), hitbox pass (hitbox_fit_* labs, yard trees collide on dedicated server), flake pass + casino nits, pinball net lab fix, procgen: FIL towers, Sentai city, Just a Lamp house, Grandma's Nap, Deadline box start (perk shuffle built but OFF), Sumo arena variants, Moving Day mirrored rooms, kart item box rows, Mow gnome mirror. Seed 0 = classic everywhere; framework in scripts/procgen/, docs/designs/procgen.md. Known: kart_alley seed 109733 bots can wedge at the garbage truck (lab marginal).
- **v0.23.1 live (2026-12-05):** FIL movement feel global (player.gd; modes opt out via mode.gd `feel_off` = "jump"/"upright"/"shadow"; Critter Court animals opt out; `parkour` now gates only mantle/climb; labs feel_lobby/feel_deadline/feel_tltw).
- **v0.24.0 live (2026-12-05):** FIL hard floors (in-garage start cam, 5 s lava pause, ~50 perches/room with generated real + false routes), Sentai v3 (hero moveset, mech guard/parry/Emblem Buster, arm sign bug fixed, no announcement camera grabs, CC0 music), Just a Lamp per-round house + E-become prompts + gnome step fix, Grandma's Nap 5-room house + FORT, Deadline perk shuffle ON, Critter Court mirrored procgen cover, bot AI (scripts/bot_brain.gd) for Tug/Elevator/Bridge/Fire/Siege, Moving Day PARKED.
- **v0.25.0 live (2026-12-05):** SERVER/THE YARD renames + pause menu (Back to the yard, Leave server, practice exit), kart 12 tracks / 3 cups Grand Prix + go-kart model + flipbook previews (scripts/ui/level_clip.gd, tools/level_clips.sh), Deadline adult re-theme (biodefense, real guns, OTS camera), BOTS ON/OFF yard box (scripts/bots.gd, Net.bots_mode API for the pre-match screen), no landing knock-downs, bots for Lamp/Nap/FIL/Sentai.
- **v0.27.0 live (2026-12-08):** game feel guide steps 1-4 + Fable review 3 fixes: shooter local feedback (scripts/feel/local_shot.gd, hitmarker.gd, recoil.gd, weapon_feel.gd), move/camera profiles (scripts/feel/profiles.gd, mode.move_profile, player.gd _crisp_push), FIL climbing (scripts/feel/climb.gd), FIL tower generator on designed gaps (scripts/procgen/reach.gd designed()/route(), SURGE_MAX in games/floor_is_lava/game.gd), 14 more port notes in docs/port/. PC lagged playtest of c1890e4 clean (pc_run/playtest_c1890e4.txt on the PC). Still open: first-shot hitch on newly held KR-45/12G (prewarm the gun effect on mode load), a 1.6 m upward pop at a ground mantle under 120 ms lag, deadline_human_lag mov0 and deadline_shift copier_round<=9 are marginal (fail ~1 in 3 on a quiet machine: widen), reload cancel keep/remove (owner), recoil enforcement deferred to Unity. In progress: FIL themed rooms with real CC0 models (branch worktree-agent-a4cd1e8096c0639ed, second pass). New flakies under load: deadline_gunfeel, many net:* when 8 workers share the VM with an agent's tests.
- **v0.26.0 live (2026-12-07):** pre-match screen for every game (scripts/prematch*.gd, ui/prematch_hud.gd: clip, how-to-play, controls, settings schema per mode, records, ready/AWAY/HOLD, everyone-or-nobody practice), clips for 29 games (clips/, scripts/clips.gd), ARTILLERY core (games/artillery/), records (scripts/records.gd), per-mode settings batch 3, perf pass 2, casino occlusion off unless --casino-occlusion, quit-crash fix, FIL climb pose, both Fable review fix sets. Labs that spawn a client now also wait on wall-clock ms (fixed-fps time runs faster than real time). Still open: names (game + artillery), re-theme questions in docs/designs/adult_retheme.md, batch 4 (vote menu cleanup, Tower Wars TYPE row), FIL FLOORS + Sentai IT rows, game feel guide steps 1-4, headless drop-shadow RID noise (player.gd _shadow_tick). New flakies seen: ltw_bots, ddg_roast.
- **v0.25.1 + v0.25.2 live (2026-12-06):** Deadline v2 (zombies, ammo click/flash, shoulder cam), Deadline fixes (camera-ray shots + no aim assist, box/Augmentor take by aiming at the offer, spectate when bled out, loaner P9 when downed, elevator panel + CLOCK OUT, FIRST_BREAK 30 s / BREAK_T 60 s, minimap games/deadline/minimap.gd), casino as an on-demand area (scripts/lobby/casino_area.gd, per-zone snapshots; yard 18.5k -> 2k nodes), perf pass (scripts/perf_probe.gd, perf_yard/perf_return), mirror client highlight fix (mirror_looks), Sentai fixes (kaiju re-pick after bodies spawn, street kaiju facing, human-weighted HP + tiring). Release tests can run on the owner's gaming PC: ~/smuckodome_release_test.sh COMMIT BASE (~10 min).
- **In flight (2026-12-06):** nothing running except the local LLM runner. Announcer DROPPED (owner disliked all voices). Design docs awaiting owner answers: docs/designs/adult_retheme.md, artillery_workshop.md, prematch_screen.md. Local LLM runner: ~/Projects/smuckodome-llm-runner (halo devgate, dev mode only). Steam port + naming/licence audit after current work.
- **Releases now reach prod by themselves:** the room manager (scripts/directory.gd) checks GitHub every 10 min and installs + restarts on a new content.pck (lobbies keep running). The owner restarts start-server.bat once more to get that build; after that, no restarts. `tools/publish.sh` also posts the notes to the owner's Discord (`tools/discord_post.sh`, webhook URL in ~/.config/smuckodome/discord_webhook, never in the repo).
- **Owner asleep, no resume timer set (2026-12-04 ~01:00).** On "keep working": check the agent worktrees and merge, test and publish what is finished (checklist in tools/overnight_resume.sh).
- **Done in v0.22.0, was in flight (2026-12-04):** FIL tower rebuild (owner: climbing much better; floors too small/easy -> big ENCLOSED rooms 2-3x height, 1.5x+ width, can't see other floors, each floor distinct, multiple exits, many climbables with dead ends, lava waits 5-10 s per floor, NO arrows/GO/markers; camera inside rooms); Sentai VOICEVOX voices (ryusei RED+big calls, kotaro BLUE, sora YELLOW, metan PINK, himari GREEN, ryusei alt GOLD); voices (VOICEVOX samples in smuckodome-shots/voices; owner: ryusei = lead (RED + big calls), hanamaru OUT (glitchy), takehiro kaiju OK, sorin narrator OK; round 2 high-voice candidates -> smuckodome-shots/voices2; amd-halo Qwen3-TTS clips blocked by VM ufw on port 9999); ART STYLE TEST (owner picked "stylized and chunky with real detail and shading: Fall Guys / Overwatch / Sea of Thieves"; moving off low-poly kids/toys look: game is for adults drinking on weekends). LW model swap ON HOLD until the art direction is picked. Paid art plan: keep paid files out of the public repo, inject at build, encrypt content.pck with custom-built export templates (one forced client update); see shots/lw_models_paid_2026-12-04.md. Owner answers 2026-12-04: pinball payout + Rec Room fine, cigar in mouth fine, KO banner fine, derby 60 s (done), mantle/climb FIL only, BRI/BEA leave, kart pads keep, kart cards fine, DDG out, 12 cap, Discord off; kart steering OK (owner 2026-12-05: "felt good"); Deadline round 8 after a playtest. Going Japanese: DECIDED, SUPER SENTAI SQUAD vs KAIJU is the answer (no more brainstorming). Open: Sentai match length (3 eps ~6-7 min?), robot stomps count for kaiju?, sung theme?
- **Next ideas:** Lunch Wars 3v3 steal conversion (12/21 vs target 4/5), BO buff measurement; Deadline extra keys rebindable + L3 sprint on the card; carry Phase C (throw rework G11, G13, G16).
- **Known test debt:** see the section below (the 2026-12-05 flake pass fixed or explained every flaky lab listed here before).
- **Naming (2026-12-05):** user-facing text says **server** for a room on the first screen (was "lobby") and **the yard** for the hangout between games (HUD title THE YARD). Internal ids (mode `lobby`, paths, labs, RPCs, log lines) are unchanged. Pause menu: Resume, How to play, Settings, Start match (practice only), Back to the yard (was End match; in practice it ends practice; hidden in the yard), Leave server (red), extras. Details: DESIGN.md "The yard".
- **Parked by the owner:** the local-LLM "dev mode" (opencode -> halo devgate :8790). The VM can't reach halo yet; see memory notes.
- Owner direction (2026-12-03): Lunch Wars, Tower Wars and Deadline match Dota/LoL, WC3 Line Tower Wars and CoD Zombies mechanics as closely as possible (names/art/maps original). The casino must be strictly fair: no player can affect another's game; hijinks only at side spots like the bar.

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
- **Smooth motion (physics interpolation, 2026-12-03):** networked bodies are drawn between physics ticks. Per-frame code that places something by a body (a hat, a marker, a ring, a label) must use `scripts/interp.gd` (`Interp.drawn_pos(p)`), or switch interpolation off on its own node with `Interp.off(node)`. Otherwise it lags the drawn body by up to a tick. Teleports reset by themselves (`InterpGuard` in game.gd). The `smooth_motion` lab measures it. A node a client moves itself at physics rate next to a body (Deadline's fax) turns interpolation ON and resets once when made. Moving platforms are `kinematic` entities, so `_make` already interpolates them.
- **Bots vs people:** never tell them apart by peer id number ("< 900 = person"): on the dedicated server ENet gives people big random ids, so that rule made Deadline end at once on prod (2026-12-03). Use `Net.is_peer(pid)` (a real network endpoint) and `Net.is_bot(pid)` (a --bot test client). Labs run the host as peer 1, so they can't catch this: test with `--server` + a `--join` client without `--bot`.
- **Ports:** each session or agent uses its own `LAB_PORT` (7800-7899). Never use 9960-9980, which prod uses, or 7900-7910, which are reserved for a dev room manager.
- **Gameplay clips (the pre-match screen):** `LAB_PORT=7829 tools/clips.sh` re-records the stale ones (`--all`, `--mode=a,b`, `--sheet`; `--gpu` on a PC with a real GPU). Files go to `clips/` (gitignored; `tools/pack.gd` ships them in content.pck). Per-mode settings and `rev` (bump it when a mode looks or plays differently): `scripts/clips.gd`. Player: `show_mode_clip()` in `scripts/ui/level_clip.gd`. Lab: `clip_present`.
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
- **Flake pass 2026-12-05** (each run 10-20+ times after the fix, 4-5 at a time on loaded cores):
  - `casino_spectacle` (bj_paid_right ~1 in 7, worse on some days): **lab bug**. It called a hand dealt only on phase "play"; a dealer blackjack (the peek goes straight to "dealer") or a player natural ("play" lasts one tick) never showed it, so the lab bet a second hand and checked one hand's pay against two hands' chips. The table paid both hands right every time. The lab now takes any dealt hand and checks the pay against the chips at the deal (forced dealer-blackjack and natural shoes pass too).
  - `sentai_foot`: **game bugs**, never CPU load (the limit is game time). Hero bots walked straight at a kaiju behind a block and _steer turned them back and forth against the wall for good; now `_route` (game.gd) walks round the blocks by the streets. And footprints up to 3.8 m left 0.6 m alleys, narrower than a body: a launcher could knock the small kaiju into the middle of a block nobody could walk into (a wide building now sits further out from its block centre: every alley >= 1.2 m, same sizes and draws). Side effect: hero bots now reach the kaiju, so in bot-only matches the heroes do better in phase 1; `sentai_city` (the kaiju alone with the city) now idles the heroes (it flattened 2-7 buildings in 25 s instead of 12 and sometimes lost). Watch Sentai bot balance.
  - `kart_items` (floatie / gnome, 3 of 16 in the old parallel logs): **lab**, most likely: two karts grab an item box off the start line and a CPU kart's autopilot uses what it rolled (a horn can blast the gnome off the road). The lab now empties everyone's item, roll and shield between tests. Not reproduced here (12/12 before, 16/16 after), so keep it on the SERIAL list and watch it.
  - `ys_big` / `ys_match` "printed no LAB line": that was the engine crash fixed in ff763b6 (bots reading freed items), not a timeout; no failure since in 13 parallel runs. 112 s on a loaded machine.
  - `game:critter_court`: `critter_balance` took 411 s on a loaded machine against check_game's 400 s per-lab timeout (**CPU load**; check_game.sh now allows 800 s). `critter_match_16` failed once on one 25 s round: 8 v 8 can clear a side early, so that lab now allows one round down to 20 s while the match averages 40 s+.
  - `game:lawn_chairs` (lc_round12 / lc_overtime / lc_big): already fixed by 7c8347c on 2026-12-03; 0 failures in the 13 parallel runs since and 28 runs today.
- **`casino_dice`:** can exceed lab.sh's 240 s timeout on a loaded machine. It's on the parallel runner's SERIAL list, with `casino_load`.
- **Team-plan side effect:** with the team plan, labs that use lab-only bots (not in the roster) can end up with uneven teams (3v1 in cookout labs). Real games are fine.
- **Disconnect noise:** fixed 2026-12-03: per-frame client code uses `Net.my_id()` / `Net.am_server()` (0 / false once the peer is gone), not `multiplayer.get_unique_id()` / `is_server()`, which print "multiplayer instance isn't currently active" every call after a drop. The kick / votekick labs fail on any such line in a client log.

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

## Open questions
- Lunch Wars: BRI still weakest (25-38% across batches; bots may play a healer badly): fix bots or buff? BEA 75% of 12 in last batch: re-check before touching. Kart cards: crop grey corners? for the owner
- The lobby is capped at **12 players** (`Net.MAX_PLAYERS`, so 6 a side). The big paintball maps support 8 a side, but raising the cap affects every mode (Team LTW has 6 yards per team). Left at 12.

## Possible next work (not started; ask the owner)
- Game ideas the owner liked but hasn't scheduled: `docs/designs/idea_backlog.md` (Toilet of the Future).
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
