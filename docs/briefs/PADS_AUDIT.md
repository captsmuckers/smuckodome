# Pads audit and replacement plan (2026-11-29)

The owner, 2026-11-29: "Pads are a terrible design across the board. Replace this everywhere."

A **pad** here is any interaction you trigger by *where you stand*: a painted disc, mat, ring or zone you walk
onto (then press {use}, or not even that), or a spot near an object where {use} works by distance alone, with no
aiming. The replacement is the casino pattern (`scripts/lobby/casino/buttons.gd`, `keypad.gd`, DESIGN.md
"Machine buttons"): chunky 3D buttons on the object, aimed with the crosshair, pressed with LEFT CLICK ({grab};
{use} also works), with the state on LEDs and signs on the object. No sentence lines on screen: the hover chip
("SEND GNOME" / "[LMB] press") is the only text the press needs.

This is a plan only. No game code was changed. Line numbers are from master at `1c30491`.

## Summary

| Mode | Pad kinds | Pad instances | Effort |
|---|---|---|---|
| Line Tower Wars | 2 (send pads; build by standing on a tile) | 6 send pads per yard (4-12 yards), every lawn tile | M (send S, tiles M) |
| Team Line Tower Wars | 2 (+1 borderline) (send pads, HOA pads; build on the square in front of you) | 5 per yard (up to 12 yards) + 4 per team | M |
| Neighbor Siege | 3 (+1 borderline) (shop, upgrades, gunner post; brace at the tower) | 8 + 6 + 2 (+2) | S-M |
| Fire Wars | 2 (molotov crate ring, cat lady pad) | 2 + 2 | S |
| Backyard Paintball | 1 (base bucket refill zone) | 2 per map, 5 maps | S |
| Elevator of Doom | 1 (DOOM buttons pressed by standing next to them) | 3 | S |
| Lobby / yard / casino | 2 (mirror booth; casino cellar door and stairs exit) | 1 + 2 | S |
| Add-on games | 5 games: hose_down (doorbell mat), critter_court (rocket rack ring), big_rick (keg pumps), fuse_box (switches picked by distance), deadline (24 buy/use spots + 10 windows) | about 45 | S each, deadline L |
| **Lunch Wars** (flagged: the MOBA redesign replaces these) | 6 (toy store, upgrade, send, tower plots, snack shack, team pot) | 28 per team = 56 | covered by the redesign |
| **Total** | **24 kinds** (+2 borderline) | | |

How it was searched: `grep` for pad / station / mat / zone / ring / "stand on" / "walk here" in every mode
(`scripts/modes/*.gd`, `scripts/modes/*/`), the lobby (`scripts/modes/lobby.gd`, `scripts/lobby/**`) and every
`games/*/`, then every `(pressed & 8)` / `b & 8` handler and every `distance_to(...) < R` next to an input check, read
in context. There is no `Area3D` used for interaction anywhere; the one `Area3D` is `mode.gd echo_zone` (voice).

---

## Shared work first (prerequisite for every mode)

The buttons live in `scripts/lobby/casino/buttons.gd` and are a lobby `Part` (`extends "res://scripts/lobby/part.gd"`).
They are already almost mode-agnostic (the header says "Any table (or a later mode) uses it like this"). To use
them anywhere:

1. **Move** `buttons.gd` and `keypad.gd` to a shared folder, e.g. `scripts/buttons/buttons.gd` and
   `scripts/buttons/keypad.gd`. Keep a one-line preload alias in `scripts/lobby/casino/` (or update the casino's
   preloads: `casino.gd:17` and every table that preloads Buttons/Keypad).
2. **Drop the `part.gd` base.** buttons.gd only uses `mode`, `game`, `bcast()`, `to_peer()` from it
   (`part.gd:64-80`). Make it `extends Node3D` with those two helpers copied in (about 20 lines), or split those
   helpers out of part.gd into a tiny `net_node.gd` that both extend. `press()` logs `mode.pname_of(pid)`, which
   every mode has (mode.gd).
3. **Ownership in a mode**: `mode.gd` gets `var btn` and `func buttons()`, which creates a child node named `Buttons`
   on every peer the first time `build_static()` asks for it (same name everywhere, so the RPCs line up), and the
   base `server_tick` calls `btn.tick(dt)` when it exists. The casino keeps its own instance
   (`Lobby/Casino/Buttons`) or uses the lobby's; either works, the node path just has to match on all peers.
   (mode.gd is a core shared file: the orchestrator should make this change.)
