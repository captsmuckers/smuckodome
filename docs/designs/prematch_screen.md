# The pre-match screen: instructions, a clip, controls, settings, ready-up (design only)

**Owner request (2026-12-05):** "maybe we remove all the customization of the game modes from the vote menu and each
game mode has a pre-match 'lobby' where you can adjust the game-relevant settings. I'm picturing a Mario Party style
view before the mini game that shows instructions, an animated clip of the game playing, plus the option for making
settings changes as needed for like this worms style game."

**Clarification (same day):** "This pre-game screen is where they decide practice or real game, bots, maps, etc."
So this screen **replaces** today's pre-game (`scripts/pregame.gd`, the 30 s fly-over with READY / PRACTICE / MAP VOTE
chips). It is the one place where the group decides practice or the real match, bots, the map / track / cup and every
other per-mode option. The yard vote picks **the game only**.

**Owner answers (2026-12-05, second round), now in this doc:**
- **No fly-over backdrop** ("the gameplay example will be in a clip on screen"): a plain themed background (1.1, 2).
- **Practice is all or nothing** ("everyone practices or nobody; let the host pick it or a vote"): 1.4.
- **Decided as designed:** the start rules (1.3), host-only settings plus the everyone-votes MAP row with READY reset
  on game-changing settings (1.2, 1.3), settings remembered per server per mode plus RESET (4.4).
- **Still open:** the ~30-35 MB clip download (section 6). MORE = the how-to-play lines plus a RECORDS panel (owner).

**Owner rule changes after the design review (2026-12-07; review: smuckodome-shots/fable/REVIEW_v0252.md 2a), now
in this doc and built:**
- **Repeats are opt-out:** a game already played this session with unchanged settings opens on STARTING IN 10
  and starts by itself; anyone's HOLD stops it and gives the normal READY flow (1.3). A first play or changed
  settings use the normal READY flow.
- **AWAY:** whoever isn't READY when the match starts is AWAY: skipped for IT / kaiju, left out of the team
  balance, back in on their first input (1.6).
- **Settings changes never un-ready anyone:** the countdown is cancelled, the row flashes, and the countdown
  starts again at 10 s if its reason still holds (1.3).
- **Practice ends straight into the match** (MATCH IN 5); a host-only "Back to settings" goes back to the screen
  (1.4). The practice vote is a majority of the votes cast with at least 2 yes, one per screen visit (1.4).
- **The clocks:** soft clock 60 s, at zero the match starts (the not-ready are AWAY); no hard cap. The "most
  ready" 20 s clock only stops if the ready count falls to a third (1.5).
- **Visibility:** non-default settings are tags in the title bar; the SETTINGS tab gets a badge when a row
  changes (2).

**Status (2026-12-07): batch 1 (settings schema + store: scripts/prematch_settings.gd, prematch_store.gd) and batch 2a (the screen and flow: scripts/prematch.gd, scripts/ui/prematch_hud.gd, the RECORDS panel on the records store, scripts/records.gd via Net.request_records) are built; batches 2b, 3 and 4 are not.** Originally: design only. This is an approved exception to the diegetic-UI rule
(`smuckodome-diegetic-ui`: no screen text lines, info lives on machines). The owner asked for this one menu-style
screen. Everything else stays diegetic, and the screen keeps text short: a goal line, a scoring line and labels.

Reference: Super Mario Party's pre-minigame screen ("Sort of Fun"). It has the title at the top, a big gameplay clip
on the left, a goal line and a scoring line under it, a Rank Requirements button, a Controls panel on the right
(input icon + action name per row) and an **All Ready?** bar with player portraits that light up.

Sections: 1 flow, 2 layout, 3 the clip, 4 settings schema and every mode's settings, 5 migration and labs,
6 open questions.

---

## 1. Flow

```
YARD --vote picks the game--> PRE-MATCH SCREEN <------------- host's "Back to settings" ---------+
                                 |        |                                                     |
                                 |        +-- PRACTICE (host, or a vote passes): everyone in ---+
                                 |              host's Start match / a passed vote / the cap --+
                                 v                                                             |
          everyone READY, or host START, or the clock;                                         |
          a repeat: STARTING IN 10 by itself (HOLD stops it)                                   |
                                 |                                                             |
                           MATCH IN 5..1 <-----------------------------------------------------+
                                 v
       level builds with the final settings --> MATCH (not READY = AWAY) --> RESULTS --> YARD
```

### 1.1 What replaces what
- `game._state "intro"` (pregame.gd) becomes the **pre-match** state. **No fly-over** (owner: the clip shows the game):
  the screen sits on a plain themed background (theme.gd's dark panel colour with the mode's vote picture, blurred and
  darkened, as a faint texture). `scripts/flyover.gd` is no longer used before a match.
- pregame.gd's machinery is kept and renamed (`scripts/prematch.gd`): the ready set, the practice warm-up (cap,
  warnings, restart on the mode's own end, `practice_reset()`, IT turns put back, no pay or records), `replay_level`
  (same level, same teams), the map-switch reload, `--no-intro`, and the lab hooks.
- What changes: practice is still a group choice, but the host's call works at once and anyone can call a vote
  (1.4); the 30 s hard clock becomes a soft clock (1.5); the host's PRACTICE ON / OFF switch in the vote menu goes
  away (practice only happens when the host or a majority asks, so no switch is needed); the MAP VOTE row becomes
  the MAP setting (votable, 4.1).
- **The level is built once, when it's needed.** With no fly-over, nothing has to be on screen behind the panels, so
  map / level settings don't trigger reloads while people change them: the level builds with the settled values
  when practice or the match starts (the mode still loads as today, so game.gd's state machine doesn't change; a
  different MAP / LEVEL / TYPE is applied by the existing map-switch reload, once). The `PREVIEW_HOLD` preview reload
  goes away.
