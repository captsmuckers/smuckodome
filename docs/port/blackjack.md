> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every file:line citation below was checked against the code in this clone; verify before relying on a detail.

# Backyard Blackjack (`blackjack`) — Unity Port Notes

## Summary

**Backyard Blackjack** is a free-for-all add-on mini-game (`games/blackjack/game.gd:1-3`, META `game.gd:33-55`) for 2-12 players. Players sit in office chairs (vehicles) around one or two blackjack tables and play real blackjack against a dealer NPC (Grandma or Grandpa, `game.gd:83`) with play chips. It does **not** use the best-of-3 round machine: it extends `scripts/modes/mode.gd` directly (`game.gd:1,5-6`).

- One match = **12 hands** (`HANDS`, `game.gd:62`) or **600 seconds** (`TIME_LIMIT`, `game.gd:63`), whichever comes first — the hand being played always finishes (`game.gd:552-556`). Everyone starts with **500 chips** (`START_CHIPS`, `game.gd:58`); if chips fall below the 10-chip minimum, Grandma lends 100 (`LOAN`, `game.gd:61,474-478`) and the loan is subtracted at the end.
- **Win condition:** the biggest chip stack (`chips - loan`) at the end wins; ties share the win (`results_text`, `game.gd:1095-1108`). NPCs can't win (`game.gd:1091-1093,1115-1116`).
- **House rules** (`rules.gd:5-9`): 6-deck shoe, reshuffle below 25% penetration (`rules.gd:14-15,107-108`), dealer stands on all 17s including soft 17 (`rules.gd:76-77`), dealer peeks under an ace or ten (`rules.gd:81-82`), blackjack pays 3:2 rounded down (`rules.gd:124`), double on any first two cards, split equal-value pairs up to 4 hands, split aces get one card each and can't be re-split, 21 after a split is not a blackjack, insurance pays 2:1 (`rules.gd:137-142`), no surrender.
- **Physical comedy on top** (`game.gd:13-22`): slap a friend's chair to dump them (their decision clock keeps ticking, `game.gd:424-435`); slap Grandma to burn the top card (`game.gd:928-930,941-952`); while Grandma naps, stand behind her to peek at her hole card — only you see it — but if she wakes up while you're there she fines you and launches you (`game.gd:932-938,977-992`); one trailing player per hand gets the **hot seat** (winnings paid twice, `game.gd:637-643`); between hands the sprinklers come on or the cat knocks over the shoe (`_chaos`, `game.gd:995-1012`); after a winning hand, a double-or-nothing coin flip (`game.gd:897-911`).
- **Server-authoritative, hole card never leaks:** all decisions happen on the server; the dealer's hole card is replaced with -1 in every state that goes out until it's turned over, and the only other way to see it is the per-player peek (`game.gd:24-26,1021-1023,1059-1065`).

---

## Files

| File | Role |
|------|------|
| `games/blackjack/game.gd` (1793 lines) | The entire mode: META, tuning constants, table geometry helpers, the server hand machine, chair handling (`vehicle_step`), hijinks (bumps, peeks, chaos), the client-side card visuals + UI panel, test bots, and all lab logic. Extends `res://scripts/modes/mode.gd` (`game.gd:1`). |
| `games/blackjack/rules.gd` (287 lines) | The card rules as pure static functions — no nodes, no network — so they can be unit-tested (`rules.gd:1-3`). Shoe, totals, payouts, insurance, basic strategy, and `self_test()` (`rules.gd:207-287`). Also reused by the lobby casino's blackjack table (`docs/designs/casino.md:18`). |
| `games/blackjack/cards.png` (+ `.import`) | Card atlas: 13 columns x 5 rows of 140x190 px cells; rows are spades/hearts/diamonds/clubs, row 4 is the face-down card (`rules.gd:11-12`, `game.gd:1171-1174`). |
| `games/blackjack/level.png` (+ `.import`) | Vote-menu thumbnail (`scripts/registry.gd:107-108`). |
| `games/blackjack/game.gd.uid`, `rules.gd.uid` | Godot script resource ids — not needed in Unity. |

Shared infrastructure this mode depends on (outside `games/blackjack/`):