4. **LEFT CLICK presses.** In this branch `buttons.gd:_process` only presses on `Input.is_action_just_pressed("use")`.
   The owner wants {grab} (LMB / RT) to press, {use} still working (memory, 2026-11-29 evening). If that change
   already landed on another branch, merge it first; otherwise add `or Input.is_action_just_pressed("grab")`. The
   hover chip should read "[LMB] press" (device-aware, via `hud.key_of("grab")`), not "[E] Interact".
5. **Input masking (the real core change).** When the crosshair is on a button in reach, that press belongs to the
   button. Today only the casino handles that, and only for its own copy of the bits (`casino.gd:516`, strips {use}
   from `_pressed`). In modes, LMB is also grab (player.gd), fire (paintball), paddle (hot tub), and the mode's own
   {use} handlers (siege, LTW...) read `game.inputs[pid].b` directly. So: the server masks bits 2 and 8 out of
   `game.inputs[pid].b` for a player whose hovered button is in reach (`btn.hovering(pid)` already exists), on the
   press edge and while held, before player.gd and the mode read them. Cleanest place: wherever game.gd stores
   client inputs, through a `mode.filter_buttons(pid, b) -> int` hook that mode.gd implements once. Core shared file:
   orchestrator.
6. **Hold presses.** Several replacements need "hold on the button" (fill a crate, pump a keg, hold-to-sell, board a
   window). buttons.gd is tap only. Add an optional `handler.on_button_hold(pid, bid, dt)`: the server already knows
   what each player hovers (`_hover_of`), so while that key is hovered, in reach, and bit 2 or 8 is held, call it every
   tick. Small (S).
7. **Bigger caps outdoors.** The casino buttons are 9 cm keys read from a focus camera. Outdoor mode buttons should be
   0.22-0.35 m caps on chest-high panels (0.9-1.3 m), so the normal orbit camera's crosshair can hit them from 2-3 m
   without a focus camera. `add()` already takes `size`, `glyph_h`, `color`.
8. **A generic LED / sign widget.** Keypad has an LED, but mode boards want "a dark panel with a Label3D the handler
   fills per client" (price, LOCKED 2:30, $80 / 180, level pips). Add `Buttons.led(parent, xf, size) -> Label3D`
   (client only) and let handlers set text from their client state, like Lunch Wars `_stand_texts` does today.
9. **Team gating.** `handler.button_enabled(pid, bid)` (server) returns false for the other team; `button_lit(bid)`
   (client) draws enemy buttons dark. A refused press clunks (`_c_nope`), no screen text.
10. **Keypad generalization (only if a mode needs amounts).** keypad.gd uses casino `Chips` (fmt, the chips
    balance via `btn.chips_fn`). For modes, rename `chips_fn` to `money_fn` and let the keypad take a formatter.
    No mode in this audit needs a keypad: every shop is fixed price, one press = one buy.
11. **Bots and labs helpers.** Bots are server-side and already call `btn.press(pid, tid, bid)` in the casino smoke
    (`casino.gd:490-496`). Add one helper for modes: `bot_press(p, key) -> input dict` (walk to within REACH - 0.4 of
    `btn.pos_of(key)`, face it, then press), and a lab helper `lab_press(pid, tid, bid) -> String` returning the
    refusal reason. The camera-ray test (`Buttons.pick(space, cam_pos, dir, body)`) is what `casino_buttons` uses for
    hover picking; one generic `buttons_pick` lab should cover a mode button from the orbit camera.
12. **Aimed tiles (LTW and TLTW only).** Not a button: a shared "which grid cell is under the crosshair" helper.
    The server already has the crosshair ray (`player.crosshair()`, `scripts/aim.gd cam_point`), so a command sends
    the action and the server resolves the cell from the player's aim, within a BUILD_REACH (about 8 m), on the
    player's own (or team's) lawn. See LTW below.

**Camera question, in general.** The casino's focus camera (`casino.gd:989-1060`: `focus_xf`, `_cam_tick`,
`_hide_me`) exists because a keypad of 9 cm keys can't be hit from an orbit camera. None of the mode boards below
need it if the caps are big (point 7). Leave the focus camera in the casino. If a later board does need one, move
it next to the buttons with the {jump}-leaves rule and make UNSTUCK / teleports release it (the owner asked for
both, 2026-11-29).

**Text clean-ups that go with it** (any order): `scripts/ui/hud.gd:591` still says "The lobby: stand on a pad to vote
for a game." (voting is a menu now); intro cards that tell you to stand somewhere (`scripts/intros.gd:25` mirror,
`:99` crate, `:121-122` siege, `:131-133` lunch, `:145` TLTW, `:155` LTW); DESIGN.md control lines (`DESIGN.md:519-525`);
the floating hint signs ("MOLOTOVS / walk here to stock up" `firefighters.gd:240`, "press Use to change your look"
`lobby.gd:100`); mode `prompt_for` lines that describe pads ("{use} send ..."), which the hover chip replaces.