- **Bodies:** as built (2a), bodies are spawned as before but stand still behind the opaque screen (the modes all
  expect bodies after server_start; not spawning them would touch every mode). Voice: everyone hears everyone (as on the results screen).

### 1.2 Who changes settings
**Decided (owner, 2026-12-05).**
- **The host edits; everyone sees.** The host (`Net.host_id`) gets live controls on the settings panel; everyone else
  sees the same panel read-only, with the current value of each row. A row the host just changed flashes for 1 s for
  everyone, so a quiet change can't slip past.
- **The map is the exception: everyone votes on it**, as today (map_vote.gd: cards greyed by head count, RANDOM, the
  host's LOCK). In the schema that is a `votable` flag (4.1), so another row could be made votable later.
- **Suggest:** a non-host can click a read-only row to send a one-line "Ann wants ROUNDS: BEST OF 5" chip to the host's
  panel (a ping, not a vote; 10 s cooldown). Cheap, and keeps the host in charge without "shouting over voice".
- The server validates every change (4.3): only the acting host, values in range, legal for the head count.

### 1.3 Ready-up rules
**Decided (owner, 2026-12-05):** all ready → 5 s, more than half ready → 20 s, host START, bots count as ready, and
READY resets when a game-changing setting changes.

Each person's portrait shows one of three states:

| State | How | Portrait |
|---|---|---|
| **Not ready** | the default | grey |
| **READY** | {vote} (V / Y), or click READY | green, lit |
| **Bot** | bots always count as ready | dim, BOT tag |

- **Repeats are opt-out (owner, 2026-12-07):** a game already played this session with the same settings opens on
  **STARTING IN 10** and starts by itself. Anyone (not a spectator) can press **HOLD**: the countdown stops and the
  normal READY flow below takes over. Everyone readying during it starts the match in 5. A first play, or any
  changed setting, uses the normal flow.
- **Everyone READY** (people only; bots and spectators don't count) starts **MATCH IN 5..1**. An un-ready cancels it.
- **Most ready:** once more than half the people are READY, a **20 s** clock starts for the rest (shown as
  "STARTING IN 20" over the ready bar). One slow person can't hold six people on a menu. Once it runs it only
  stops if the ready count falls to **a third** (then it starts again the next time more than half are ready).
- **Host START** (a button only the host sees): MATCH IN 5..1 at once, ready or not.
- **Keys:** never Space or Enter for READY (the vote menu learned that: accidental presses). {vote} is the ready key, as
  it is in today's practice. Mouse: click. Pad: the menu convention (D-pad / stick moves focus, A presses, B backs out,
  LB / RB switch the right-hand tabs).
- **Settings changed after you readied (owner, 2026-12-07):** a game-changing row (map, team mode, rounds, bots)
  never un-readies anyone. It cancels any running countdown, the row flashes (and the SETTINGS tab gets a badge),
  and the countdown starts again at **10 s** if its reason still holds (everyone still ready, the host's START,
  the clock). Anyone who objects un-readies themselves. A repeat's STARTING IN 10 becomes the normal READY flow.

### 1.4 Practice: everyone or nobody
Owner: "Everyone practices or nobody. Let the host pick it or a vote." Practice is today's warm-up (the real level and
rules, the mode's own end restarts it, it pays and records nothing, the 5 min cap with 1:00 and 0:10 warnings,
`practice_reset()`, IT turns put back), for the whole group at once.

- **Going in:**
  - **The host** presses PRACTICE: everyone goes in at once (a 3 s "PRACTICE IN 3..1" so nobody is surprised).
  - **Anyone else** pressing PRACTICE starts a **practice vote**: a 15 s banner over the ready bar, "Ann wants
    PRACTICE", with YES / NO buttons (mouse, or pad focus + A). The caller counts as YES. It passes on a **majority
    of the votes cast with at least 2 yes** (bots and spectators don't vote): at once when more than half of the
    people say yes, else when the 15 s run out (or everyone voted). It fails early when it can't pass any more.
    **One practice vote per screen visit** (the host can still call practice). The host pressing PRACTICE during
    the vote passes it at once. PRACTICE sits next to the portraits, away from READY, so a misclick near READY
    doesn't raise a banner for everyone.
  - Going in clears every READY: the start decision is made fresh after practice.
- **In practice:** everyone is in the level, so the mode runs exactly as today's practice does (no benching, no
  partial rosters). The practice HUD keeps PRACTICE m:ss; the READY n/N chips go away (readying happens back on the
  screen), and the {vote} key in practice now means "vote to end practice" (below), so the per-mode {vote}
  give-ups that exist today (Deadline, Lunch Wars, Tower Wars) still apply.
- **Ending it (owner, 2026-12-07): straight into the match.**
  - **The host** picks **Start match** in the pause menu; **anyone** can call a **start-the-match vote** with {vote}
    (V / Y) or the same pause-menu item ("Vote: start the match"; more than half yes); **the cap** (5 min) ends it.
    Each of these runs **MATCH IN 5..1** in practice, then the same level reloads with the same teams and the real
    match starts at once (no second screen; everyone has just played the level).
  - **The host only** has **Back to settings** in the pause menu for the rare case: a 3 s "BACK TO SETTINGS"
    countdown, then the screen again with the same settings, everyone not ready, the clock reset.
  - "Back to the yard" stays (it ends practice for good). The vote is its own (prematch.gd `ep_*`), not the
    yard's end-match vote.