| Dependency | Used for |
|------------|----------|
| `scripts/modes/mode.gd` | Base class: lifecycle hooks (`build_static`, `server_start`, `server_tick`, `is_over`, `results_text`, `hud`, `spawn_point`, `on_player_spawned`, `on_player_fell`), `respawn()` (`mode.gd:207-215`), `wall_in()` (`mode.gd:227-244`), awards (`mode.gd:352-390`), unstuck hooks (`mode.gd:738-754`). |
| `scripts/game.gd` | Networking, entity spawn/despawn/snapshots, the input pipeline (`inputs`, `game.gd:57,640-705`), `fx()`/`announce()`/`sfx()` (`game.gd:1073-1129`), the physics-tick loop that calls `mode.server_tick` (`game.gd:379`). |
| `scripts/net.gd` | Roster, `audience()` (`net.gd:372-373`), `dedicated`/`lab`/`short_rounds` flags (`net.gd:33,37,39`), party ledger (`net.gd:512-533`). |
| `scripts/entities/vehicle.gd` | The chair vehicle (`"chair"` preset, `vehicle.gd:47-56`) and the `vehicle_step` hook (`vehicle.gd:433`). |
| `scripts/entities/player.gd` | Player body: seating (`seat_in`/`unseat`, `player.gd:2119-2141`), slap sets `last_toucher` (`player.gd:2014`), prompt hooks (`player.gd:2497-2546`). |
| `scripts/entities/prop.gd` | Frozen NPC neighbour props (`prop.gd:109-147`). |
| `scripts/build.gd` | World building: `box`, `cyl`, `collider`, `label`, `barrier`, `fence_wall`, `surround`, `model` (`build.gd:284-301,433,462,527-538,705-716`). |
| `scripts/models.gd` | Kenney `.glb` placement (`models.gd:127`) and animation playback (`models.gd:217-229`). |
| `scripts/audio.gd`, `scripts/fx.gd` | 3D/UI sound (`audio.gd:132-143`) and one-shot particle effects (`fx.gd:135-199`). |
| `scripts/ui/theme.gd`, `scripts/ui/hud.gd` | Panel theme (`theme.gd:25,47`), prompt key caps (`hud.gd:299-309,564-577`), announcements (`hud.gd:862-867`). |
| `scripts/music.gd` | The `"casino"` music set (`music.gd:19,39-53`). |
| `scripts/bots.gd` | Generic filler bots when BOTS is ON (`bots.gd:98-146`). |
| `scripts/registry.gd` | Add-on discovery: any `games/<id>/game.gd` with a valid `META` (`registry.gd:17-37`). |

---

## State (server-side variables)

All in `game.gd:152-183` unless noted.

### Match level
| Variable | Line | Description |
|----------|------|-------------|
| `phase` | 152 | `"bet"`, `"deal"`, `"insure"`, `"play"`, `"dealer"`, `"pay"`, `"done"` |
| `phase_t` | 153 | Seconds left in the current phase |
| `hand_n` / `hands_total` | 154-155 | Current hand number / hands per match (12, or 3 with `Net.short_rounds`, `game.gd:248-249`) |
| `elapsed` | 156 | Match seconds; `TIME_LIMIT` (600) ends the match after the current hand |
| `seats` | 157 | Array of seat dicts (one per player + NPC) |
| `tables` | 158 | Array of 2 table dicts |
| `two_tables` | 159 | Second table open (more than 7 seats) |
| `rng` | 160 | `RandomNumberGenerator` (seeded 1234 in labs, `game.gd:246-247`) |
| `_prev_b` | 161 | pid -> last-tick button bitmask (edge detection, `game.gd:521-525`) |
| `_bump_cd` / `_peek_t` | 162-163 | Per-player slap-Grandma cooldown / seconds spent peeking |
| `_state_t` / `_dirty` | 164-165 | State-send throttle (0.5 s) / dirty flag |
| `_decide_t` / `_bet_t` | 168-169 | Per-decision clock (10 s) / betting window (12 s) |
| `st_best_hand`, `st_dumps`, `st_burns`, `st_caught`, `st_peeks`, `st_flips`, `st_loans`, `st_bjs` | 171-178 | Stats for the end-of-match awards |
| `_bots`, `_bot_t`, `_lab`, `_peek_log` | 180-183 | Lab-only: bot pids, clock, lab state, every peek sent |