---

## Line Tower Wars (`scripts/modes/line_tower_wars.gd`, mode `ltw`)

### LTW-1. The SEND BOARD pads (6 per yard)
- **Where**: consts `:28-30` (`DRIVE_X`, `SEND_Z`, `PAD_R`); built `:359-365` (a disc + floating label per pest);
  pressed in `_use` `:998-1004`; prompt `:1506-1511`; command-card gate "on the driveway" `:2112` (`lp.x > HALF_W`)
  and `_use_cursor` `:2119-2126`; HUD selection `:2286`; bots walk to a pad `:1109`, `:1300`.
- **What / who / when**: every player, all match: stand on a pest's disc on your driveway and press {use} to send it
  (or press 1-6 on the command card while anywhere on the driveway).
- **Replacement**: a **SEND BOARD** kiosk on the driveway (a mailbox-style post with a slanted 1.8 m panel at
  chest height). Six big buttons in a row, the pest's little model standing above each one (the models exist for TLTW
  pads, `team_line_tower_wars.gd:392`). Under each button an LED: `$6 +1` (affordable: white), red when you can't pay,
  `0:45` until it unlocks, `FULL` when their gate is full. A header LED over the board: `TO: <next yard's owner>` and
  their lives. Pressing sends one; the poof plays on the board. No keypad.
- **Command card**: keep keys 1-6 (WC3 style) but drop the "on the driveway" position gate, so the card sends from
  anywhere in your own yard. The board is the diegetic way, the card the fast way; neither needs a spot.
- **Camera**: none (6 caps of 0.25 m).
- **Labs**: `ltw_menu` (step 15 respawns the host on the first pad, `:2667`, and presses {use}), `ltw_keys`
  (respawns the host on the driveway between pads, `:2737`, then sends by key), `ltw_send` (calls `send()` directly:
  probably unchanged), `ltw_bots` (bots walk to pads). Update `ltw_menu` and `ltw_keys` to press the board button
  (lab_press) and add a hover pick from the orbit camera.
- **Effort**: S.

