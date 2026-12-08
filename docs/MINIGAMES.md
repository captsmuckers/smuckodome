# The SmuckoDome mini-game kit

How to add a mini-game, whether you're a person or an AI (Claude, Gemini, Codex, a local model).
A mini-game is **one folder**, `games/<id>/`. Drop it in and the game is in the vote menu, gets a
how-to-play card, runs in the tests and ships in the next content update, with no other file to edit.

```
games/lawn_chairs/
  game.gd      the whole game: META (name, type, card) + the level + the rules
  level.png    the vote-menu picture (tools/check_game.sh takes it for you)
  *.ogg/*.png  optional extra sounds or textures, only used by this game
```

## Quick start

You need Godot **4.7.2** (`godot` on your PATH) and a copy of this repository.

```sh
tools/new_game.sh lawn_chairs "LAWN CHAIRS" "Free-for-all" "your name"   # makes a working example game
LAB_PORT=7899 tools/check_game.sh lawn_chairs                             # test it (headless bots)
```

`new_game.sh` copies `games/_template/game.gd`: a tiny but complete game (King of the Kiddie Pool).
Read it top to bottom (it's short), then replace the level and rules with yours. Run
`check_game.sh` often; when it says `READY FOR REVIEW`, hand it in (see the end of this page).

To see your game, take a muted screenshot. It closes by itself; never open a normal game window
on someone else's computer:
```sh
godot --path . --resolution 1280x720 -- --host --port=7899 --name=Me --mode=lawn_chairs --no-intro \
  --screenshot=/tmp/shot.png --shot-delay=4 --cam=0,14,16,0,0,0
```
`--cam=x,y,z,tx,ty,tz` places the camera and points it at a target. To play it for real, run
`godot --path . -- --host --mode=lawn_chairs`.

## The rules

1. **Only touch `games/<id>/`.** `check_game.sh` fails if anything else changed. If you need
   something new from the engine (a new prop behaviour, a new vehicle...), ask the maintainer.
   Don't edit core files.
2. **Best of 3, short rounds.** 30-75 s per round. The base class runs rounds, countdowns, scores
   and results for you.
3. **No new buttons.** Use the controls everyone already knows (below). Describe them with the
   placeholders in `card`, never with literal keys: players use keyboards *and* controllers, and can
   rebind.
4. **`build_static()` must build the same level on every computer.** Use no `randf()` there, and
   don't read player data. Random things (spawns, hazards) go in `setup_round` / `round_tick`, which
   only run on the server.
5. **Physics comedy over precision.** Things should get grabbed, thrown, knocked over and blamed.
   Bad luck and friends ruining your plan are features.
6. **Plays with 2 to 12 players.** Scale counts (chairs, targets...) with `players().size()`.
7. Stay original. Inspired by a party-game idea is fine; copying another game's names, characters,
   art or levels is not.

## META

```gdscript
const META := {
	"id": "lawn_chairs",           # = folder name, lower_snake_case
	"name": "LAWN CHAIRS",         # shown on the vote card
	"type": "Free-for-all",        # Free-for-all | Teams | 1 vs All | Co-op | Crews
	"quick": true,                 # short game: QUICK tag + filter in the vote menu
	"music": "party",              # optional: party | racing | tense | sporty | sneaky | casino (scripts/music.gd);
	                               # left out: by type (Teams -> sporty, else party); "long": true -> tense
	"players": [2, 12],
	"author": "Athena",
	"card": {                      # how-to-play card (on Tab, also during the pre-game)
		"goal": "One sentence: what wins.",
		"how": ["Three short lines.", "Use placeholders for buttons: {grab} {slap}.", "..."],
		"tip": "One funny line about ruining it for your friends.",
		"score": "Last one sitting takes the round. {rounds}. No seat: you're out.",   # pre-match scoring line
		                           # (~90 chars; {rounds} = the ROUNDS setting's label, BEST OF 3)
		"controls": [["{move}", "Keep moving"], ["{use}", "Sit"]],   # pre-match CONTROLS rows
		                           # ("controls_pad": the same for a pad, only if its layout differs)
		"team": "Free-for-all",
	},
	"settings": [                  # pre-match SETTINGS rows (docs/designs/prematch_screen.md 4.1); read with setting(id)
		{"use": "rounds"},         # ROUNDS 1 / 3 / 5 (round_mode round_count()); 1 vs All: also {"use": "it"};
		{"use": "bots"},           # procgen: {"use": "level"} + level_seed_for(prefix) (scripts/modes/round_mode.gd)
	],                             # left out: BOTS only. Add "<id>_settings" to labs (scripts/modes/round_settings_lab.gd)
	"shot_cam": "0,14,16,0,0,0",   # camera for level.png
	"labs": [],                    # extra headless tests you wrote (see Testing)
}
```

## Controls (what players can do)

| Placeholder | Keyboard / mouse | Controller | In the game |
|---|---|---|---|
| {move} | WASD | left stick | walk, relative to the camera |
| {jump} | Space | A | jump; boost in vehicles |
| {grab} | hold left click | hold RT | grab / carry; gas in vehicles |
| {slap} | right click | RB | slap; throw what you're holding where the camera looks; ram |
| {use} | E | X | interact: sit, get in/out, tape |
| {sprint} | Shift | LB | run faster |
| {drive} | W/S, A/D | RT/LT, stick | the whole driving line |
| {rotate} / {vote} | Q / V | LT / Y | turn what you carry / vote |
| {choose} | W/S | the stick | pick in a menu |
| {aim} | WASD | the stick | when movement aims something (a turret) |
| {camera} / {zoom} | the mouse / the wheel | right stick / D-pad | camera |

Never write key or button names yourself ("left click", "RT", "the stick"): use a placeholder. The text
switches live between keyboard/mouse and controller wording, in prompts, HUD lines, the how-to-play card
and announcements. Test the controller wording with `--pad` on a screenshot run.

On the server each player's input is `game.inputs[peer] = {"m": Vector2 move, "a": Vector3 aim,
"b": buttons}`. Button bits: 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake. Use these when a game
needs a special action, e.g. "press {use} on the chair to sit" means checking `b & 8` near the chair.
Track the previous value to catch the moment the button is pressed.

### Buttons on things (never floor pads)
No pads, mats or "stand here and press {use}" spots (the owner, 2026-11-29: "Pads are a terrible design across
the board"). When something is bought, switched, called or pumped, put a **world button** on the object and
let players aim at it and click (`scripts/world_buttons.gd`; DESIGN.md "World buttons"). In `build_static()`:

```gdscript
var at := Vector3(2, 1.1, -3)   # on the front face of your doorbell post, facing +z
buttons.add(self, "bell", self, WorldButtons.face(at, Vector3.BACK, Vector3.UP),
	{"label": "DOORBELL", "glyph": "DING", "round": true, "color": Color(1, 0.8, 0.2), "cooldown": 1.0})
