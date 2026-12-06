# SmuckoDome
*Smuck Happens.*

![SmuckoDome menu](docs/menu.png)

A wobbly physics party game. One cursed neighborhood, lots of short modes.
Built with Godot 4.7 (Jolt physics), everything defined in GDScript text files.

## Play
1. Grab the latest build from **[Releases](../../releases/latest)**:
   - Windows: `SmuckoDome-windows.zip` (run `SmuckoDome.exe`; if Windows warns about an unknown app, click *More info* then *Run anyway*)
   - Linux: `SmuckoDome-linux.zip` (run `SmuckoDome.x86_64`)
2. Type the server address your friend gave you into **Server**, press **Refresh**.
3. Join a server or start your own. You land in **the yard**; press V (Y on a controller) to vote for the next game.

You only download once. When the server gets new mini-games, the game updates itself.

Controls: WASD / left stick move (relative to the camera), mouse / right stick camera, Space / A jump,
left click / RT grab (tap: pick up / place, hold: hang on), right click / RB slap or throw (hold to throw further),
Q / LT turn what you carry, E / X interact (get in / out of vehicles), Shift / LB sprint,
Tab / Back how to play, Esc / Start pause. Vehicles: W/S or RT/LT gas/brake, A/D or stick steer.
Every game and menu works on a controller (any slot, any brand Godot maps). All rebindable in Settings > Controls.

## Modes
Each mode is built around a different verb, and most are co-op: work together, blame each other.
See **DESIGN.md** for the full re-assessment of every idea (what was merged, cut, or parked).

| Mode | Verb | Goal |
|---|---|---|
| The yard | hang out | A toy yard: go-karts in the garage, helium balloons, paint markers, a foam rocket launcher, a leaf blower, a trampoline, a basketball hoop, bowling, cornhole and tin cans to knock down. Vote from the vote menu. |
| Moving Day | carry (co-op) | Get everything into the truck: furniture, a cake, and sleeping Grandma (don't wake her). |
| Elevator of Doom | balance (co-op) | 20 floors. The platform tilts toward the weight, so spread out. Fallen players throw pies. |
| Bomb Squad | throw/dunk (co-op) | Bombs fall on a birthday party. Dunk them in the pool. Hot hands: pass it on. |
| Fire Wars | spray (teams) | RED vs BLUE houses: throw molotovs at theirs, hose your own fires, hose their throwers. Catch the cats. |
| Duct Tape Bridge | build (teams) | RED vs BLUE: carry junk from a shared pile, the ghost snaps it into place, Use tapes it. Whole team + grill + cooler at your BBQ first. The drain keeps rising. |
| Hot Tub Rally | crew race (teams) | RED tub vs BLUE tub down a hill, best of 3. One driver each; the crew paddles on the STROKE beat. Shove your crewmates overboard. |
| Tug of War | pull (teams) | RED vs BLUE over a mud pit. Heave on the drum beat together, soak them off the rope with water balloons, tape it to your stump. Trucks in the final round. |
| Neighbor Siege | launch (teams) | Snap a hut together round your tower, then take the GUNNER post: the stick slides the landing ring onto their tower, jump fires (the bucket reloads itself; heavy, fast junk does more damage). Spend allowance on one-shot specials (watermelon, bowling ball, wind-up robot, THE TOILET) and team upgrades (brick patch, quick reload, spiked junk); BRACE your hut. Catch incoming junk. Knock their tower from 100 HP to 0. |
| Lunch Wars | tech war (teams, 15-20 min) | Pick a toy box, upgrade it, send armies down two lanes, build towers from the team pot. Break into their clubhouse, steal their LUNCH and carry it to your picnic blanket. Bots fill empty slots. |
| Line Tower Wars | tower defense (free-for-all, ~18 min) | Your own backyard: build gadgets (sprinklers, ball launchers, BBQs, kiddie pools, trampolines) to maze the pests; send pests to the next yard to raise your income. Last yard standing wins. |
| Team Line Tower Wars | tower defense (teams, ~15 min) | RED vs BLUE rows of backyards, shared flamingo lives, sends across the street, HOA chip-ins for team upgrades. |
| Cart Derby | ram (free-for-all) | Carts and mowers on a garage roof. Wrecked players throw pies. |

### SMUCKO'S, the basement casino
- Down the cellar doors in the lobby: slots, pachinko, roulette (bet by standing on a giant mat), craps with dice you
  throw, Grandma's blackjack, the Big Spin, a snail derby on the bar, a human peg drop, karaoke and a prize counter.
- **Earl's bar**: drinks make your character drunk (wobbly walking, slurred voice for everyone, wobbly screen just for
  you). Settings > Video > Screen effects (Full / Reduced / Off) turns the screen part down. It wears off, and it
  never follows you into a match.