### LTW-2. Building by standing on a tile
- **Where**: `_use` `:1005-1007` (`cell_at(local position)`, then a {use} pop-up menu `_open_menu` `:1010-1022`,
  frozen inputs while it's open `:975-983`); command card `_cmd` `:2082-2115` builds / upgrades / sells "the tile you
  stand on"; prompts `:1493-1522`; tooltips "Builds on the tile you stand on" `:2250-2255`; intro `intros.gd:155`.
- **What / who / when**: every player, all match, dozens of times: walk onto the tile, {use}, pick from the menu.
- **Replacement**: **aim at the tile**. The tile under the crosshair (on your own lawn, within about 8 m) gets the
  outline that today follows your feet (green buildable, red would block, yellow a gadget, with the range ring).
  LMB builds the selected gadget there (the command card selection: keys 1-5 or D-pad); LMB on a gadget selects it,
  and the card shows UPGRADE / SELL for it. The {use} pop-up menu goes away (it is a screen text menu); the command
  card is the menu. This is the WC3 select-and-click the owner asked for. Server: the action carries no cell; the
  server resolves the cell from the player's crosshair (shared point 12) and checks reach.
- **Camera**: none; maybe raise the default pitch a little in LTW so the lawn reads well from behind.
- **Labs**: `ltw_menu` (the real-controls test: rewrite as aim, click builds a launcher, click it, upgrade, sell),
  `ltw_keys`, `ltw_path` / `ltw_kill` (call `build()` directly: unchanged), `ltw_bots` (bots walk to the tile:
  can keep walking but should build through the aimed path, or call build directly as now).
- **Effort**: M (aim helper, outline follows aim, menu removal, prompt/tooltips, labs).

## Team Line Tower Wars (`scripts/modes/team_line_tower_wars.gd`, mode `tltw`)

### TLTW-1. Patio SEND pads (5 per yard)
- **Where**: `_pad_pos` `:236`, `_on` `:248`; built `:326-341` (disc, painted price, name label, pest model `:392`);
  pressed in `_use` `:1236-1240`; `_use_cursor` patio gate `:2006-2013`; client panel `:2189`, `:2370`;
  locked-pest labels `:1866`; bots `:1382`.
- **What / who / when**: every player; a pad sends into the enemy yard straight across from that patio, so
  teammates walk to each other's patios to pile on one yard.
- **Replacement**: a **SEND BOARD** on each patio (on the patio fence or a BBQ cart, facing the yard): 5 buttons
  with the pest model above, LED per button `$10 +1` / `2:00` (locked) / red when broke, and a header LED
  `-> <enemy yard owner>`. The board belongs to its yard, so the "walk to a teammate's patio" tactic stays
  (button_enabled: same team). No keypad. Command card keys 1-5: send from your *current* patio's board when
  you're within ~6 m of one, else your own (no exact spot needed).
- **Camera**: none.
- **Labs**: `tltw_send` (respawns the host on `_pad_pos(L, 1)` and presses {use}, `:2749`), `tltw_keys`, `tltw_3v3` /
  `tltw_6v6` (bots), `tltw_net` (pad labels). Update `tltw_send` and `tltw_keys`.
- **Effort**: S-M.

### TLTW-2. HOA BOARD pads (4 per team, in the street)
- **Where**: `_hoa_pos`; built `:349-362` (a wooden board already stands there, `:350`, with 4 discs in front of it);
  `_use` `:1232-1235`; `_at_hoa` `:2002`; client `:1857`, `:2224`, `:2345`; HOA buy `:1118`.
- **What / who / when**: anyone on the team chips in $40 a press: WATER PRESSURE, MORE FLAMINGOS, BLOCK PARTY, HELP A
  NEIGHBOR.
- **Replacement**: put the 4 buttons on the existing HOA board's face, each with an LED showing fund progress
  (`$80 / 180`, `LV 2/3`, `3:00` until BLOCK PARTY unlocks) and the board's headline LED. One press chips in $40.
- **Camera**: none.
- **Labs**: `tltw_send` (the block-party part respawns the host on `_hoa_pos(t, 2)`, `:2762`), `tltw_keys`,
  `tltw_3v3` (bots chip in).
- **Effort**: S.

### TLTW-3 (borderline). Building on "the square in front of you"
- **Where**: `_front_key` `:253`, `_use` `:1243-1250`; hold {use} 0.9 s sells (`:1210-1220`).
- Not a floor pad (facing, not standing), but it is still position-driven. Recommend switching to the same aimed-tile
  helper as LTW-2 so both modes build the same way; hold LMB on your tower sells (shared hold support, point 6).
- **Labs**: `tltw_build` (walk up, Use builds, Q changes kit), `tltw_keys`.
- **Effort**: M (shares LTW-2's helper; do them together).

## Neighbor Siege (`scripts/modes/neighbor_siege.gd`, mode `siege`)

### SIEGE-1. SHOP pads (4 per team)
- **Where**: `SHOP` consts `:69-73`; `_shop_pos` `:225`, `_shop_at` `:229`; built `:306-322` (disc, item model,
  two hint labels each, SHOP board); `_use_pressed` `:803-806`.
- **What / who / when**: anyone on the team, during the siege: buy a WATERMELON / BOWLING BALL / WIND-UP ROBOT / THE
  TOILET; it drops into the team's bucket.
- **Replacement**: a **SHOP COUNTER** (a lemonade-stand counter where the SHOP board stands today) with the four item
  models on top and a big button under each. LED per button: price, red when the allowance is short, `IN BUCKET`
  for a moment after a buy. The team allowance on a counter LED (it's also on the HUD). No keypad.
- **Camera**: none.
- **Labs**: `siege_toilet` (bought at the shop), `siege_robot` (if it buys), `siege_1v1` / `siege_3v3` (scripted
  shopping). Update the scripted presses to lab_press / bot_press.
- **Effort**: S.

### SIEGE-2. UPGRADE pads (3 per team)
- **Where**: `UPGRADES` `:76-79`; `_upg_pos` `:155`, `_upg_at` `:159`; built `:297-305`; `_use_pressed` `:807-810`.
- **What / who / when**: anyone on the team, whole-round buys: BRICK PATCH (3x), QUICK RELOAD, SPIKED JUNK.
- **Replacement**: the "UPGRADES" sign (`:305`) becomes a board with 3 buttons; LED per button `$25 1/3`,
  `OWNED`, `MAX`.
- **Camera**: none.
- **Labs**: `siege_upgrade` ("through real Use presses at the pads", `:1706`, `:2152`), `siege_1v1` / `siege_3v3`.
- **Effort**: S.

### SIEGE-3. The GUNNER post
- **Where**: `SEAT_SPOT` `:53`, `_seat_pos` `:166`; built `:265-271` (a post with a wheel and a "GUNNER" hint);
  `_use_pressed` `:793-801` (within 1.1 m + {use}); `_gun_tick` `:815-820` drops you past 1.8 m; prompt `:1615`;
  announce `:1282`.
- **What / who / when**: one player per team takes the catapult and aims it.
- **Replacement**: a big red **MAN IT** button on the post's wheel (LED over it: `FREE` / the gunner's name /
  `RELOAD 2.5`). Pressing it seats you, and the existing gunner camera takes over. Getting off stays {use} (no aim
  needed while seated); {jump} still fires. Also drop the "X is the RED GUNNER" / "already the gunner" announces
  (`:795-800`): the LED says it.
- **Camera**: the gunner camera exists already; no new one.
- **Labs**: `siege`, `siege_solo` (a new player walks to the post and takes it), `siege_aim`, `siege_ride`,
  `siege_1v1` / `siege_3v3`, `--lab=siege_gunview`. Update the post-taking step.
- **Effort**: S.

### SIEGE-4 (borderline). BRACE at your own tower
- **Where**: `_use_pressed` `:811-813` ({use} with empty hands within 2.4 m of your tower, after the build).
- A spot-by-distance action. Recommend a BRACE button (a hazard-striped plunger) on the tower's base with a cooldown
  LED (`BRACE` / `40`). Snapping fort pieces (hold a piece near the tower, {use}) is about the held object: keep it.
- **Labs**: `siege_upgrade` (BRACEs its hut), `siege_1v1` / `siege_3v3`.
- **Effort**: S.

## Fire Wars (`scripts/modes/firefighters.gd`, mode `fire`)

### FIRE-1. The MOLOTOVS crate ring (walk in to restock)
- **Where**: `CRATE_X/Z/R` `:25-27`, `REFILL_T` `:33`; built `:232-240` (crate, a painted ring of 2.4 m, "walk here
  to stock up"); server restock `:511-519` (inside the ring, one bottle every 0.45 s, no button at all); prompt
  `:845-848`; bots `:1315`; intro `intros.gd:99`.
- **What / who / when**: everyone, constantly, between throws.
- **Replacement**: the crate itself is the button: the bottles in the crate are a sphere picker
  (`visual: false`, like the slot lever's ball) and a lid label `MOLOTOVS`. Hold LMB on the crate fills one bottle every
  0.45 s (shared hold, point 6); a tap takes one. Your bottle count is already a HUD chip. Since Fire Wars has no
  grabbing, LMB is free here.
- **Camera**: none.
- **Labs**: `fire_wall` ("then restocks at the crate", `:1009`, `:1055`), `fire_1v1` / `fire_3v3` (bots restock).
- **Effort**: S.

### FIRE-2. The cat lady drop-off pad
- **Where**: `cat_pad` `:113`; built `:149-153` (a pink 2.6 m mat and a sign); delivery check `:757-768` (a cat
  within 1.7 m of the mat = +5%).
- **What / who / when**: whoever catches a cat that jumped from a burning window.
- **Replacement**: not a button: the cat lady holds a **basket** on the fence at chest height. A cat that goes into
  the basket (carried over it and let go, or thrown in) is rescued; she hugs it, the poof plays. It's a delivery
  into an object, like the cookout window, and a throw is more fun than a mat.
- **Camera**: none.
- **Labs**: none cover cat delivery today (labs set `_cat_t = 1e9` outside `fire_*` labs, `:275`); `fire_3v3`
  may deliver cats via bots: check the bot logic. Add `fire_cat` (throw a cat into the basket: +5%).
- **Effort**: S.

## Backyard Paintball (`scripts/modes/paintball.gd`, mode `paintball`)

### PB-1. Base bucket refill zone
- **Where**: `BASE_REFILL` `:42`; refill `:518-525` (within `map.base_r` = 3.6 m of your base, reserve +30/s, passive);
  `pb_map.gd:13`, `:31-32`; each map sets `bases` (`scripts/modes/paintball/maps/*.gd`).
- **What / who / when**: everyone, mid-round, when the reserve runs low.
- **Replacement**: aim at your base's PAINT BUCKET and hold (LMB or {use}): reserve +30/s while held (or a tap =
  a 1 s dunk, full reserve). A paint level LED on the bucket's side. LMB fires the marker, so the input masking (shared
  point 5) matters most here: while the bucket is hovered, LMB doesn't fire. Or use {use} only for this one button.
- **Camera**: none (it's a big object). The paintball over-the-shoulder camera and crosshair already exist.
- **Labs**: `paintball_reload` (step 4 places the host at `bases[0]` and expects the refill, `pb_lab.gd:443-446`);
  bots that retreat to base (`pb_bots.gd`). Update both.
- **Effort**: S.
- Not pads: the kiddie pool heal (you stand in water), paint jugs and supply crates (walk-over pickups).

## Elevator of Doom (`scripts/modes/elevator.gd`, mode `elevator`)

### ELEV-1. DOOM buttons pressed by distance
- **Where**: `DOOM_X/NAMES/CD` `:37-43`; built `:234-237` (1.1 m yellow blocks + hints) and the caps `:289-294`;
  `_near_button` `:1000-1005` (within 1.3 m, then {use}) in `_tick_hecklers` `:985-997`; prompt `:1090-1100`.
- **What / who / when**: eliminated players (hecklers) on the balcony, each button every 12 s.
- **Replacement**: they're already buttons; make them real aim-and-press buttons (shared buttons on the caps, an LED
  per button with the recharge seconds instead of the "recharging" prompt). Keep the big physical cap that dips.
- **Camera**: none.
- **Labs**: `elev_heckle` (fall off, press a DOOM button, recharge blocks a second press). Update its press.
- **Effort**: S.

## Lobby, yard and casino

### LOBBY-1. The MIRROR booth (`scripts/modes/lobby.gd`, orchestrator-owned)
- **Where**: `WARDROBE` `:159`; built `:97-103` (a purple 5.2 x 3.2 m floor mat, the MIRROR board, two mirrors);
  `in_wardrobe` `:717-719`; prompt `:727-728`; the HUD opens the look picker on {use} inside the booth
  (`scripts/ui/hud.gd:835-841`); `--in-booth` screenshots `:166-170`; intro `intros.gd:25`.
- **What / who / when**: anyone in the lobby, to change their look.
- **Replacement**: a button on the mirror frame (`CHANGE LOOK`, a round brass button), and the mat goes. The HUD
  opens the picker when the button press comes back (the handler runs `to_peer(pid, "_c_open_picker")`), not on
  {use} by position.
- **Camera**: none needed; optionally frame the player in the mirror while the picker is open (it's a nice touch, not
  required).
- **Labs**: none test the booth by name; `unstuck_lobby` / `walls_lobby` touch the area; add a `yard_mirror` lab.
- **Effort**: S.

### LOBBY-2. The casino cellar door and the stairs exit
- **Where**: `layout.gd:141-148` (`on_door`, `at_exit`: zones), `casino.gd:561-572` (`_tick_doors`: zone + {use}).
- **What / who / when**: everyone going down to and back up from SMUCKO'S.
- **Replacement**: a door handle button on the cellar doors (`GO DOWN`, the neon marquee stays the sign) and one on the
  stairs-landing door (`UP`). The casino already owns a Buttons node, so this one needs no shared move.
- **Camera**: none.
- **Labs**: `casino_door`, `unstuck_casino`, `casino_load` (enter/leave), `tools/casino_smoke.sh` bots.
- **Effort**: S.

Everything else in the casino is already buttons. Not pads in the yard: the toy rack, the garage bays (you get into a
vehicle), the throw line (where you throw from), the trampoline, the karaoke stage.

## Add-on games (`games/*/`)

Each game is its own folder and its own author's code; the conversions are small and local once the shared buttons are
in `mode.gd`.

### HOSE DOWN (`games/hose_down/game.gd`): the doorbell mat
- **Where**: `RING_R` `:77`, `BELL` `:88`; built `:166-172` (a red mat, "RING ME" painted on the floor); ring check
  `:779-790` (within 1.6 m + {use}); bots mash {use} at the bell `:1013-1014`; card `:41`.
- **What**: runners ring the doorbell to score; the IT hoses them.
- **Replacement**: the doorbell itself is the button (a big glowing bell push on the post at 1.3 m, `DING DONG` LED
  `2/3` for the rings needed). Remove the mat and the floor paint.
- **Camera**: none. **Labs**: `hd_ring`, `hd_match`. **Effort**: S.

### CRITTER COURT (`games/critter_court/game.gd`): the ROCKET RACK ring
- **Where**: `RACK_R/RACK_T` `:83-84`; built `_build_rack` `:321-340` (a 2 m torus ring on the floor, "ROCKET RACK"
  painted); reload `:774` (inside the ring, +1 rocket every 0.6 s, passive); prompt `:2978`.
- **What**: hunters reload rockets.
- **Replacement**: hold LMB/{use} on the rack's rockets (a picker on the rack, the same as Fire Wars' crate). {use}
  is the dive in this game (`:724`, `:785`), so the hold should be on {grab} while hovered (masking keeps the dive
  from firing).
- **Camera**: none. **Labs**: `critter_rocket` (reload), `critter_match*`. **Effort**: S.

### BIG RICK (`games/big_rick/game.gd`): the keg pumps
- **Where**: `_pump_pos` `:2918-2920`; hold {use} within 1.7 m of the pump `:2958`; card `:33`; bots `:1976`,
  `:2385`.
- **What**: during the main course, one friend aims the beer hose, another holds {use} on the keg pump.
- **Replacement**: hold LMB on the pump handle (a hold button; the handle bobs while pumped). Pressure on an LED
  gauge on the keg.
- **Camera**: none. **Labs**: `boss_keg`, `boss_run`. **Effort**: S.

### FUSE BOX (`games/fuse_box/game.gd`): switches picked by distance
- **Where**: `REACH` `:69`; `lever_pos` `:167`; `_inputs_tick` `:640-660` (the nearest unflipped knob within 1.0 m
  flips on {use}); prompt `:1327`.
- **What**: on your turn, flip one switch; a wrong one zaps you. Choosing the switch *is* the game, so "the nearest
  knob to your feet" is the worst kind of pad here: you can flip the wrong one by standing slightly off.
- **Replacement**: each knob is a button (aim picks exactly the switch you mean; the hover chip names it).
  button_enabled: only the player whose turn it is.
- **Camera**: consider a light focus framing on the panel during your turn (the knobs are close together); test
  first without.
- **Labs**: `fb_zap`, `fb_safe`, `fb_noslap`, `fb_wall`, `fb_turns`, `fb_match`, `fb_big`. **Effort**: S-M.

### DEADLINE (`games/deadline/game.gd`, `floor.gd`): every buy/use spot (CoD-zombies style)
- **Where**: the list `_interact_list` `game.gd:1768-1793`, picked by `_interact_at` `:1801-1810` (nearest spot within
  its radius, then {use}), dispatched in `_interact` `:1817+`; spots are "a step out from the wall thing" (`_face_off`
  `:1796`, and `floor.gd:100` "COPIER: where you stand to use it"). Data in `floor.gd`: `DOORS` `:38-46` (7 buyable),
  `WALLBUYS` `:85-90` (4), `PERKS` `:92-98` (5), `BREAKER` `:99`, `COPIER` `:100`, `BOX_SPOTS` `:101`, `TRAPS`
  `:103-107` (3 panels), `PA_MIC` `:110`, the SAFE; window boarding by hold-near `:1709-1721` (`WINDOWS` 10).
- **What**: everyone, all shift: open doors, buy weapons and snacks, flip the breaker, spin the box, set traps, board
  windows.
- **Replacement**: a button on each object: a `BUY $1000` plate on each door, a button under each wall weapon's
  outline, a coin slot on each snack machine, the breaker lever, the Secret Santa box lid, a big red trap button on each
  trap panel, the copier's START, the PA mic's TALK, the safe's dial; hold LMB on a window to board it. Prices on each
  object's LED/plate (they're partly painted today). Revive stays (it targets a player).