buttons.led(self, "bell", self, WorldButtons.face(at + Vector3(0, 0.35, 0), Vector3.BACK, Vector3.UP), {"text": "0/3"})

func on_button(pid: int, bid: String) -> void:          # server: it passed reach, sight, team, rate
	if bid == "bell":
		add_points(pid, 1)
		buttons.set_led("m", "bell", "%d/3" % round_points.get(pid, 0))
```

- Options: `team` (only that team; others see it dark), `cooldown`, `hold: true` + `on_hold(pid, bid, dt)`
  (pump it while held), `size` (caps 0.22-0.35 m read well from the orbit camera), `round`, `glyph`, `color`.
- Optional hooks: `button_enabled(pid, bid)` (server: may they press it now?), `button_refused(pid, bid, why)`,
  `button_lit(bid)` and `led_text(lid)` (client: drawn from your synced state), `button_label(bid)`,
  `button_chip(bid, lit)` (the key chip under it: `"{use} buy $500"`).
- The engine masks the click: a {grab}/{use} that starts on a button never grabs, throws or reaches your own
  `b & 2` / `b & 8` checks. You get `on_button` instead.
- Bots and labs: `buttons.press(pid, "m", bid)` (returns "" or why not), `buttons.spot_for("m|" + bid)` (where to
  stand), `buttons.aim_at(pid, "m|" + bid)` (a held aim, for `on_hold`). The id "m" is your game's (the handler).
- LEDs and caps carry the information (price, cooldown, `2/3`): no sentence lines on screen.

## The round machine (scripts/modes/round_mode.gd)

Your game `extends "res://scripts/modes/round_mode.gd"`. Override what you need:

| Hook | Runs on | Use it to |
|---|---|---|
| `_init()` | everyone | set `round_time`, `cam_dist`, `cam_pitch`, `spawn_center` |
| `build_static()` | everyone | build the level (ground, walls, decorations) |
| `setup_round(n)` | server | reset props and hazards for round n (players were just respawned) |
| `round_tick(dt)` | server | the game; call `end_round([peer ids])` when the round is decided |
| `timeout_winners()` | server | who wins when the clock runs out (default: most `round_points`). Called once per round |
| `overtime_begin(tied)` | server | Free-for-all: the clock ran out with 2+ `timeout_winners()`. Return `true` to run your own sudden-death phase (raise the water, shrink the ring): the round goes on with `overtime == true` and no clock until one of `tied` is left in `alive_ids()`, you call `end_round`, or `OVERTIME_MAX` (20 s) passes. Default `false` |
| `overtime_pick(tied) -> Array` | server | the generic tie-break when there's no phase (or it ran out): `[the one of tied closest to overtime_center()]` |
| `overtime_center()` | server | the middle of your arena for `overtime_pick` (default `spawn_center`) |
| `recompute_target()` | server | optional: someone left mid-round; resize anything sized for the old head count (targets, quotas, chairs) |
| `bench_spot(p)` | server | where a benched player waits (a balcony, the lounge); default `null` = where they stand |
| `freeze_in_countdown(pid) -> bool` | server | frozen during the round countdown? (default `countdown_freeze`, which is `true`; hide-and-seek games return `is_it(pid)` so hiders can hide) |
| `round_spawn(pid, i)` | server | where each player starts a round |
| `round_lines()` | server | extra HUD lines |
| `extra_results()` | server | extra results lines and awards |
| `prompt_for(player)` | client | a context prompt like `"{use} Sit"` near something (or `""`) |
| `bot_input(pid, t)` | server | what bots press (make them try to play): `--bot` test clients, and the filler bots that BOTS ON (the yard's BOTS box, `scripts/bots.gd`) adds to every game so one person can play it. A game with its own filler adds it only when `preload("res://scripts/bots.gd").fill_ok()` and lists its id in `Bots.NATIVE` |
| `on_slap(a, b)`, `on_shove(a, b)`, `on_player_fell(p)`, `on_prop_fell(prop)`, `on_splat(prop, body)` | server | react to events |

Helpers: `end_round(ids)`, `add_points(pid, n)`, `round_points`, `round_n`, `round_left`, `players()`,
`everyone()` (peer ids), `pname_of(pid)`, `respawn(p, pos)`, `team_of(pid)` / `team_ids(t)` /
`team_players(t)` (Teams), `it_ids()` / `is_it(pid)` / `crowd_ids()` (1 vs All; the IT rotates every round,
2 ITs with 8+ players), `credit_helper(pid)` (1 vs All: a crowd member working for the IT made a tag),
`in_round(pid)`, `benched_ids()`, `sudden_death` / `overtime` (true during those), `game.announce(text, big)`,
`award(lines, dict, "Title: %s (%d)")`.

**Who's playing.** `everyone()`, `alive_ids()` and `crowd_ids()` list only the players in this round. Count
with them, not with `players()`: someone who joins **during play** is *benched* until the next round
(`p.eliminated` and `p.benched` are set, they go to `bench_spot(p)`, and their slaps don't knock or shove
players, so they can heckle but not decide the round). A joiner during the countdown plays. `end_round`
ignores benched and disconnected ids, and a player who leaves is purged from `round_points`, the round
wins and every winners list (`on_player_left(pid)` in the machine), then `recompute_target()` runs.

**Countdown.** `countdown_freeze` (default `true`): during the 3 s countdown every player is frozen
(`p.frozen`: no moving, jumping, grabbing, slapping) until GO. Set it to `false` or override
`freeze_in_countdown(pid)` if your countdown is part of the game.

**Ties.** A Free-for-all match tied on round wins after the last round plays **one sudden-death round**
between only the tied players (`sudden_death == true`, `round_n == ROUNDS + 1`, 60% of `round_time`);
everyone else is benched. Teams: a level series (1-1, 0-0) plays one sudden-death round with everyone.
Still tied: Free-for-all shares the win, Teams draws. `tie_round = false` turns it off. `setup_round(n)` runs
with `n == 4` for it, so don't index arrays by `n` without a clamp.

**Timeouts.** In Free-for-all a round never goes to "everyone still alive": 2+ `timeout_winners()` go to
your `overtime_begin` phase or to `overtime_pick` (closest to the centre). Elimination games should give
themselves a phase that guarantees an end (escalate the hazard) and return `true` from `overtime_begin`.

**Smoke test.** A Free-for-all match must end with 1 or 2 winners; 0 or 3+ fails `check_game.sh`.

Payout and team hooks (`scripts/modes/mode.gd`; the numbers are in DESIGN.md "Payouts"):
- Awards pay Smuckbucks: win 30, fame 20, shame 10. `note(pid, "Time pay", "pay:%d" % n)` pays exactly n
  coins and is not a title (no party points). Titles skip bots and ties go to whoever got there first:
  count stats with `bump(dict, pid)` (or `add_points`) rather than `dict[pid] += 1`.
- Every match pays for its length and names an MVP (one per team in Teams games). Override
  `mvp_score(pid) -> float` if "most award points" isn't who carried your game; set `pays_length = false` /
  `pays_mvp = false` in `_init()` if your game pays its own way with `pay:N` rows.
- Teams games: bodies are tinted in the team colour and a YOU ARE RED banner shows at the start. Override
  `home_dir(team, from) -> Vector3` (runs on every screen: use build_static data, not `teams`) to turn the
  camera toward that team's goal or base at the start, e.g. `return Vector3(side(team) * GOAL_X, 0, 0) - from`.

Formats:
- **Free-for-all**: winners are players. First to 2 round wins takes the match (ties: sudden death, above).
- **Teams**: RED vs BLUE, with hats on. `end_round(team_ids(t))`. First team to 2 round wins.
- **1 vs All**: all 3 rounds are always played, and the match is scored in **points**: a crowd win gives
  each winner 1, an IT win gives each IT `IT_WIN_POINTS` (2) and each helper who made a tag
  (`credit_helper(pid)`) 1. Who has been IT is remembered for the whole session (`it_turns`, by name, across
  all 1-vs-All games), so the fewest-turns player is picked first. If the clock runs out, the crowd wins by
  default; the IT has to *do* something to win (`end_round(it_ids())`).

## Textures and images (important)
Content updates ship your folder's raw `.png` files, but not Godot's imported versions. `load("res://games/<id>/x.png")`
works on your machine (the editor imported it) and fails on everyone else's. Load images with a fallback that reads the
raw PNG (`FileAccess.get_file_as_bytes` + `Image.load_png_from_buffer` + `ImageTexture.create_from_image`); see
`atlas()` in `games/blackjack/game.gd`. 3D models (`.glb`) are fine: `scripts/models.gd` already falls back.

## Building the world

Everything is built in code. Look at `games/_template/game.gd` and the built-in modes in
`scripts/modes/` (e.g. `tug_of_war.gd`, `bomb_squad.gd`) for real examples.

```gdscript
Build.box(self, size, pos, color)                  # solid box (ground, walls, platforms)
Build.cyl(self, radius, height, pos, color)
Build.ramp(self, width, length, rise, center, yaw_deg, color)
Build.fence_wall(self, size, pos)                  # wooden fence that also blocks
Build.surround(self, center, Vector2(half_x, half_z), seed)   # houses + trees around your yard
Build.model(self, "furniture/loungeSofa", pos, fit_size, yaw) # a Kenney model (looks only)
Build.collider(self, size, pos, yaw)               # invisible blocker to go with a model
Build.board(self, "TEXT", ground_pos, yaw)        # a real sign: board on posts, text on both faces
Build.banner(self, "RED BASE", ground_pos, team_color, yaw)   # team-coloured board on tall poles
Build.paint(self, "TEXT", pos, 96, color)          # text painted flat on the ground
Build.hint(self, "how-to text", pos)               # small floating text, only when you're close
```
Avoid big floating `Build.label` billboards: a field of text hanging in the air looks cheap. Name places with
a board or ground paint, explain things on the how-to-play card, and keep floating text for short hints that
only show up close. Prop `"status"` text is shown small and only up close too; a later state with a "!" in it
(an alarm like "!! BOOM SOON !!") shows from anywhere. `"status_far": true` always shows it,
`"status_near": 25.0` changes the distance.
Models: `models/<kit>/<name>.glb` (kits: furniture, suburban, food, nature, car, holiday, survival...).
The physics shape is always simple boxes and cylinders, and the model only sits on top.

Physics objects (server, usually in `setup_round`):
```gdscript
var chair = game.spawn("prop", Vector3(0, 1, 0), {"name": "Chair", "parts": [
	{"shape": "box", "size": Vector3(0.6, 0.5, 0.6), "color": Color.WHITE}],
	"mass": 6.0, "fragility": 0.0, "model": "furniture/chair"})