- **Casino chips**, not Smuckbucks: 1,000 free a day (once you've finished a match), a pity stack if you go bust.
  Chips buy drinks and casino-only wearables at the prize counter; the night's High Rollers get a small capped
  Smuckbucks prize at 6 AM. You can never lose a Smuckbuck in the casino. Details: DESIGN.md (lobby) and
  docs/designs/casino.md.

### Smuckbucks and the mirror shop
- Every finished game pays everyone who played: +10 for playing, +30 for a win, +20 per award, +10 per shame award,
  +5 for every minute past the first two (up to +100), and an MVP bonus (one per team in team games; DESIGN.md "Payouts").
  New players start with $150. The coin count shows top-right in the lobby.
- The mirror booth in the lobby is the shop: Body (free character picks), Hats, Face, Back, 37 wearables
  (`scripts/cosmetics.gd`, models in `models/wear/`). Try things on for free (only you see it), buy, wear, take off.
  Wearables ride the head / torso bones, so they move with every animation. `--lab=fitting --fit=head|face|back`
  lines up dummies for a screenshot when tuning a fit.
- **Saved on the server** that hosts the lobby, one file per player in `user://wallets/` (on Windows:
  `%APPDATA%\Godot\app_userdata\SmuckoDome\wallets`). Keyed by a random profile code each game makes the first
  time it runs, not by name. Settings > Profile shows the code so players can move to a new PC or survive a reinstall.
  Updates never touch wallets, and items removed from the catalog stay owned.
- **Backup on the player's PC:** after every change the server sends the player a copy of their wallet signed with
  the server's key (HMAC-SHA256), kept in `user://wallet_backups/`. If the server loses a wallet (or is restored
  from an older backup), the player's copy restores it on their next join: it must carry a valid signature and a
  newer version number (`rev`) than the server's file. An edited copy fails the signature and is ignored.
  The key is `wallet_secret.txt` next to the `wallets` folder on the server: back up both together (the key only
  needs backing up once). Lose the key and the players' copies can't be checked any more.
- Host Here lobbies keep their own wallets on the host's PC; the real economy is the SmuckoDome server.

### Shared systems
- **Vehicles** (`scripts/entities/vehicle.gd`): cart, mower, office chair, bathtub, hot tub (4 seats), tow truck.
  Car-style: gas/brake (W/S, RT/LT), steer (A/D, stick), Jump = boost, Slap (right click / RB) = ram,
  Use (E / X) = get in (driver, or crew if taken) / out. Crew: Grab (left click / RT) = paddle (in sync = faster),
  Slap = shove a crewmate overboard. Big hits throw people out.