- **Camera**: none.
- **Labs**: `deadline_box`, `deadline_trap`, `deadline_egg` (safe, radios, upload), `deadline_shift` (4 bots play the
  whole shift: power, box, copier), `deadline_down` (revive: unchanged).
- **Effort**: L (24 interactables + windows, its bots, its prompts).

### Checked and not pads (add-ons)
cookout_line (trays go *through* the serve window: a delivery; the team mat is decoration), bucket_brigade (a bucket
under a tap fills: physical), yard_sale (blankets are the scoring area), patio_panic (standing on the colour is the
game), lawn_chairs and duck_duck_goose (sitting in a seat is the game), floor_is_lava, prop_hunt (already aim + {use}),
grandmas_nap (seats are automatic), blackjack and poker (office-chair vehicles; their seated controls are another
topic: the screen-text rule), mow_your_stripes, bumper, driveway_*, sprinkler_jump, ready_or_not.

### Checked and not pads (built-in modes)
Kart start grid, item crates; Hot Tub start line and reboarding; Duct Tape Bridge BBQ zone (the goal) and taping;
Bomb Squad pool (the goal); Moving Day truck (the goal); Tug of War tape stumps (you hold the rope); Fire Wars hoses
(you take an object); Siege fort snapping and bucket loading (you hold an object); Cart Derby; the casino tables.