# other keys: "value" ($, shows a price tag), "bounce", "friction", "frozen", "nograb", "splat", "tool"
game.despawn(chair.eid)
give_vehicle(player, "mower", pos, yaw)   # cart, mower, chair, tub, hottub, movingtruck, towtruck
```
Sounds: `Audio.at("splash", pos)` (also boom, fire, grab, impact, oof, poof, slap, splat, steam, tape,
jingle...). Put your own `.ogg` files in your folder if you need new ones.

## Testing

`tools/check_game.sh <id>` is the gate:
1. Only `games/<id>/` changed.
2. `META` is valid and the game registers.
3. **Smoke test**: you plus 3 bots play the whole match headless (`--lab=smoke`). It must end and
   produce results.
4. Each test in `META.labs` must print `LAB <name> {...}` (and nothing with FAIL).
5. The lobby vote tests still pass.
6. No `SCRIPT ERROR` anywhere.
7. It takes `level.png`, if a display is available.

Write a lab for anything you tune: in `round_tick`, `if Net.lab == "my_lab": ...` script the bots, measure
things into `lab_m`, then `lab_report()` prints `LAB my_lab {...}` and quits. Make `bot_input()` actually
try to play (head for the goal, grab things), because the smoke test is only as good as the bots.

Always set your own `LAB_PORT` (7800-7999); the real game uses 9960-9980.

## Handing it in

- **Friends with GitHub:** fork, put your folder on a branch, run `check_game.sh`, and open a pull
  request. Include the check output and a screenshot.
- **No GitHub:** zip your `games/<id>/` folder and send it to the maintainer.
- **Overnight AI jobs:** see `jobs/README.md`.

The maintainer plays it, tunes it and merges it. Every server and client gets it with the next
content update, with no reinstall.