- **Grabbing** (`scripts/entities/player.gd`): a dot marks the screen centre (`scripts/ui/crosshair.gd`); grab reaches
  ~2 m (from your chest) toward it (a ring round the dot and a GRAB marker show the pick) and pulls the thing in.
  **Tap** grab (under 0.35 s) = it stays in your hands; a green/red **ghost** shows where a second tap sets it down (on
  the surface you look at, upright, stacked on what's there; Q / LT turns it 45 deg). Red (striped, an X on the dot)
  never drops it: a tap bonks and says why ("Blocked", "Too heavy", "No room", "Too far"). **Hold** grab 0.4 s while it's
  in your hands = drop it at your feet (a ring fills round the dot). Look up / down to lift / lower what you carry.
  **Hold** grab = hang on only while held; people, ropes and things too heavy for you are always hold-to-hang-on.
  **Throw**: hold Slap to wind up (0.6 s to full), a dotted arc and ring show the landing, let go to throw; grab during the
  wind-up cancels it. Tap = short toss. Hold grab as something flies at you = **catch** it. People: held up to 3.5 s (they
  mash Jump to wriggle free, then can't be grabbed for 2 s). All these numbers: the tuning block at the top of player.gd.
  The client sends press counters and its own press timings, so lost or late packets can't turn a tap into a hold.
  Bots/lab scripts that send no "r" stick keep the old hold-to-carry and instant throws (`p.throw_at(pos)` throws a held
  thing onto a spot). Mode hooks: `allow_place`, `place_plan(p, t)`, `on_placed(p, t)`, `on_catch(p, t)`, `on_grab(p, t)`,
  `on_release(p, t, thrown)`, `on_use_held(p, t)` (see `mode.gd`).
- **Fake lag** (`--fake-lag=120,25,2`: round-trip ms, jitter ms, loss %; `scripts/fake_lag.gd`): on a joining client every
  packet goes through a local relay that delays, reorders and drops it; on the host your own input is delayed by the
  round trip. Try every hands change at 120,25,2.
- **Duct tape** (`game.tape()`): hold something against something else, press Use (E / X); with a green ghost, Use sets it
  down there and tapes it to what it lands on ("place + tape"). Use again with nothing new to stick it to = rip the tape. Modes can make tape flex (`tape_flex_deg`) and snap when a one-end piece is overloaded (`tape_snap_load`).
- **Tools** (`tool` prop data, `mode.on_tool()`): held props with their own Slap action, like the hose.
  A mode's `prompt_for()` can start with `=` to replace the default "Throw" prompt for what you're holding.
- **Pies** (`mode.stock_pies()`, `splat` props): thrown junk that knocks people over. Used for heckler balconies.
- **Teams** (`mode.team_of()`, `team_spawn_data()`): balanced RED/BLUE with hats.
- **Lives / scores / rankings / spectator benching** in `mode.gd`. **FX**: boom, poof, splash, splat, fire, steam, tape (`scripts/fx.gd`; fire/steam/splash are GPU particle bursts).
  Props with data `"fx": "window" | "ground" | "wick"` carry live flames (health = intensity, state = soot); hoses draw a water stream.


## Controls
The camera orbits behind your character; you move relative to it. Everything is rebindable in Settings > Controls,
and on-screen prompts show the buttons for whatever you're using.

| | Keyboard + mouse | Controller |
|---|---|---|
| Move | WASD | Left stick |
| Camera / zoom | Mouse / wheel | Right stick / D-pad up, down |
| Jump (boost in vehicles) | Space | A |
| Grab (tap: pick up / place it at the ghost, hold: hang on) / paddle in the hot tub / press a world or casino button | Left click | RT |
| Slap / throw (hold to wind up, follow the arc) / ram / spray a hose | Right click | RB |
| Turn what you carry | Q | LT |
| Interact: get in / out of a vehicle, tape, rip tape, mirror | E | X |
| Sprint | Shift | LB |
| Crouch / slide (shooters) | C / Ctrl | B |
| Reload (shooters) | R | X (shared with Interact: tap reloads, Deadline's revive is a hold) |
| Aim down the sights (Paintball) | Right click or Q | LT (or RB) |
| Driving: gas / brake, steer | W/S, A/D | RT/LT, left stick |
| Vote (the yard) / practice vote (pre-game) / READY (practice) / agree to go back to the yard | V | Y |
| How to play (hold) | Tab | Back |
| Pause (also: mute players' voices, unstuck, report a bug) | Esc | Start |
| Text chat (Tab switches All / Team, Enter sends, Esc closes) | Enter | - (typing) |
| Team chat | Y | - (typing) |
| Push to talk (voice) | T (hold) | D-pad left (hold) |

**Menus on a controller:** the D-pad or left stick moves between buttons, A presses, B backs out (pause menu,
Settings, vote menu, mirror / shop; LB / RB switch tabs there). The main menu focuses the first JOIN on your first
press. In Settings > Controls, A on a binding then a button rebinds it (Back cancels); the same page sets mouse
sensitivity, controller look speed and invert look. Typing (your name, a server address, chat) needs a keyboard.

**Cursor games on a controller:** Tower Wars: the right stick moves a cursor (against a screen edge it pans), RT
clicks, RB cancels, D-pad left / right walks the command card and X presses it, LB switches send tier, R-stick click
comes back to your kid, L-stick click folds the YARDS board (B), Back holds Help. Deadline uses CoD's pad layout: RT fires, LT aims,
RB melee, LB throws toner, B grabs, X reloads / presses a button you aim at / revives (hold), Y swaps guns, L-stick click sprints. Lunch Wars: LT / X / B abilities, Y ultimate (LB + the button learns), D-pad picks an item and
R-stick click uses it, L-stick click recalls (in your yard: the shop, D-pad + R-stick click buys). Casino tables and
world buttons are aim-and-press: aim with the right stick, RT (or X) presses (in Deadline only X: RT fires).

A controller that isn't the first one the computer lists (a second pad, Steam's virtual pad, DS4Windows) works too.
Labs: `./lab.sh pad_coverage pad_vehicles pad_derby pad_menu pad_vote` (scripts/pad_lab.gd).

**Chat.** Recent lines fade in the bottom-left corner; the whole history shows while typing, and nothing you type moves
you or fires a bind. Names are in team colours in team matches. **Voice** is push-to-talk by default and proximity-based:
you hear people within ~28 m, from their character in 3D. Settings > Voice: push to talk / open mic (with a sensitivity
mark on a live level meter) / off; who hears you (people near you / your team only / both, team voice is flat, not 3D);
microphone; mic and voice volume; text chat on/off. An ON AIR mic shows bottom right while you transmit, and whoever is
talking is listed top right.

Solo players get double carrying strength so every mode can be tried alone.

## Watch bots (spectator mode)
Watch a match without playing, as a playtest or just for fun.

- **In the game:** main menu > **Watch Bots**: pick a game (or *The yard*, where the bots vote, play, come back and
  vote again; or *Random*) and 2-12 bots, then **Start watching**. The game starts a local headless server and the
  bots as background copies of itself and joins as a spectator; leaving (Esc > Leave server) or quitting stops them.
- **Watch friends:** tick **Watch only** (above the server list) before JOIN or Direct Connect: you join without a
  character and aren't counted for teams, rounds, votes or Smuckbucks.
- **From a terminal:** `tools/watch.sh [mode] [bots=6]` (no mode = the lobby; `random` = a random game;
  `--port=N`, `--short` for 15 s rounds, `--free-cam`). It opens one window; close it and the server and bots stop.
  Logs go to `/tmp/smuckodome_watch_<pid>/`. Same thing without the script: `godot --path . -- --watch-bots[=MODE] --bots=N`.

| Spectator keys | |
|---|---|
| Next / previous player | Q / E, Left / Right (pad: LB / RB) |
| Jump to player 1-10 | 1-9, 0 |
| Orbit / zoom | mouse / wheel (as usual) |
| Free camera on / off | F (pad: X) |
| Free camera | WASD (left stick) move, mouse (right stick) look, Space / Ctrl up / down, Shift fast |

How it works: spectators are kept in `Net.spectators`, never in `Net.players`, so no mode code counts them;
broadcasts go to `Net.audience()` (players + spectators). `--bot` clients vote in the lobby (`--bot-vote=ID`,
default random) and, in games with a `bot_input()` (every round-based add-on game) or their own AI (Lunch Wars,
Line Tower Wars, Team LTW), the server plays them with it. Code: `scripts/spectator.gd`, `scripts/watch.gd`,
`scripts/ui/watch_menu.gd`. Labs: `./lab.sh spectate spectate_teams spectate_rounds spectate_cycle`.

## Control lab
`./lab.sh` runs scripted scenarios headless and prints metrics. Control scenarios (turn, carry_box, carry_cake,
carry_couch, slap, throw, drive, tape) run in the lab mode. Grab scenarios play like a real client (taps, wind-ups,
camera aim): grab_tap (tap, carry, tap to place at the ghost), place_stack / place_wall (ghost on a crate / in front of a
wall), throw_tap / throw_full (distance, landing vs the arc's ring), grab_pick (aim picks the right box of 5), catch,
grab_player (hold + throw a person), carry_party (25 kg sandbag at real multiplayer strength). Grab overhaul phase A
(`scripts/modes/lab_hands.gd`, human input through the fake-lag queue, each prints "pass"): grab_lag_0 / _60 / _120 (200
taps kept at each lag preset), red_tap (100 taps on red, no drops), throw_lag (throw spread at 120 ms), carry_size, carry_class (weight classes),
aim_origin (ghost under the dot), bug_teleport, bug_cocarry, bug_fence, bug_sprint, bug_lob, bug_windup, bug_grip,
bug_player; shot_cand / shot_red / shot_drop set up crosshair screenshots. Mode scenarios run inside their mode: hose, hose_up (fires
put out), molotov (a throw over the fence lights a window, a dummy hoses it out), fire_wall (nobody crosses the fence), fire_1v1 / fire_3v3 (bots play a round), bridge, bridge_cantilever, bridge_idle (tape holds or snaps), bridge_place (snap placement), bridge_1v1 / bridge_3v3 (bot rounds), tub, tub_crew (solo vs paddling crew run),
tug (rope stability), siege / siege_solo / siege_aim / siege_ride / siege_load / siege_fort / siege_hut / siege_toilet / siege_robot (gunner, loading, huts, shop), siege_1v1 / siege_3v3 (scripted matches). Run it after touching player/vehicle/tape code. `./lab.sh tub_crew` runs one.

## Networking
The server simulates all physics; clients only send inputs and draw what the server sends.

### Text and voice chat
`scripts/chat.gd` and `scripts/voice.gd` live under the Game node on every peer; the server relays both.
- **Text**: reliable RPC to the server, which strips control/bidi characters, cuts to 120 characters, rate-limits
  (5 lines per 4 s), stamps the real name + colour and sends it to everyone (All) or the sender's team (Team).
  Join/leave lines are system messages. The client escapes BBCode before showing anything.
- **Voice**: mic -> muted "Mic" bus with an AudioEffectCapture (`scripts/mic.gd`, needs
  `audio/driver/enable_input=true`) -> 16 kHz mono -> 40 ms frames -> IMA ADPCM in GDScript (`scripts/voice_codec.gd`,
  323 bytes a frame, ~34 dB SNR on a test tone, every frame decodable on its own) -> server on **ENet channel 2**
  (unreliable_ordered, apart from snapshots/input on channel 1). The server relays each frame only to who should hear it:
  proximity = characters within 28 m (3D, faded by hand to 0 at 28 m); team = teammates anywhere (flat); both = the two.
  Fallbacks: lobby = proximity; results screen = everyone, flat; spectators without a character hear everyone flat and
  are heard by other spectators. Receivers decode into an AudioStreamGenerator per speaker with an 80 ms jitter cushion.
  You never get your own voice back; mutes are local. Servers, bots, headless and tool runs never open a mic.
- **Bandwidth**: ~8.1 KB/s payload, **~8.7 KB/s (~70 kbit/s) on the wire per speaker per listener** (measured by
  `./lab.sh voice_relay`; + ~0.7 KB/s IP/UDP headers). The server uploads that once per listener in range, e.g.
  3 people talking at once to 11 listeners = ~2.3 Mbit/s up; idle costs nothing.
- **Voice effects** (R.E.P.O.-style, listener side, zero extra bandwidth): each speaker's playback goes through an
  effect bus made at runtime (`Voice_helium` pitch 1.6, `Voice_panic`, `Voice_muffled` low-pass 600 Hz, `Voice_radio`
  300-3000 Hz + overdrive, `Voice_ghost` reverb + chorus, `Voice_zapped` phaser + lo-fi + pitch), all into the Voice
  bus. Server side, modes call `voice_effect(pid, name)` / `clear_voice_effect(pid)` or override the polled hook
  `voice_fx(pid) -> String` (default: eliminated / out of the round = ghost); the server sends the small table
  (reliable) when it changes and to every joiner. `voice_level(pid)` = recent loudness (RMS of the relayed frames,
  0 when silent; the test tone ~0.3), `voice_range_boost(pid, m)` = megaphone range, `echo_zone(centre, size)` = a
  room whose reverb only the 3D voice players hear. Characters bob a little while their voice plays. Settings >
  Voice > Voice effects off hears everyone dry.
- Tests: `./lab.sh chat_relay chat_block voice_codec voice_relay voice_fx voice_level voice_ron` (the network ones start their own headless clients;
  `--voice-test-tone` makes a client talk a 440 Hz tone, `--voice-mode=team|both` picks the voice mode).
  Screenshots: `--chat-demo`, `--voice-settings-demo`.

### Bug reports and UNSTUCK
`scripts/bugs.gd` lives under the Game node on every peer, like chat and voice.
- **Report a bug**: Esc > Report a bug, or F8 (`scripts/ui/bug_report.gd`). It has a category dropdown (where you
  are first, then The yard, Casino and each table, every game, then Controls, Physics, Voice, UI, Lag and Other) and a
  details box (2000 characters). The "Attached info" section is collapsed and shows exactly what gets sent: version,
  mode, position, held / knocked / vehicle flags, casino seat, camera pitch and override, ping, window size, OS, and
  your last 30 log lines and errors (`scripts/bug_log.gd`, a Godot `Logger`).
- **Server side**: a reliable RPC with one Dictionary, which the server validates by hand. It allows 24 KB at most,
  checks the types and that the category is in the list, strips control and bidi characters, and takes one report
  per 30 s per player (30 per connection at most). The server adds its own view (your position, velocity, on-floor,
  holds, the mode's `debug_summary(p)`, round and phase) and its last 30 log lines, then appends **one JSON line** to
  `user://bug_reports.jsonl`.
- **Lobbies under the room manager** send the line to the manager over loopback UDP (`{"op":"bug"}`, acked with the
  number). The manager writes it to `user://bug_reports.jsonl` and, on the server app, to `bug_reports.jsonl` next to
  `server.log`. The app's **Bug reports** tab lists the reports, shows the full one on click, and has Mark read and
  Open file. If the manager doesn't answer within 4 s, the lobby writes the line itself.
- The client shows "Thanks! Report #N sent" and keeps its own copy in `user://my_bug_reports.jsonl`. Nothing goes
  to any outside service.
- **Unstuck** (Esc > Unstuck): the server checks `mode.unstuck_allowed(p)` ("" or a reason that is shown to the
  player) and a 20 s cooldown. It then drops what you hold, frees you from anyone holding you, clears your knock-out
  and calls `mode.unstuck(p, mode.unstuck_point(p))`.
  - The default spot is your spawn spot (round games: `round_spawn`), moved onto solid floor with room for a body
    (`safe_spot`).
  - Modes override it: your own yard or patio, the casino stairs, the kart's last checkpoint, the bleachers behind
    the Fuse Box glass.
  - Your camera override is cleared, and a "Stuck (auto)" report is filed with the situation from before the
    teleport. A toast then offers to add a note (F8 within 60 s).
- Tests: `./lab.sh bugreport_send bugreport_forward unstuck_lobby unstuck_casino unstuck_tltw unstuck_fuse_box unstuck_siege
  unstuck_lunch unstuck_kart unstuck_patio unstuck_all`. Screenshots: `--open-bug-report`, `--open-pause`.

### The always-on server (room manager)
One machine runs the **room manager** (`--directory`). Friends type its address into the menu, see the lobbies,
join one or create their own (optionally with a password). Each lobby is a separate headless game-server
process on its own port, so lobbies can't lag or crash each other; empty ones close after 5 minutes.

| Port | What |
|---|---|
| UDP 9960 | room manager (lobby list, create lobby) |
| UDP 9961-9979 | one per lobby |
| TCP 9980 | content downloads (or put it behind an HTTPS proxy, see `server/windows/README-SERVER.txt`) |

```
tools/publish.sh "what changed"  # build, push, GitHub release (content.pck + zips) marked latest;
                                 # the server installs it next time it starts (--update-from)
tools/release.sh                 # just build: build/release/server (Windows server folder) + build/release/client
tools/deploy.sh SSH_HOST C:/SmuckoDome    # push a new content.pck; the manager picks it up in ~5 s
godot --headless --path . -- --browse=SERVER   # list lobbies from the command line
```

### Auto-update
All the game code (modes, levels, UI) is a **content pack** (`tools/pack.gd`, no export templates needed).
The server runs from it and serves it. When a friend's game sees the server has a different version, it downloads
the pack, checks its SHA-256, restarts and loads it (`scripts/boot.gd`, the one script that ships inside the .exe and
never changes). So **new mini-games only need a server update.** A friend's .exe only needs replacing for a Godot
upgrade or a new autoload. Lobbies refuse mismatched versions with a "restart to update" message; copies run
from source report version `dev` and are always allowed (for development).

### Other ways to run
```
godot --headless --path . -- --server --port=9960    # one bare game server, no lobbies
godot --path .                                       # menu (Direct Connect / Host & Play still work)
```

Other flags (after `--`): `--host` (host & play), `--join=ADDR`, `--name=X`, `--pass=X`, `--mode=moving|elevator|bombs|fire|bridge|hottub|tug|siege|derby|lab`,
`--short` (15 s rounds), `--bot` (a test bot; `--bot-vote=ID`), `--spectate` (watch only, `--free-cam`), `--debug` (status every 4 s), `--browse=ADDR [--create=NAME | --room=NAME]`,
`--menu-test=ADDR:PORT` (headless menu check), `--no-patch` / `--patch=FILE` / `--use-patch` (content pack loading).

## Layout
- `scripts/net.gd` connection + roster (autoload `Net`)
- `scripts/game.gd` entity spawning, snapshots, input routing, round flow
- `scripts/entities/` player (wobbly self-righting rigid body), prop (anything breakable), kinematic (moving obstacles)
- `scripts/modes/` one file per mode; `mode.gd` is the base class
- `scripts/build.gd` geometry helpers; levels are built in code

## Adding a mode
1. Copy a mode in `scripts/modes/`, extend `mode.gd`.
2. `build_static()` makes level geometry (runs on every peer, must be deterministic).
3. `server_start()` spawns props; `server_tick()` runs rules; `is_over()` / `results_text()` end the round.
4. Register it in `MODES` in `game.gd` and add a pad in `lobby.gd`.

## Credits
- Models, sounds and some music: [Kenney](https://www.kenney.nl), CC0. Details: `models/CREDITS.txt`, `audio/CREDITS.txt`, `audio/music.txt`.
- Music by Kevin MacLeod ([incompetech.com](https://incompetech.com)), licensed under
  [Creative Commons: By Attribution 4.0](https://creativecommons.org/licenses/by/4.0/). Every track, with its
  title and source, is listed in `audio/music.txt` and in the game under Settings > Credits.
- Which music plays where (menu, backyard, casino, each game): `scripts/music.gd`. Adding a track: docs/HANDOFF.md "Music".