---

## Lunch Wars (flagged separately: the MOBA redesign replaces these)

`scripts/modes/lunch_wars.gd` is built on pads ("Everything is a pad + interact", `:9-11`). Per team, 28 stations
(56 total), all through one helper:

| Station | Count / team | Where | Pressed |
|---|---|---|---|
| TOY STORE (pick / RE-TOOL your toy box) | 4 | `STORE` `:67`, built `:354-356` | `_use` `:1575+`, `pad_at` `:3083-3105` |
| UPGRADE (your factory plot) | 6 | `PLOTS` `:66`, `_upgrade_pad` `:240`, built `:347-352` | same |
| SEND (your factory plot) | 6 | `_send_pad` `:245`, built `:352` | same |
| Tower plots (DART / SPRINKLER; no disc, 1.2 m) | 4 | `TOWER_PLOTS` `:70`, built `:358-363` | same |
| SNACK SHACK (combat items; Q cycles while on it) | 1 | `SHOP` `:78`, built `:365` | `lunch_combat.gd:185-205` |
| Team pot (REINFORCE, WHISTLE, BELL, SPLIT, ARMOR, VITAMINS, MERCS) | 7 | `PAD_*` `:71-77`, `TEAM_PADS` `:380-389`, built `:366-368` | same |

The station builder is `_stand` `:392-418` (a 0.9 m disc + a counter with an icon and labels); the on-pad HUD panel is
`client_pad_panel` `:3110-3223` (`lunch_ui.gd:765`); the bots' whole economy walks to pads (`br.do = "pad"`,
`:1787-2085`). Labs: `lunch`, `lunch_pick`, `lunch_tower`, `lunch_pot`, `lunch_combat`, `lunch_bots`, `lunch_6v6`,
`lunch_net`, `lunch_steal`, `lunch_siege`, `lunch_heist`, `lunch_repair`, `unstuck_lunch`, `walls_lunch`.