- **Settings during practice:** the host can't change settings while practice runs (the panel isn't on screen).
  Practice runs the settings that were current when it started; the host can change them back on the screen.
- **After practice the match starts straight away** (above); only Back to settings returns to the screen.

### 1.5 The clock and timeouts
- **Soft clock (owner, 2026-12-07): 60 s** from when the screen opens. Shown small in the corner, not as a big
  countdown. **At zero:** MATCH IN 5, then the match starts with the current settings; whoever isn't READY is
  **AWAY** (1.6). There is no separate hard cap (the clock can't be extended beyond the host's 30 s, so it would
  never fire).
- **The host touching settings** keeps at least 30 s on the clock (and on the 20 s clock) so the host isn't racing it.
- **Most ready:** 20 s (1.3). **Everyone ready:** MATCH IN 5. **A repeat:** STARTING IN 10. The clock pauses during
  practice (which has its own 5 min cap) and restarts at 60 s on Back to settings.

### 1.6 Late joiners and spectators
- **Joins while the screen is up:** a new grey portrait; the head count re-checks the settings (4.3: a map that no
  longer suits is greyed, AUTO rows re-resolve). A join does **not** cancel MATCH IN 5..1 (that would let a reconnect
  loop stall the start); the joiner enters the match through the mode's normal late-join rules.
- **Joins during practice:** they join the practice like today's late joiners, and come back to the screen with
  everyone else.