### Seat dict (`_new_seat`, `game.gd:288-292`)
`pid`, `name`, `npc` (-1 or index into `NPCS`), `t` (table 0/1), `i` (seat index 0-6), `chips`, `loan`, `step` (bet-step index into `BET_STEPS`, `game.gd:60`), `bet`, `locked`, `in` (playing this hand), `hands` (array of hand dicts), `cur` (index of the hand being played), `dt` (decision countdown), `ins` (insurance cost staked), `io` (insurance offered), `hot` (hot seat), `net` (this hand's net result), `fo` (flip offered), `fl` (flip result text), `chair` (vehicle eid), `npc_prop` (prop eid), `imm` (dump-immunity timer, `DUMP_IMMUNE` 6 s, `game.gd:72`), `peeked`, `note`.

### Hand dict (`game.gd:635`)
`{c: Array[int] cards, b: bet, split: bool, aces: bool, done: bool, dbl: bool, r: result text}`.

### Table dict (`_new_table`, `game.gd:283-285`)
`t`, `on`, `shoe` (Array[int]), `cards` (Array[int]; `cards[1]` is the hole card), `revealed`, `dbj` (dealer has blackjack), `burn` (burned card or -1), `nap` (0 awake / 1 dozing / 2 snorting), `nap_left`, `nap_in`, `bump_cd`, `draw_t` (dealer draw timer), `done`.

### Card encoding (`rules.gd:11-12`)
A card is an int 0..51: `suit * 13 + rank`, rank 0 = ace ... 9 = ten, 10 J, 11 Q, 12 K. Suits: 0 spades, 1 hearts, 2 diamonds, 3 clubs (the row order of `cards.png`). -1 = face down.

---

## Flow

### `build_static()` — every peer (`game.gd:197-233`)
Deterministic world, no RNG: hard walls (`wall_in`, `game.gd:198` -> `mode.gd:227-244`), grass box (`game.gd:199`), surrounding scenery + fences (`game.gd:200-204`), patio slab (`game.gd:206`), and per table: a solid cylinder pedestal + felt disc (`game.gd:210-211`), shoe box and discard tray (`game.gd:213-214`), a felt rules plaque (`game.gd:215-216`), the dealer model + collider + name label (`game.gd:219-226`), lanterns (`game.gd:228-229`). Plus the big "BACKYARD BLACKJACK" sign and two lounge chairs (`game.gd:230-232`). Ends with `_build_client()` (`game.gd:233,1192-1200`): the shared card `QuadMesh`, dealer node references, and the UI panel.

### `server_start()` — server only (`game.gd:238-280`)
1. `rng.randomize()`; the `bj_rules` lab runs `Rules.self_test()` and quits (`game.gd:240-245`). Labs seed the rng to 1234 (`game.gd:246-247`).
2. Hand count per lab / `Net.short_rounds` (`game.gd:248-258`).
3. Two tables created (`game.gd:259-260`). Humans counted; NPC neighbours fill up to `MIN_SEATS` 4 in real matches and `bj_npcs` (`game.gd:261-268`); `two_tables` when humans + NPCs > 7 (`game.gd:269`); lab bots spawned (`game.gd:276-277`).
4. `_enter("bet")` (`game.gd:280`).

Players are spawned by `scripts/game.gd` right after `server_start` (`game.gd:203-205`); each spawn calls `on_player_spawned` (`game.gd:345-359`), which seats the player (`_place_seat`, `game.gd:296-325`), spawns their chair vehicle and puts them in it (`_chair_for`, `game.gd:335-342`).

### `server_tick(dt)` — every physics tick, 60 Hz (`game.gd:516-560`; called from `scripts/game.gd:379`)
1. `elapsed += dt`; drive lab bots (`game.gd:519-520`).
2. Edge-detect button presses: `pressed = b & ~prev` per player (`game.gd:521-525`).
3. Tick bump cooldowns and seat dump-immunity (`game.gd:526-529`).
4. `_hijinks`: slap-Grandma bumps and napping peeks (`game.gd:530,916-938`).
5. `phase_t -= dt`, then the phase dispatch (`game.gd:531-556`):
   - **bet** (`BET_T` 12 s): `_bet_tick` (`game.gd:575-605`) — grab = bet +1 step, slap = -1 step, jump = lock in (slap or jump unlocks again, `game.gd:600-602`). All locked (or timeout) -> deal.
   - **deal** (1.2 s): `_deal` already ran in `_enter`; on timeout `_after_deal` (`game.gd:536-537,661-675`) — insurance if the dealer's upcard is an ace, else the blackjack peek.
   - **insure** (`INSURE_T` 5 s): jump buys insurance (`game.gd:539-541`); timeout -> `_peek_for_blackjack` (`game.gd:542-543,688-709`).
   - **play** (`PLAY_MAX` 60 s): `_play_tick` (`game.gd:733-765`) — per-seat decision clock (`DECIDE_T` 10 s, auto-stand on timeout, `game.gd:753-756`); grab = hit, slap = stand, jump = double, sprint = split (`game.gd:744-752`). All hands done or timeout -> dealer.
   - **dealer** (30 s cap): `_dealer_tick` (`game.gd:849-864`) — draws every `DEALER_STEP` 0.75 s while under 17 (`rules.gd:76-77`); a table is skipped if nobody there has a live non-bust, non-blackjack hand (`_table_needs_dealer`, `game.gd:840-846`). All done -> pay.
   - **pay** (`PAY_T` 3 s, or `FLIP_T` 4.5 s if a flip is pending): `_settle` already ran in `_enter` (`game.gd:867-893`); jump takes the double-or-nothing flip (`game.gd:549-551,897-911`). On timeout: next hand, or **done** if `hand_n >= hands_total` or `elapsed >= TIME_LIMIT` (`game.gd:552-556`).
6. `_lab_tick` (`game.gd:557`); send state if dirty or every 0.5 s (`game.gd:558-560,1042-1056`).

### The hand machine (`_enter`, `game.gd:444-513`)
- **bet**: reset tables and seats, reshuffle a shoe that's below 25% (`game.gd:457-460`; `rules.gd:107-108`), Grandma loans chips to the broke (`game.gd:474-478`), NPC bets (`game.gd:480-481`), `_chaos` (`game.gd:482,995-1012`: from hand 3, at most every 3 hands, 40% chance — sprinklers dump everyone out of their chairs, or the cat knocks over the shoe for a fresh shuffle).
- **deal**: `_deal` (`game.gd:629-658`) — take bets from seated players with chips, pick the hot seat among the trailing half by net worth (`game.gd:637-643`), then deal two rounds per table; the dealer's second card is the hole card (`game.gd:653-656`).
- **insure -> play -> dealer -> pay**: as above.
- **done**: `phase_t = 0`; in `bj_hijinks` reaching it is a lab failure (`game.gd:509-513`).

### Match end
`is_over()` returns true when `phase == "done"` (`game.gd:563-564`) -> `scripts/game.gd:386-387` calls `finish_match()` (`game.gd:427-438`) -> `results_text()` (`game.gd:1085-1130`): winner = biggest `chips - loan` (ties share, `game.gd:1095-1108`), `note_all(winners, "Blackjack winner")` (`game.gd:1109`), full standings, and eight awards — High Roller, Natural, Chair Yanker, Butterfingers' Accomplice, Peeping Tom, Coin Whisperer, Caught Red-Handed, Grandma's Debtor (`game.gd:1117-1125`).

---

## Networking

### The mode's own RPCs (both defined in `game.gd`)

| RPC | Direction | Reliability | Carries |
|-----|-----------|-------------|---------|
| `_c_table(st)` (`game.gd:1273-1284`) | server -> each client, one `rpc_id` per peer; the listen-server host gets it by direct call (`game.gd:1052-1056`) | `authority`, `call_remote`, `reliable` | The whole public state dict (`_public_state`, `game.gd:1018-1039`): phase, phase timer, hand number/totals, per-table `{on, cards (hole card = -1 until revealed), shown total, nap, burn, shoe left, dealer-bj}`, per-seat `{pid, name, table, seat, chips, loan, bet, locked, in, hands, cur, decision timer, hot, insurance, net, flip offer/result, npc flag, chair eid, legal-actions string, note, min bet, all-in flag}`. Sent when dirty or every 0.5 s (`game.gd:558-560,1044`). Spectators receive it too (`Net.audience()`, `game.gd:1054`; `net.gd:372-373`). |
| `_c_peek(t, card)` (`game.gd:1287-1294`) | server -> the peeker **only** (`_send_peek`, `game.gd:1059-1065`) | `authority`, `call_remote`, `reliable` | Table index + the hole card int. Also logs to `_peek_log` and announces that the player is peeking (`game.gd:1060-1061`). |

**Hole-card secrecy** is the key invariant: `_public_state()` puts -1 in the dealer's second card slot until `revealed` (`game.gd:1021-1023`), and the peek RPC is the only other channel (`game.gd:24-26`). Cards are **not** networked entities — they are pure client visuals built from `_c_table` state (`game.gd:1305-1353`) — so snapshots can't leak them.

### Infrastructure RPCs the mode rides on (defined in `scripts/game.gd`)

| RPC | Direction | Reliability | Carries |
|-----|-----------|-------------|---------|
| `_c_load_mode(id)` (`game.gd:213-234`) | server -> all | reliable | Mode id; every peer runs `build_static()` (`game.gd:227`) |
| `_c_spawn(id, kind, xf, data)` (`game.gd:250-253`) | server -> all | reliable | Entity spawn: eid, kind (`player`/`vehicle`/`prop`), transform, data dict |
| `_c_despawn(id)` (`game.gd:289-298`) | server -> all | reliable | Entity removal |
| `_s_input_ex(m, r, a, b, o, pc, d)` (`game.gd:697-705`) | client -> server | `any_peer`, `unreliable_ordered`, channel priority 1 | Move vector, raw stick, aim, **button bitmask**, camera origin, press counters. Lands in `game.inputs[pid]` (`game.gd:57`); the host's own input goes straight into `inputs[1]` (`game.gd:684`) |
| `_s_input` (legacy, `game.gd:690-694`) | client -> server | `unreliable_ordered`, 1 | Same minus counters/camera |
| `_c_snap(ids, f, fl)` (`game.gd:781-782`) | server -> all | `unreliable_ordered`, 1 | Entity transforms at 30 Hz (`SNAP_INTERVAL`, `game.gd:47,718-756`) |
| `_c_hud(h)` (`game.gd:1177-1179`) | server -> all | `unreliable_ordered`, 1 | HUD dict from `mode.hud()` (`game.gd:1068-1080`: "HAND n of N", top-8 leaderboard, bet countdown, match timer), every 0.2 s (`game.gd:48,397-422`) |
| `_c_announce(text, big)` (`game.gd:1126-1129`) | server -> all | reliable | Announcements: shuffles, hot seat, dumps, burns, catches, flips, sprinklers (`game.gd:1120-1123`) |
| `_c_fx(kind, pos, size)` (`game.gd:1080-1084`) | server -> all | unreliable | `"slap"` / `"poof"` / `"splash` effects (`game.gd:1073-1077`) |
| `_c_sfx(event, pos, size, pitch, ui)` (`game.gd:1102-1107`) | server -> all | unreliable | 3D/UI sound |
| `_c_results(text)` (`game.gd:1154-1156`), `_c_card(d)` (`game.gd:1171-1173`) | server -> all | reliable | End-of-match results text / card |

Input is edge-detected server-side (`pressed = b & ~prev`, `game.gd:521-525`), which assumes input arrives every tick over an ordered channel. Chair transforms ride `_c_snap`, but the mode pins them every physics step (`game.gd:411-413`); `net_flags` bit 0 (driver present) is set on chairs (`game.gd:438`; `vehicle.gd:517`) and bit 4 (value 16, seated) on players (`player.gd:311`) — the client panel reads the seated bit (`game.gd:1494`).

---

## Physics and entities

Engine: **Jolt Physics at 60 Hz** (`project.godot:29-30`).

### Chairs (vehicles)
- One per seat: `game.spawn("vehicle", xf, {"kind": "chair", "color": p.color})` (`game.gd:335-342`), with meta `bj_home` (home transform) and `bj_pid` (owner) (`game.gd:339-340`).
- Chair preset (`vehicle.gd:47-56`): `RigidBody3D`, mass 15, speed 7.5, accel 5.0, turn 6.0, grip 1.5, ride height 0.45, seat offset (0, 0.85, 0.05). Parts: cylinder base (r 0.35, h 0.12), backrest box (no collision), stem cylinder (no collision), sphere casters (r 0.1). Visual model `furniture/chairDesk` (`vehicle.gd:184-186`).
- The mode takes the chair over every physics step via `vehicle_step` (hook at `vehicle.gd:433`; implementation `game.gd:407-439`): writes `global_transform = home`, zeroes linear/angular velocity, sets `action_cd = 9.0` (no ramming lunge, `game.gd:414`), ejects any non-owner driver with an announcement (`game.gd:417-421`), snaps the owner to the seat offset (`game.gd:423`), and handles slaps: if `last_toucher` meta (set by a player's slap, `player.gd:2014`) is someone else and the seat isn't immune (`DUMP_IMMUNE` 6 s, `game.gd:72,428-429`), the rider is flung out (`v.remove(d, true)` -> `player.gd:324-333,2128-2141`), knocked (`d.knock(1.0)`, `game.gd:431`; `player.gd:296-298`), gets a `"slap"` fx and an announcement (`game.gd:433-435`). Returning true skips the vehicle's normal driving code (`vehicle.gd:432-434`).
- Seated players are positioned by the vehicle each step (`vehicle.gd:512-513`).

### Players
- `RigidBody3D` bodies. Seated: `FREEZE_MODE_KINEMATIC`, frozen, `collision_layer = 0`, `collision_mask = 0` (`player.gd:2119-2125`). Unseated: layer 1, mask 3 (`player.gd:2128-2133`).
- Knocked/launched by impulse: caught peekers get `apply_central_impulse(Vector3(0, 3.0, -5.0) * mass)` + `knock(1.2)` (`game.gd:989-990`).
- `on_player_fell` respawns at the seat's spawn point (`game.gd:369-370,362-366`); `kill_y = -10` (`game.gd:191`; fall check `scripts/game.gd:599-606`).

### NPC neighbours (props)
- `game.spawn("prop", xf, {"name": "", "frozen": true, "nograb": true, "fragility": 0.0, "parts": [box 0.6^3], "model": "furniture/chairDesk", "model_yaw": 180, "extra": [{name: look, h: 1.35, yaw: 180, anim: "sit"}]})` (`game.gd:318-324`).
- `frozen` -> `FREEZE_MODE_STATIC` (`prop.gd:130-132`); `nograb` meta (`prop.gd:125-126`); `fragility` 0 -> unbreakable (`prop.gd:113,238-240`); `extra` -> a seated character model playing `"sit"` (`prop.gd:77-82`).

### Static world
- Tables: `Build.cyl` pedestal (r 2.6, h 0.9, solid) + felt disc (no collision) (`game.gd:210-211`); shoe box (solid), discard tray (no collision) (`game.gd:213-214`); dealer: model + `Build.collider` box (0.6, 1.6, 0.5) (`game.gd:219-223`; `build.gd:291-301`).
- Ground: grass box 34x1x26 (`game.gd:199`), `Build.surround` scenery (`game.gd:200`), fence walls (`game.gd:201-204`), patio slab (`game.gd:206`).
- Hard walls: `wall_in` (`game.gd:198`) -> `Build.barrier`, `collision_layer = 2`, `mask = 0` (`build.gd:705-716`; `mode.gd:227-244`) — blocks players only; thrown stuff passes.
- **Cards, chip stacks and labels have no physics** — pure visuals (`game.gd:1305-1424`).
- **No joints, no ragdolls, no Area3D triggers.** Zones are plain math: the sneak zone is an `AABB.has_point` (`game.gd:113-114,932,982`), dealer/chair proximity is flat distance (`game.gd:139-141,928,1561,1567`).

---

## Player input

Button bitmask (`scripts/game.gd:642-659`; default bindings `scripts/controls.gd:9-36`): **1 = jump** (Space / pad A), **2 = grab** (LMB / RT), **4 = slap** (RMB / RB), **8 = use** (E / X), **16 = sprint** (Shift / LB).

### Seated (the mode replaces the driving prompt — `drive_prompt_for`, `game.gd:1524-1548`; hook `player.gd:2505-2508`)
| Phase | Buttons |
|-------|---------|
| bet | grab = bet +1 step, slap = -1 step, jump = lock in (slap/jump unlocks) (`game.gd:587-602`) |
| insure | jump = insure half the bet (`game.gd:540`) |
| play | grab = HIT, slap = STAND, jump = DOUBLE, sprint = SPLIT (`game.gd:744-752`) |
| pay | jump = double-or-nothing flip (`game.gd:550`) |
| any | use = get up (`player.gd:371-372`); use near a chair = sit (`player.gd:2536-2538,2561-2563`, 2.6 m) |

### Standing
- slap near the dealer (< 1.9 m, during insure/play/dealer): bump -> the top card burns (`game.gd:928-930,941-952`; per-player cooldown `BUMP_CD` 5 s, `game.gd:71,942`).
- slap near someone's chair: dump the rider (via `last_toucher`, `game.gd:424-435`; prompt `game.gd:1567-1568`).
- **Peeking needs no button** — stand in the sneak zone behind a napping dealer for `PEEK_T` 0.7 s (`game.gd:73,113-114,932-938`); if she wakes while you're there: caught, fined, launched (`game.gd:977-992`).
- Movement (`m`) is only used to walk back to the chair (bots, `game.gd:1602-1608`); seated players can't move.

### Clocks
`DECIDE_T` 10 s per hand decision, auto-stand on timeout (`game.gd:66,753-756`); `PLAY_MAX` 60 s per hand (`game.gd:67`); the clock keeps ticking while you're out of your chair — and so does theirs (`game.gd:435`, META tip `game.gd:50`).

---

## Visuals / audio

### Cards
- Atlas `cards.png` (13x5 grid, 140x190 cells; `game.gd:1171-1174`). Loaded via `atlas()` with a raw-PNG fallback for content updates that ship without Godot imports (`game.gd:1156-1168`; `docs/MINIGAMES.md:213-217`).
- 3D cards: one shared `QuadMesh` 0.46 x 0.625 m (`game.gd:85-86,1195-1196`), a `MeshInstance3D` per card, unshaded alpha-scissor material with UV scale/offset into the atlas (`game.gd:1177-1189`), shadows off (`game.gd:1344`).
- Placement transforms: `card_xf` (player hands, flat on the felt, top toward the dealer; a doubled card's third card lies sideways, `game.gd:1320-1321`), `dealer_card_xf`, `burn_xf` (`game.gd:122-136`).
- Deal animation is client-side only: cards fly from the shoe with a 0.09 s stagger, ease 0.4, a sine arc (`game.gd:1327-1353,1500-1516`); a `"click"` UI sound plays when new cards appear (`game.gd:1352-1353`).

### Labels and panel
- Dealer `Label3D`: name + shown total, or "zzz... zzz..." / "*SNORT* z.." while napping, or "(table closed)" (`game.gd:1356-1369`). Dealer animations: `idle` / `crouch` (napping) / `interact-right` (dealing) (`game.gd:1370-1372`; `models.gd:217-229`).
- Per-seat `Label3D`: name + chips + bet/LOCKED during betting + "HOT SEAT x2" + flip result (`game.gd:1373-1406`); hand-result label (`game.gd:1403-1406`); chip stack: a red `CylinderMesh` whose height scales with the staked amount (`game.gd:1383-1391,1407-1416`).
- Static labels: the felt plaque "BLACKJACK PAYS 3 TO 2 / DEALER STANDS ON 17" (`game.gd:215-216`) and the "BACKYARD BLACKJACK" sign (`game.gd:230`).
- Client panel: `CanvasLayer` (layer 2) + `PanelContainer` themed by `scripts/ui/theme.gd` (`game.gd:1203-1249`; `theme.gd:25,47`): title with countdown, dealer row (card rects via `AtlasTexture`, `game.gd:1260-1270`), a "you peeked:" row, your hands (cards + total + bet), and an info line (chips, loan, hot seat, insurance, "Get back in your chair! ({use})", `game.gd:1486-1497`). Refreshed on state arrival and at 4 Hz (`game.gd:1517-1520`).
- Prompt key caps: `{grab}`/`{slap}`/`{jump}`/`{sprint}`/`{use}` in prompts are resolved to key caps by `hud.fill_prompt`/`_fill` (`game.gd:1531-1547,1496-1497`; `hud.gd:299-309,564-577`).

### Effects and sound
- fx `"slap"` (dump, `game.gd:433`), `"poof"` (burn / caught / cat, `game.gd:950,991,1011`), `"splash"` (sprinklers, `game.gd:1006`) -> `Fx.spawn` + `Audio.at` (`game.gd:1073-1077`; `fx.gd:135-199`).
- Music: the `"casino"` set (`META.music`, `game.gd:37`; `music.gd:39-53` reads META, tracks from `audio/music.txt`, `music.gd:68-99`).
- Announcements play `"announce"`/`"announce_big"` UI sounds (`hud.gd:862-867`).
- A chair crash sound exists (`"veh_crash_cart"`, `vehicle.gd:173-175`) but rarely fires because the mode pins the chair every step.

---

## Bots

### NPC neighbours (real matches)
- Up to `MIN_SEATS` 4 seats are filled by NPCs (`game.gd:74,267-268`): Aunt Linda (book), Cousin Dale (wild), Uncle Ray (scared), Mrs. Kowalski (book) (`game.gd:87-92`). They are always "seated" (`_seated`, `game.gd:396-400`) and can never win (`game.gd:1091-1093,1115-1116`).
- Betting (`_npc_bet`, `game.gd:608-617`): wild -> step 3-7 (85%) or all-in; scared -> the minimum; book -> step 1-3.
- Play (`_npc_choice`, `game.gd:816-835`): basic strategy (`rules.gd:147-203`) plus style — scared stands at 12+ and never doubles/splits; wild hits below 17 when basic says stand 60% of the time and always doubles on 9-11. They think for ~0.9 s before acting (`game.gd:741`).
- Insurance: the scared style buys it (`game.gd:669-670`). Flips after a win: wild always, book 25% (`game.gd:889-892`).

### Lab bots
- `_spawn_bots` (`game.gd:373-378`): fake players with peer ids 900+k, real `"player"` entities, seated through `on_player_spawned`.
- `_drive_bots` -> `_bot_input` (`game.gd:1579-1589,1592-1626`): when out of their chair they walk back (move vector + use when within 1.3 m); betting aims for step `2 + (pid % 3)` using grab/slap/lock; playing maps `_npc_choice` to buttons `{H:2, S:4, D:1, P:16}`; they take the flip when offered and their pid is even.

### Generic filler (BOTS ON)
- Blackjack is **not** in the NATIVE list (`bots.gd:30-31`), so the generic filler tops the match up to `FILL_TO` 4 bodies (`bots.gd:27,98-124`). The mode has no `bot_input` method, so fillers get the wandering AI (`bots.gd:139,144-146`): random walk plus occasional jump/grab/slap. They are seated at spawn (`game.gd:345-359`) and can bet/play by accident, but they don't really play. They're excluded from awards (`mode.gd:316-325,338-343`).

---

## Labs

Blackjack has **no scenarios in `lab.sh`** (its `mode_of()` has no `bj_*` case and falls through to `*) echo lab ;;`, `lab.sh:5,88`). Its labs run through the add-on harness instead:

- `tools/all_tests.sh` adds a `game:blackjack` job (`all_tests.sh:8-15`) -> `tools/lab_parallel.sh:134` -> `tools/check_game.sh blackjack --no-shot`.
- `check_game.sh` runs the `smoke` lab first (`check_game.sh:44-53`), then every lab in `META.labs` (`game.gd:54`; `check_game.sh:56-64`), each as `godot --headless --path . --fixed-fps 60 -- --host --port=$PORT --name=Check --mode=blackjack --lab=$l` (`check_game.sh:39`).

| Lab | What it does | Pass criteria |
|-----|--------------|---------------|
| `smoke` (every game) | 4 hands (`game.gd:251-252`), 3 extra humans + 3 bots (`game.gd:262-263,276-277`), chaos disabled (`game.gd:996`) | Match ends, a winner exists, stacks moved (`game.gd:1631-1633,1641-1655`) |
| `bj_rules` | `Rules.self_test()`: ~60 unit checks — totals, dealer, splits/doubles, payouts, shoe, basic strategy (`rules.gd:207-287`; run at `game.gd:240-245`) | No failing checks (`game.gd:242-243`) |
| `bj_holecard` | 10 hands; every outgoing state is checked: before the reveal the dealer's second card must be -1 and the shown total must be the upcard's alone (`game.gd:1046-1047,1674-1687`) | 0 leaks, and both hidden and reveal checks > 0 (`game.gd:1656-1659`) |
| `bj_hijinks` | Scripts the host through every trick (`game.gd:1693-1781`, 30 s decision clock `game.gd:278-279`): dump a bot out of its chair, bump Grandma (a card burns), peek while she naps (only the host gets the card), get caught and fined when she wakes, sit back down | `dumped`, `burned`, `peek_to == [1]`, `peek_card_ok`, `caught`, `fined`, `sat_back` all true (`game.gd:1774-1778`); the match must not end first (`game.gd:511-513`); stuck > 120 s fails (`game.gd:1636-1638`) |
| `bj_npcs` | 3 hands (`game.gd:257-258`); NPCs fill the seats (`game.gd:267-268`) | 3 NPCs seated, NPC stacks moved, and the winner is the host (`game.gd:1048-1051,1660-1666`) |

All labs seed the rng to 1234 (`game.gd:246-247`) and print a `LAB <name> {...}` JSON line, then quit the process (`game.gd:1667-1669,1778`).

---

## Port risks

1. **`rules.gd` ports cleanly** — pure static functions with no engine types beyond `Array`/`Dictionary`/`RandomNumberGenerator` (`rules.gd:1-12`). A direct C# translation is the safest part of the port; its unit tests (`rules.gd:207-287`) become the acceptance tests. Integer payout arithmetic must match exactly (3:2 rounded down, `rules.gd:124`; hot-seat profit doubling, `rules.gd:133`).

2. **Jolt + pinned rigidbodies** — chairs are `RigidBody3D` (mass 15) whose transform is overwritten and velocities zeroed **every physics step** (`game.gd:411-413`). In Unity, a dynamic `Rigidbody` with per-FixedUpdate transform writes behaves differently (interpolation, collision response, sleep); a kinematic rigidbody or direct transform is closer to the intent. The dump fling (`vehicle.remove(d, true)` -> `unseat(fling)`, `player.gd:2137-2139`) and the caught-peeker launch (`apply_central_impulse`, `game.gd:989`) rely on Jolt impulse semantics.

3. **The player body is a whole Godot character controller** — blackjack only uses it as a seat carrier plus knock/impulse target, but seating toggles `freeze_mode` and collision layers/masks (`player.gd:2119-2141`), and `knock()` is a state flag (`player.gd:296-298,311`). Reproduce with a Unity `CharacterController` or a kinematic/dynamic `Rigidbody` swap.

4. **Server-authoritative input edge detection** — `pressed = b & ~prev` (`game.gd:521-525`) assumes per-tick input delivery over `unreliable_ordered` channels (`game.gd:697-705`). Unity networking (NGO/Mirror) needs equivalent ordered per-tick input and the same bit semantics (1 jump, 2 grab, 4 slap, 8 use, 16 sprint, `game.gd:642-651`). Bots and labs write `game.inputs` directly (`game.gd:1589,1704-1706`) — keep that back door.

5. **Variant serialization** — Godot RPCs send `Dictionary`/`Array`/`PackedStringArray` natively (`game.gd:1039,1056`). Unity needs manual serialization (JSON/MessagePack/NGO generics). The `_c_table` state dict is the only game-specific payload; keep it flat and int-typed.

6. **Hole-card secrecy** — the server must never send the hole card except through the per-peer peek (`game.gd:1021-1023,1059-1065`). Cards are not entities, so snapshots can't leak them — preserve that invariant. Port the `bj_holecard` lab (`game.gd:1674-1687`) as the regression test.

7. **Godot-only APIs to replace**:
   - `@rpc` / `rpc_id` / `multiplayer` -> NGO `[Rpc]` or Mirror; reliable vs unreliable_ordered plus channel priority (`game.gd:690,697`).
   - `Label3D` (billboard, `no_depth_test`, `pixel_size`, `outline_size`; `build.gd:527-538`) -> TextMeshPro billboards.
   - `QuadMesh` + `material_override` + `uv1_scale`/`uv1_offset` atlas (`game.gd:1177-1189,1195-1196`) -> quad + material with `_MainTex_ST`.
   - `AtlasTexture` regions (`game.gd:1260-1270`) -> sprite sub-rects/UVs.
   - The raw-PNG `Image.load_png_from_buffer` fallback (`game.gd:1162-1167`) is a Godot content-pack workaround; Unity loads textures normally.
   - `Node.set_meta`/`get_meta` (`game.gd:339-340,408-437`) -> component fields.
   - `Basis`/`Transform3D` math, `_flat_basis` cross products (`game.gd:122-148`) -> `Quaternion`/`Matrix4x4`.
   - `AABB.has_point` (`game.gd:114,932,982`) -> `Bounds.Contains`.
   - Seeded `RandomNumberGenerator` (`game.gd:160,246-247`) -> `System.Random`; labs need determinism, and RNG consumption order matters (hot-seat pick, `game.gd:639-641`).
   - `physics_interpolation_mode` (`scripts/game.gd:263`) -> Rigidbody interpolation.
   - Tween-based fx (`fx.gd:179-183`) and `GPUParticles3D` (`fx.gd:86-133`) -> DOTween/coroutines + Particle System.
   - `AudioStreamPlayer3D` pools and raw-OGG loading (`audio.gd:96-108,248-254`) -> AudioSource pools; the byte-loading is another content-pack workaround.
   - `AnimationPlayer` on Kenney `.glb` models (`models.gd:217-229`) -> Animator; the `idle`/`crouch`/`interact-right`/`sit` clips come from the character assets.
   - `CanvasLayer` + Control anchors/grow (`game.gd:1203-1224`) -> Canvas + RectTransform.
   - Code-built input actions (`controls.gd:65-113`) -> Unity Input System actions.
   - `freeze_mode` `FREEZE_MODE_STATIC`/`KINEMATIC` (`prop.gd:130-132`; `player.gd:2122-2123`) -> `RigidbodyType`/`isKinematic`.
   - Collision layers: 1 = world/player, 2 = player-only barrier (`build.gd:707`; `player.gd:2132-2133`) -> Unity LayerMask.

8. **Fixed 60 Hz physics tick** — `server_tick` runs once per physics frame (`scripts/game.gd:379`; `project.godot:30`); all phase timers accumulate `dt` (`game.gd:531`). Unity: fixed timestep 1/60 with logic in `FixedUpdate`.

9. **Client card animation is state-diff driven** — `_sync_cards` compares desired vs existing keys and animates new/moved cards (`game.gd:1305-1353`); `_process` lerps with ease + a sine arc (`game.gd:1500-1516`). Pure presentation, but the 0.09 s stagger (`game.gd:1351`) and the sideways doubled card (`game.gd:1320-1321`) are part of the feel.

10. **Two-table seating and the hot seat** — pure logic, easy to port (`game.gd:296-325,637-643`). Seat fill order is middle-out (`SEAT_ORDER`, `game.gd:82`).

11. **Dedicated server and spectators** — `Net.dedicated` skips all client visuals (`game.gd:1193-1194,1280-1281,1501-1502`); state goes to `Net.audience()` including spectators (`game.gd:1054`; `net.gd:372-373`).

12. **Awards / ledger integration** — `results_text` feeds `note_all`/`award` (`game.gd:1109,1117-1125`; `mode.gd:352-390`), which feed the party ledger (`net.gd:512-533`) and match pay/MVP (`mode.gd:446-482`). The Unity port needs an equivalent meta progression or must consciously drop these.

13. **Music** — the `"casino"` set via `META.music` (`game.gd:37`; `music.gd:39-53`); tracks come from the `audio/music.txt` manifest (`music.gd:68-99`).

14. **Unstuck hook** — `unstuck_allowed` refuses while seated (`game.gd:1790-1793`; `mode.gd:738-754`). Small, but part of the pause-menu contract.