**Recommendation**: don't convert these piecemeal; the MOBA redesign should start from the shared buttons. The
`_stand` counters are already the right objects: the counter gets the button(s) and its LED instead of the floating
name / cost labels (`ui.stand_lbl`), and the disc goes. Natural groupings: one TOY STORE counter with 4 buttons; one
console per factory plot with UPGRADE + SEND; a BUILD button on each tower plot's post; a SNACK SHACK counter with one
button per item (no Q-cycling); one TEAM POT board with 7 buttons and LEDs (cost / cooldown / pot). Not pads: the
picnic blanket (the lunch delivery goal) and the nap tent (respawn). If the redesign slips, the interim conversion is
M (one helper, `_stand`, handles all six kinds; most of the work is the bots and the labs).

---

## Suggested order

1. **Shared buttons** (shared points 1-6, 9, 11; M). Orchestrator, because of mode.gd / game.gd input masking.
   Gate: the casino labs still pass (`casino_buttons`, `casino_hints`, `casino_camera`, `casino_ui`, every table lab,
   `tools/casino_smoke.sh`) with the buttons in their new home, LMB pressing, and nothing grabbing through a button.
2. **Neighbor Siege** (SIEGE-1..4, S-M): the pilot outside the casino. Small, team-gated, uses the orbit camera,
   proves big caps work without a focus camera.