- **Joins during the match:** the mode's own late-join rules, unchanged (no screen).
- **Spectators** (the watch menu, `Net` audience that isn't a player) see the whole screen read-only, with no portrait
  and no READY; they are never counted.

- **AWAY (owner, 2026-12-07):** anyone not READY when the match starts is AWAY (`prematch.away`, `mode.is_away()`):
  - skipped for IT / kaiju (round_mode's IT pick puts AWAY people last; Sentai picks through it);
  - left out of the team balance: team and 1 vs All games reload the level once with a plan that balances the
    people who are here, the AWAY ones added last on the smaller side (no bot fill yet);
  - back on their first input (any button or a move): they just play from there.

### 1.7 The host is AFK
- The screen never *needs* the host: everyone READY starts the match, most ready shortens the clock, the hard cap
  starts it anyway, all with the current (remembered, 4.4) settings.
- **Acting host:** if the host hasn't pressed anything on the screen for 45 s *and* someone else tries to change a
  setting, the screen offers "Host is away: take over settings?" to that player. Accepting makes them the **acting
  host for this screen only** (`prematch.acting_host`), with a chip "SETTINGS: BOB (host away)". The real host
  touching anything takes it back. Lobby hosting (`Net.host_id`, `_pick_host`) doesn't change.
- **Host leaves:** `_pick_host` already passes the lobby host on; the screen follows `Net.host_id`.

### 1.8 Quick start
- **Defaults path:** the screen opens with the server's remembered settings for that mode (4.4), so in the common case
  nobody touches anything: everyone presses {vote}, MATCH IN 5. That's about 10 s from the vote to the match, the same
  as today's all-ready path.
- The host has **RESET** on the settings panel (back to the mode's defaults, not the remembered values).
- `--no-intro`, labs and `--short` skip the screen and use defaults plus any command-line values (4.3), as they skip
  the pre-game today.

### 1.9 After the match (optional, small)
The results screen could offer **SAME AGAIN** (a passed vote → back to this screen, same game and settings) next to
the usual return to the yard. Not needed for v1; listed so the state machine leaves room for it.

---

## 2. Layout

The SmuckoDome look (`scripts/ui/theme.gd`): chunky panels, black-outlined bold labels, yellow highlights, key chips
whose glyphs follow the last device (`controls.gd`). Designed at 1920x1080 (16:9) and scales with the HUD.
Safe-area margins as the HUD uses them.

```
┌──────────────────────────────────────────────────────────────────────────────────────────────┐
│  BACKYARD PAINTBALL                               TEAMS · MEDIUM · 2-16          1:12  ◷    │  title bar
├───────────────────────────────────────────────────────┬──────────────────────────────────────┤
│                                                       │ [ CONTROLS ] [ SETTINGS ] [ TEAMS ] │  tabs (LB / RB)
│                                                       │──────────────────────────────────────│
│                                                       │  CONTROLS              KB+M ▸ PAD    │
│              ▶  CLIP (16:9, looping, muted)            │  [LMB]   Fire                        │
│                 1056 x 594                             │  [RMB]   Aim down sights             │
│                                                       │  [ R ]   Reload                      │
│        HOW IT PLAYS  ·  THE MAP (kart, map modes)       │  [ C ]   Crouch / slide              │
│        (the clip / the track preview or map card)     │  [Shift] Sprint                      │
│                                                       │  [ Tab ] Scoreboard                  │
│                                                       │                                      │
├───────────────────────────────────────────────────────┤  (SETTINGS tab, host view)          │
│  ★ Paint everyone on the other team. Last team         │  MAP        ◀ CUL-DE-SAC ▶  3 votes │
│    standing wins the round.                            │  ROUNDS     ◀ BEST OF 3 ▶           │
│  ● Best of 3 rounds. Paint on a teammate costs you.    │  BOTS       ◀ FOLLOW YARD (ON) ▶    │
│                                                       │  TEAMS      ◀ AUTO BALANCE ▶        │
│  [ MORE: tips & rules ]                                │  [ RESET ]        Ann wants: 5 rnds │
├───────────────────────────────────────────────────────┴──────────────────────────────────────┤
│  ALL READY?   (☺)(☺)(☺)(☻)(☻)(☺)(B)           5 / 7 ready          [ PRACTICE ]  [ READY V ] │
│               green=ready  grey=not ready  B=bot      (vote: "Ann wants PRACTICE"  YES / NO) │
└──────────────────────────────────────────────────────────────────────────────────────────────┘
```

- **Title bar:** the mode name (META "name" / lobby GAMES), its tags (type, length, player range: the same tags as the
  vote tile), **every non-default setting as a yellow tag** ("BOTS: OFF"; non-hosts sit on CONTROLS and would miss a
  change otherwise), and the small soft clock. The SETTINGS tab gets a **badge** when a row changes while you're on
  another tab.
- **Background:** plain and themed (1.1), no fly-over.
- **Clip (left, about 55% width):** **HOW IT PLAYS** = the mode's video clip (section 3), always. **THE MAP** is a
  second tab **only where it adds something** (my call): for **kart** it's the kart agent's animated track preview
  of the selected track or cup (it follows the TRACK / CUP row); for the **map-vote modes** (paintball, later
  artillery) it's the selected map's card picture (`ui/levels/paintball_<id>.png`, the map vote's pictures), larger.
  If the kart preview component turns out to work on any level, paintball can switch to it later. Procgen modes get
  no MAP tab (the level is generated at start; a picture would be wrong). Modes with one map show only the clip.
- **Goal line (★)** = intros.gd `goal`. **Scoring line (●)** = a new card key `score` (one line: how you win and the
  one penalty worth knowing). It reads the current settings: "Best of 3" becomes "Best of 5" if the host changes it
  (token `{rounds}` etc., filled from the settings dictionary).
- **MORE** (the "Rank Requirements" slot) opens the full how-to-play card (the current Tab overlay,
  `hud.show_how_to_play`) over the clip: the `how` lines and the `tip`. Tab opens it too, as today.
- **Right panel, tabbed:**
  - **CONTROLS:** rows of [glyph] + action name. The data is a new card key `controls`: `[["{grab}", "Fire"], ...]`.
    The tokens are the same `{grab}`-style tokens the cards already use, so `controls.gd` turns them into the right
    key or pad glyph for the last-used device. A small KB+M / PAD switch previews the other device. Modes with
    device-specific layouts (Deadline's CoD layout, Tower Wars' cursor) list per-device rows (`"pad": [...]`).
  - **SETTINGS:** the schema's rows (section 4). The host sees ◀ value ▶ steppers (mouse, pad left / right); others see
    the value plain. Votable rows show vote counts and the voter's own pick framed yellow (as the map cards do).
    Rows the head count rules out are greyed with a reason ("NEEDS 6+"). A row's `help` text shows in a one-line
    footer when focused. Advanced rows fold under "MORE OPTIONS" (host only).
  - **TEAMS** (team modes only): two columns in team colours with names. The host can drag (pad: pick, then move) a
    person to the other team, or press SHUFFLE; AUTO BALANCE is the default. 1 vs All modes show "IT: ..." here (4.2).
    The artillery mode shows squad names here.
- **Ready bar (bottom):** portraits (`scripts/ui/portrait.gd`, already used on results) with the state ring (1.3)
  and the name on every portrait (so the grey ones holding things up are named), PRACTICE next to the portraits
  (the host: go now; anyone else: call a vote, then the YES / NO banner), "n / N ready", HOLD (a repeat's STARTING
  IN 10 only), the host's START, and READY ({vote} chip) at the far right.
- **Phone-width / small windows:** not a concern (PC game), but at 1280x720 the right panel drops to 40% and the goal
  lines wrap to 2 lines each, no more.

---

## 3. The animated clip

### 3.1 The options

| | Pre-rendered video per mode | Live SubViewport bots-only replay | Kart flythrough component |
|---|---|---|---|
| What | A 12-15 s looping Ogg Theora clip, played by `VideoStreamPlayer` | A second, client-side sim of the mode with bots, rendered into the panel | The kart agent's SubViewport camera path along a track |
| Shows real play? | Yes, real bots in the real mode, shot by a director camera | Yes in theory | No: the map only, no players |
| Cost on the client | Decoding one 480p Theora stream: trivial | A whole second copy of the mode, its physics and its bots on every client. Modes are server-authoritative and don't run client-side at all, so each one would need a local-sim path. Not feasible for ~28 modes | One camera; cheap |
| Cost to make | A recording pipeline (3.3), run unattended | Weeks per mode | Already being built (kart) |
| Survives an engine change (the owner may move to Unity with the art overhaul) | Yes: the clips are plain video | No | No |
| Goes stale | When the mode's look changes (re-record) | Never | Never |

### 3.2 Recommendation
**Pre-rendered Theora clips for HOW IT PLAYS; THE MAP tab only for kart (the kart agent's track preview) and the
map-vote modes (the map's picture).** The video shows how the game plays, which is the point of the Mario Party clip.
The kart flythrough component is reused in the kart TRACK / CUP row and THE MAP tab, not built twice. No fly-over
(owner).

**Fallback** when a mode has no clip yet: the vote tile's still picture (`ui/levels/<id>.png`) with a slow pan and a
small "CLIP SOON" tag. Add-on games built later get a clip from the same pipeline without extra work.

### 3.3 Does `--write-movie` work on the VM? Tested 2026-12-05: yes, slowly
```
godot --path . --resolution 640x360 --write-movie clip.ogv --fixed-fps 30 --quit-after 240 \
      -- --host --port=7781 --name=Shots --mode=paintball --no-intro --no-hud
```
- It records under the VM's desktop session (DISPLAY :0 / Wayland, the same way `tools/level_shots.sh` takes
  screenshots). `--headless` can't record (the dummy renderer has no frames).
- It opens a window like a `--screenshot` run (CLAUDE.md allows those). Movie Maker swaps in its own audio driver,
  so nothing plays out loud. Clip runs belong in unattended batches, never while someone is at the VM desktop.
- Output: Ogg **Theora video + Vorbis audio**, which Godot's `VideoStreamTheora` plays.
- The VM renders on **llvmpipe** (software): **52 frames in 117 s, about 0.45 fps at 1280x720**. `--resolution` did not
  set the movie size (it recorded 1280x720). The clip run must set the window / viewport size itself (a project
  override for the run, or `get_window().size` from the clip lab).
- Size at Godot's default quality: 718 KB for 1.7 s at 720p with audio, about 3.3 Mbit/s. Too big to ship as is (3.4).
- Movie Maker runs on virtual time (each frame = 1/30 s of game time, however long it takes to render), so slow
  rendering doesn't change the gameplay. That only holds if **everything runs in one process**: networked `--bot`
  clients (watch.gd, net_smoke) run on wall-clock time and would desync from the movie clock. So the clip run uses
  `--host` with **in-process bots** (bodies driven by the mode's `bot_input()`, the way labs and filler bots do it).
- Estimated time per clip at 854x480: about 1 fps → a 15 s, 30 fps clip (450 frames) plus warm-up takes 8-12 min.
  All ~28 modes take about 5 h: an overnight job, and normally only the stale few are re-recorded.

### 3.4 Format, size and where the files live
- **Spec:** 854x480, 30 fps, 12-15 s, a seamless-enough loop (a fade at the loop point), **no audio** (the screen plays
  the mode's music). Record at default quality, then re-encode with ffmpeg to Theora at about 600-700 kbit/s
  (`ffmpeg -i raw.ogv -an -c:v libtheora -b:v 650k -g 60 out.ogv`). Expected: **about 1.0-1.3 MB per clip, about
  30-35 MB for every mode.**
- **Not in git.** The repo is public and every re-record would add another 1 MB per mode to history forever (`.git` is
  already 178 MB). The clips go in `clips/` (gitignored). The repo commits only `clips/manifest.json` (4.5).
- **A separate `clips.pck`.** `tools/pack.gd` builds a second pack, `clips.pck`, from `clips/`. The client loads it
  after `content.pck` (`ProjectSettings.load_resource_pack`). Friends re-download it only when its hash changes, not on
  every release (if it lived inside `content.pck`, every code release would ship +35 MB). This needs the updater to
  handle a second pack; that's a migration item (5.1, batch 3). Until it does, the fallback still picture shows.
- **Backup:** the VM keeps the clips in `clips/`; a lost clip is just re-recorded.

**As built (batch 2b, 2026-12-07), replacing the spec above:**
- **640x360, 12 fps, 12 s, no audio, Ogg Theora at a 550 KB budget** (~330 kbit/s): about 0.5 MB a mode, ~14 MB for
  all 28. The owner asked about flipbooks (like the kart track sheets) to save space; measured on the same paintball
  frames, a WebP flipbook needs ~1.9 MB per 12 s for the picture Theora gives at ~0.5 MB (it can't go under ~0.85 MB
  even at its worst quality), because every flipbook frame is a whole picture and video only stores what changed.
  Comparison: `smuckodome-shots/clips/paintball_format_compare.jpg`. The flipbook format still exists
  (`clips/<mode>.sdclip`, `tools/clips.sh --format=webp`) and the player plays either.
- **Core Godot 4.7 still plays only Theora** (docs: "Playing videos"). H.264 / VP9 / AV1 need a GDExtension (a
  native build per platform); none is worth it at these sizes.
- **Shipping:** not in git (`clips/` is gitignored), and no separate `clips.pck`: `tools/pack.gd` puts `clips/*` into
  `content.pck` when the publishing machine has them. ~14 MB next to a ~330 MB pack that friends re-download whole
  on every release anyway isn't worth a second updater path yet. `tools/release.sh` warns when clips are missing or
  stale. The client exports also carry them (export filters), so a fresh install has them.
- **Recording:** every player is an in-process bot (the host and pretend players flagged `bot`, driven by the mode's
  `bot_input()` / own AI), `--fixed-fps 12` virtual time, drawing off during the warm-up. ~2-4 min a clip on the VM.
- Clip settings per mode: `scripts/clips.gd` (BUILTIN / ADDON tables, or META `clip` in an add-on), `rev` included.

### 3.5 The pipeline
- `tools/clips.sh [mode ...] [--stale] [--all]` runs the **clip lab** per mode: `--lab=clip --mode=<id> --clip-out=...`
  under Movie Maker at the spec size.
- **The clip lab** (`scripts/clip_lab.gd`, generic): fills the mode with N in-process bots (the mode's preferred clip
  head count, META `clip: {"players": 6, "seed": 0, "start_at": 20, "len": 14, "args": [...]}`). It skips the
  pre-match screen, lets the match run for `start_at` seconds of game time (past spawn and countdown), records `len`
  seconds and quits. The camera is a **director** that cuts between the action every 3-4 s: the spectator
  auto-camera (`scripts/spectator.gd`), or a mode's own `clip_shots()` list of camera poses when the auto-camera
  isn't flattering. No HUD, no name tags (`--no-hud`). Seed 0 (the classic level) by default so clips are stable.
- **Staleness:** `clips/manifest.json` stores per mode the `clip_rev` it was recorded at, the date and the commit.
  `clip_rev` is a number in META (or a `CLIP_REV` const on built-ins). An agent bumps it when it changes how the mode
  *looks or plays on screen* (a new map, a new main mechanic, the art overhaul). `clips.sh --stale` re-records every
  mode whose `clip_rev` is ahead of the manifest. Not a file hash: modes change daily and most changes don't show.
- **Release hook:** `tools/release.sh` prints the stale list (a warning, it doesn't block). The `clip_present` lab
  (5.3) fails when a *votable* mode has neither a clip nor a fallback picture.
- **Review:** the owner reviews a contact sheet (`clips.sh --sheet` writes a montage of 4 frames per clip), not every
  video.

---

## 4. Settings schema

### 4.1 The API
Every mode declares its settings once, as data. Built-ins: `static func settings() -> Array` on the mode script.
Add-ons: a META `"settings": [...]` key with the same shape (META is already the add-on's declaration point:
`registry.gd` REQUIRED keys, `card`, `players`, `length`).

```gdscript
## One row on the pre-match SETTINGS panel.
{
  "id": "rounds",                       # key in the settings dictionary; also --set=rounds=5 on the command line
  "label": "ROUNDS",
  "type": "choice",                     # choice | toggle | int | map | seed | team_mode
  "choices": [[1, "ONE ROUND"], [3, "BEST OF 3"], [5, "BEST OF 5"]],   # choice: [value, label]
  "min": 0, "max": 0, "step": 0,        # int only
  "default": 3,
  "help": "How many round wins take the match.",
  "applies": "match",                   # match: read at match start | level: needs a level (re)build
  "remember": true,                     # 4.4
  "votable": false,                     # everyone votes, the host can lock (MAP is true)
  "advanced": false,                    # folded under MORE OPTIONS
  "show_if": {"team_mode": "teams"},    # only shown (and only used) when another row has this value
  "fits": "fits_rounds",                # optional: a static func(value, players) -> "" | reason ("NEEDS 6+")
}
```

**Shared rows the framework provides** (a mode opts in with one line, e.g. `{"use": "bots"}`), so every mode gets
the same wording, defaults and validation:

| Shared row | Values | Who uses it | Where it comes from today |
|---|---|---|---|
| **MAP** | the mode's maps + RANDOM (+ ROTATION as default) | modes with several maps | map_vote.gd (cards, head-count fit, host lock, RANDOM roll) and the vote card's host DEFAULT MAP |
| **LEVEL** | GENERATED (default) / CLASSIC / SEED nnnnnn | procgen modes | LevelSeed (`--level-seed`, `--<p>-seed`); seed 0 = classic |
| **BOTS** | FOLLOW YARD / ON / OFF (+ a count where the mode supports it) | modes with bots | the bots agent's global setting and its per-match override hook |
| **ROUNDS** | best of 1 / 3 / 5 | round_mode games | `round_mode.ROUNDS := 3` (a const today) |
| **TEAMS** | AUTO BALANCE / SHUFFLE / HOST PICKS | team games | teams.gd auto-balance |
| **IT** | FAIR TURNS (default) / RANDOM / VOLUNTEERS | 1 vs All games | round_mode `it_turns` (fewest turns first) |

Then, in code: `mode.setting("rounds")` returns the value the server settled on (the schema default when there's no
screen: labs, `--no-intro`). Modes never read `ConfigFile` or the command line for these any more.

### 4.2 Every mode's settings
"Today" = exists now (vote card, flag or const). "New" = a sensible addition. Keep each mode to **at most 4 visible
rows**; the rest go under MORE OPTIONS. Parked modes (`lobby.PARKED`: Moving Day, Hot Tub Rally, Hose Down, Ready or
Not, Duck Duck Goose, and Poker / Blackjack, which are casino tables) get rows only when they come back.

| Mode | Settings (visible first) |
|---|---|
| **Cul-de-sac Cup** (kart) | **CUP / TRACK** (today: 3 tracks via the map vote + host default; the kart agent is adding cups: the row offers each cup and each single track, with the flythrough preview; votable). **CPU NEIGHBOURS** FILL TO 4 (today `CPU_FILL`) / FILL TO 8 / OFF, via BOTS. **YARD SALES** GENERATED / CLASSIC (today LevelSeed "Yard sales"). New: **LAPS** 2 / 3 / 5 (today `LAPS := 3`), **ITEMS** ON / OFF (advanced). |
| **Backyard Paintball** | **MAP** (today: 5 maps, vote + host default, head-count fit). New: **ROUND TIME** 60 / 90 / 120 s (today 90). Shared: ROUNDS, TEAMS, BOTS. |
| **Tower Wars** | **TYPE** FREE-FOR-ALL / TEAMS (today: picked on the vote card, `towers:ltw` / `towers:tltw`; AUTO = teams from 4, as now). The settled type reloads the other mode if needed (`applies: level`). New: **STARTING GOLD** normal / rich (advanced). Races stay a per-player pick in the match (owner: unique races, no clock). Shared: TEAMS (show_if type = teams), BOTS. |
| **Lunch Wars** | New: **MATCH LENGTH** 15 / 20 / 30 min (today `MATCH_TIME` 20 min). **HERO PICK** time 45 s (today `PICK_TIME`; advanced). Shared: TEAMS, BOTS (the 3v3 bot matches show bots already play it). Heroes stay a per-player pick at the lockers. |
| **Elevator of Doom** | New: **FLOORS** 6 / 10 / 14 (today `FLOORS := 10`). Shared: BOTS. |
| **Fire Wars** | New: **ROUND TIME** 60 / 90 / 120 s (today 90). Shared: TEAMS, BOTS. |
| **Duct Tape Bridge** | Shared: TEAMS, BOTS. (New rows only if the mode has a natural knob, e.g. build time.) |
| **Tug of War** | New: **ROUND TIME** 50 s / 90 s (today 50). Shared: ROUNDS (if it's best-of), TEAMS. |
| **Neighbor Siege** | New: **ROUND TIME** 2 / 3 / 5 min (today 180 s). Shared: TEAMS, BOTS. |
| **DEADLINE** | **PERKS** SHUFFLED / CLASSIC (today `--deadline-perks`, shuffle on by default). **LEVEL** (procgen). New: **FILL SQUAD** with bots to 4 (today on, via BOTS), **STARTING HOUR** 9 AM / 1 PM (advanced). |
| **SENTAI vs KAIJU** | **LEVEL** (procgen). New: **FILL SQUAD** to 6 (today `FILL_TO`, via BOTS), **KAIJU** FAIR TURNS / VOLUNTEERS (shared IT). |
| **The Floor Is Lava** | **LEVEL** (procgen, today `--fil-seed`). New: **FLOORS** 7 / 10 (owner asked for a 10-floor tower; today 7). |
| **Yoga Ball Sumo** (bumper) | **LEVEL** (procgen). Shared: ROUNDS, BOTS. |
| **Critter Court** | **LEVEL** (procgen, mirrored cover). Shared: ROUNDS, TEAMS. |
| **Mow Your Stripes** | **LEVEL** (procgen). Shared: TEAMS. |
| **Grandma's Nap** | **LEVEL** (procgen). Shared: IT (who plays Grandma), ROUNDS. |
| **JUST A LAMP** (prop hunt) | **LEVEL** (procgen). Shared: IT (seekers), ROUNDS. New: **ROUND TIME** 90 / 120 s. |
| **Driveway Avalanche**, **Fuse Box** (1 vs All / FFA) | Shared: IT where 1 vs All, ROUNDS. |
| **Big Rick** (co-op) | Shared: BOTS. New: **DIFFICULTY** EASY / NORMAL / HARD, if Big Rick's HP / damage are tunable. |
| **Lawn Chairs, Patio Panic, Sprinkler Jump, Yard Sale, Bucket Brigade, Cookout Line, Driveway Hockey** | Shared: ROUNDS (+ TEAMS for the team ones). Nothing else until someone asks. |
| **Artillery** (docs/designs/artillery_workshop.md) | **SCHEME** STANDARD CONTRACT / ROCKETS & FRAGS / SCAVENGER / FORTRESS / BLITZ (section 10; one row picks a tested rule set). **MODE** AUTO (FFA up to 6, teams from 7) / FFA / TEAMS. **TEAM SIZE** AUTO / 3v3-6v6 (show_if MODE = teams). **FILL WITH BOTS** = the shared BOTS row (FOLLOW YARD / ON / OFF, 4.2.7). **MAP** (10 maps, votable) and **LEVEL** (generated / mirrored). Advanced (the host's tweaks): TURN TIME 30-90 s, HP, SQUAD SIZE, CRATES, SUDDEN DEATH (rising tide after N rotations / OFF), MIRRORED MAP. The TEAMS tab shows team names (the pennant vote, 4.2.6) and squad names (4.4). **This screen replaces the workshop's diegetic "contract board" in the yard (section 10):** the artillery doc should point here. |

### 4.3 Server side: one owner, validated, synced
- **`scripts/prematch.gd`** (server) holds `values` for the loaded mode. On open it fills them in this order (later wins):
  schema default → the server's remembered value (4.4) → command-line values (`--set=id=value`, plus the old flags
  as aliases: `--pb-map`, `--track`, `--deadline-perks`, `--fil-seed`, `--level-seed`, `--team-size`, so labs and
  scripts keep working).
- **Changes** arrive as `pregame_ask("set:<id>:<value>")` (the existing RPC path, `game.pregame_ask`). The server
  checks: the sender is the host or acting host (or the row is votable: then it's a vote); the id is in the schema;
  the value is in `choices` / range; `fits(value, players)` passes; `show_if` holds. Rejected changes are dropped and
  the client's panel snaps back on the next sync.
- **Sync:** the HUD dictionary carries `prematch: {mode, values, votes, ready, acting_host, clock, practice_vote}` (the
  pregame HUD key already works this way). The schema itself isn't sent: every client has the scripts.
- **Head count changes** (join, leave): rows with `fits` re-check; a value that no longer fits
  falls back to AUTO / the default and the row flashes "CHANGED: NEEDS 6+".
- **Level settings** (MAP, LEVEL, TYPE, anything `applies: level`) are applied by the existing reload path: when the
  match (or practice) starts, if the settled level differs from the one the mode loaded with, the mode reloads on it
  once (today's map-switch path, same teams). No preview reloads while the vote runs (`PREVIEW_HOLD` goes away).

### 4.4 What is remembered
**Decided (owner, 2026-12-05):** per server, per mode, plus RESET.
- **Remembered per server, per mode** in the server's own `user://prematch.cfg` (`[paintball] rounds=5`). Moving it
  off the host's `settings.cfg` (`[host] map_<mode>`, `practice`) means the dedicated server keeps the group's
  choices whoever hosts that night. Migration: the first time a host connects and the server has nothing for a mode,
  the host's old `[host]` values are imported once.
- **Remembered:** rule rows (ROUNDS, ROUND TIME, LAPS, FLOORS, PERKS, SCHEME, MODE, BOTS, TEAMS policy, IT policy,
  DIFFICULTY), and MAP / CUP as a *default* (ROTATION unless the host set one, as the DEFAULT MAP does today).
- **Not remembered:** a SEED (one-off: you typed it to replay a level), team assignments (per match), the map *vote*
  result (the next screen starts from the default again), anything head-count-dependent (stored as AUTO).
- **RESET** returns to the schema defaults and clears the remembered values for that mode.

### 4.5 The settings in the HUD, results and Hall of Fame
Non-default settings show as small tags under the title in the match intro and on the results card ("BEST OF 5 ·
SEED 41207"), so a screenshot says what was played. A remembered SEED can be copied from the results card.

---

## 5. Migration

### 5.1 Order of work, with agent batches
Batch sizes are agents working at once. Each batch ends with `tools/test_changed.sh` plus the new labs, then a merge.

1. **Batch 1 (1 agent): the schema and the server store.** `settings()` / META `settings`, the shared rows, `mode.setting()`,
   `prematch.cfg` + the one-time import, `--set=` and the old flags as aliases, validation, HUD sync. No UI yet: the
   values are visible in `--lab` logs. Labs: `prematch_settings_sync`, `prematch_settings_reject`,
   `prematch_settings_remember`, `prematch_settings_fit`.
2. **Batch 2 (2 agents in parallel):**
   - **2a, the screen and flow:** pregame.gd → prematch.gd (keep its machinery), the screen UI (`scripts/ui/prematch_hud.gd`,
     replacing pregame_hud.gd), ready rules, the group practice (host call, practice vote, end-practice vote, the
     cap, everyone back to the screen), soft clock, acting host, joiners, spectators, pad navigation. Coordinate with
     the rename agent's practice pause menu ("Back to the pre-match" replaces "Start match").
     Labs: `prematch_ready`, `prematch_most_ready`, `prematch_practice_host`, `prematch_practice_vote` (fails early,
     one per visit, passes on the votes cast with 2 yes), `prematch_practice_return` (Back to settings; the vote
     straight into the match), `prematch_join`, `prematch_afk`, `prematch_net` (a real `--join` client: sees a host
     change, readies, votes practice, votes to start), `prematch_pad` (the whole screen with pad events only),
     `prematch_repeat` (STARTING IN 10, AWAY, back on input), `prematch_hold`, `prematch_away` (team balance without
     the AWAY), `prematch_restart` (a setting change restarts the countdown at 10, nobody un-readied). The old
     `pregame_*` labs are renamed or rewritten, not dropped.
   - **2b, the clip pipeline:** `scripts/clip_lab.gd`, `tools/clips.sh` (`--stale`, `--all`, `--sheet`), the ffmpeg
     step, `clips/manifest.json`, `clips.pck` in `tools/pack.gd` + the client loading it + the updater fetching it, the
     VideoStreamPlayer panel with the still-picture fallback. Pilot: 3 clips (paintball, kart, FIL). Lab:
     `clip_present` (every votable mode has a clip or a fallback picture; the manifest has no unknown modes).
3. **Batch 3 (4 agents in parallel): port the modes' settings.** Each one writes the rows from 4.2, the card's new
   `score` line and `controls` rows, a META `clip` block and `clip_rev`, and one `<mode>_settings` lab check
   (a non-default value really changes the game).
   - 3a: map modes: paintball, kart (with the kart agent's cups + flythrough; MAP/CUP row), map_vote.gd folded into the
     MAP row.
   - 3b: Tower Wars TYPE, Lunch Wars, the old team modes (fire, bridge, tug, siege, elevator).
   - 3c: procgen LEVEL row for the 8 procgen modes, Deadline PERKS, FIL FLOORS, Sentai.
   - 3d: round_mode ROUNDS + IT for every add-on; the BOTS row wired to the bots agent's per-match hook.
4. **Batch 4 (1 agent): clean up the yard vote board** (5.2), DESIGN.md (the pre-game section and each mode's
   "Which map" paragraphs), docs/HANDOFF.md, the artillery doc's section 10.
5. **Overnight:** `tools/clips.sh --all` on the VM (about 5 h), then the owner looks at the contact sheet.

The artillery mode, when it's built, uses the schema from the start (no contract board).

### 5.2 What leaves the yard vote menu (`scripts/ui/vote_menu.gd`)
- The host's **PRACTICE ON / OFF** button (`_practice`; practice now only happens when the host or a vote asks).
- The host's **DEFAULT MAP** button (`_d_map`, `map_default:` asks; it becomes the remembered MAP value).
- The **TOWER WARS FREE-FOR-ALL / TEAMS** picker on its card (`_d_types`, `towers:ltw` / `towers:tltw`). The tile
  votes for TOWER WARS; TYPE is a setting. `--mode=ltw` / `tltw` still work.
- **Stays:** tiles, filters, search, length / type / range tags, the VOTED row, Random, the host's Start now, the
  details card's picture and goal line. The vote picks a game and nothing else.

### 5.3 Labs to add (summary)
Settings: `prematch_settings_sync`, `_reject`, `_remember`, `_fit`. Flow: `prematch_ready`, `_most_ready`,
`_practice_host`, `_practice_vote`, `_practice_return`, `_join`, `_afk`, `_net`, `_pad`. Clips: `clip_present`. Per mode:
`<mode>_settings`. Vote board: update `vote_towers`, `pad_vote`, `vote_override` for the removed controls.

---

## 6. Open questions for the owner

Answered 2026-12-05: host-only settings plus the MAP vote; practice all or nothing (host or vote); the start rules;
remembered settings. Still open:

1. **The "Rank Requirements" slot:** is a MORE button with the full how-to-play card enough there? Or do you want extra
   per-mode info: your best score, the Hall of Fame record, or last match's MVP?
2. **Clips:** the files are kept out of the public repo and shipped as a separate download (`clips.pck`, about 30-35 MB,
   fetched only when the clips change). Is that download size OK for friends?