3. **Fire Wars** (FIRE-1, FIRE-2) and **Elevator** (ELEV-1): S each; the first hold button (crate) and the first
   non-button replacement (the cat basket).
4. **Lobby mirror + casino doors** (S): visible to everyone every session; lobby.gd is the orchestrator's.
5. **Team LTW + LTW send boards and HOA board** (LTW-1, TLTW-1, TLTW-2, S-M), then **aimed tiles** for both
   (LTW-2, TLTW-3, M) together, since they share the helper and the command card.
6. **Paintball bucket** (PB-1, S), after the masking is proven (LMB fires there).
7. **Add-ons**: hose_down, critter_court, big_rick (S each), fuse_box (S-M), then deadline (L).
8. **Lunch Wars**: inside the MOBA redesign, not before.
9. Text clean-ups (hud.gd:591, intro cards, DESIGN.md controls, hint signs) alongside each mode.

## Decisions made (for the owner to overrule)
- Spots you use by distance alone (gunner post, DOOM buttons, fuse switches, Deadline buys, the casino doors) count as
  pads, not just painted discs.
- Goal zones, pickups and "sit in the chair" games are not pads and stay.
- No mode needs the casino's focus camera; it stays in the casino.
- The LTW / TLTW command card keeps its hotkeys and loses its position gates; the boards are the in-world way.
- The cat lady gets a basket (delivery into an object), not a button.
