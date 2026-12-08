> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every claim below was read out of the code; citations are file:line.

# Backyard Poker — Unity Port Notes

> **Mode ID:** `poker` &nbsp;|&nbsp; **Format:** Free-for-all, one ~11 minute match (not best of 3) &nbsp;|&nbsp; **Players:** 1–12 &nbsp;|&nbsp; **Author:** Claude &nbsp;|&nbsp; **Extends:** `scripts/modes/mode.gd` (games/poker/game.gd:1), *not* `round_mode.gd` (games/poker/game.gd:4)

## 1. Summary

Texas Hold'em at a card table on a backyard patio, dealt by Grandma (the "pit boss"). Everyone starts with the same 1000-chip stack (games/poker/game.gd:68); blinds rise every 90 s (games/poker/game.gd:101, 587-592); when the 660 s clock runs out the hand being played finishes and the chip leader wins, or the last player with chips wins (games/poker/game.gd:481-483, 582-585, 982-992). Bots fill the table to 6 seats; up to 12 people get their own seat (games/poker/game.gd:70-71, 302).

The poker itself is strict and lives in `games/poker/cards.gd` (ranking, kickers, side pots, odd chips, short all-ins that don't reopen betting — games/poker/game.gd:9-10, 744-752). The hijinks sit on top and never touch the maths:

- **Seated cheats:** hold {grab} to lean over and PEEK at one neighbour's card (1.5 s), hold {sprint} to swap your worst card with the next card of the deck ("up your sleeve", 1.2 s, once per hand) (games/poker/game.gd:11-12, 74-75, 1179-1238). Grandma sweeps the table with a 15° reading-light glare; get caught cheating in it and she slaps you and fines you — the peek fine goes to your victim, the sleeve fine into the pot (games/poker/game.gd:76-77, 1259-1344).
- **Standing:** {use} gets up; slap someone's chair to knock their chip stack into the yard as real physics props — carry them to YOUR chair to keep them (that's how busted players buy back in) (games/poker/game.gd:15-17, 1348-1458).
- **Table chaos between hands:** SPRINKLERS (everyone's first card is soaked see-through for a hand), WIND GUST (big stacks blow over), and Biscuit the dog steals the pot mid-hand (grab him for a finder's fee) (games/poker/game.gd:18-20, 1484-1580).
- **{slap} while seated:** trash talk (games/poker/game.gd:21, 1247-1254).

**Win condition:** most chips when the clock runs out (`match_winners()`, games/poker/game.gd:982-992); a player with 0 chips is busted and can only win chips back by scavenging spilled ones.

**Privacy invariant:** the server never sends anyone another player's hole cards until they are shown at a showdown, soaked by the sprinkler, or peeked at by that player (games/poker/game.gd:23-25, 1626-1668; enforced by the `poker_noleak` lab).

---

## 2. Files

| File | Role |
|------|------|
| `games/poker/game.gd` (2503 lines) | The whole mode. META (31-52), level build (214-262), server setup (279-336), game loop (477-513), poker rules (567-955), bots (1049-1100), seat input / cheats / Grandma (1105-1479), table chaos (1484-1580), seated-body hook (1585-1611), networking (1614-1707), client prompts (1710-1747), client 3D table (1750-2090), labs (2093-2485), unstuck hook (2498-2503). |
| `games/poker/cards.gd` (413 lines) | Pure Texas Hold'em maths, no engine deps beyond GDScript: card encoding (int 0..51, rank = c/4, suit = c%4, cards.gd:6-7), atlas loading (24-35), hand ranking `eval()` (83-143) + naive `eval_brute()` (198-207), `describe()` (181-193), side pots `build_pots()` (266-295), payout `distribute()` (300-324), bot equity simulations `equity()` / `equity_known()` (330-413). Extends `RefCounted` (cards.gd:1). |
| `games/poker/table_ui.gd` (431 lines) | Client-side `CanvasLayer` screen UI: your hole cards, betting panel, cheat meters, peek list, private notes (table_ui.gd:1-7). Reads `mode._cs`, sends bets with `mode.send_act()` (table_ui.gd:3-4, 405). |
| `games/poker/cards.png` | Card atlas: 14 columns × 4 rows of 140×190 cells; column = rank, row = suit, column 13 = card backs (cards.gd:6-7, 2219). Loaded via Godot import or raw-PNG fallback (cards.gd:24-35). |
| `games/poker/level.png` | Vote-menu thumbnail (scripts/registry.gd:107-108). |
| `*.uid` files | Godot resource UIDs; not meaningful for a port. |

Shared infrastructure this mode leans on: `scripts/modes/mode.gd` (base class: hooks, awards, unstuck), `scripts/game.gd` (host: spawn/despawn, input, snapshots, announce/fx), `scripts/net.gd` (autoload: roster, audience, lab flags), `scripts/build.gd` (level primitives), `scripts/audio.gd`, `scripts/fx.gd`, `scripts/ui/hud.gd` (`key_of`/`_fill`/`blocking`), `scripts/ui/theme.gd`, `scripts/controls.gd` (input map), `scripts/music.gd`, `scripts/intros.gd` (how-to-play card from `META.card`), `scripts/registry.gd` (add-on discovery: any `games/<id>/game.gd` with a `META` constant registers itself, registry.gd:17-37).

---

## 3. State (server-side variables that matter)

All in `games/poker/game.gd`.

### Table / hand state (game.gd:104-157)

| Variable | Line | Meaning |
|----------|------|---------|
| `seats` | 105 | One Dictionary per seat; keys built by `_new_seat()` (339-345): `pid, bot, name, chips, chair, cards, live, fold, allin, bet, tot, acted, lock, last, peek_t, peek_to, swap_t, swapped, tt, tt_t, tt_cd, wob, jolt, lean, lean_dir, think, peeks, shown, eq, slap_cd, pers, bot_peek, cheat_cd, note, nid, timeouts`. |
| `grandma`, `gm_chair` | 106-107 | The pit-boss body and her chair entity. |
| `hand_no`, `dealer`, `deck`, `board` | 108-111 | Hand counter, dealer seat index, remaining deck (ints 0..51), community cards. |
| `stage` | 112 | `"between"`, `"bet"`, `"deal"`, `"runout"`, `"show"`, `"done"`. |
| `stage_t` | 113 | Countdown for the current stage. |
| `cur_bet`, `min_raise` | 114-115 | Current bet to call; minimum raise size. |
| `actor`, `act_t`, `tid` | 116-118 | Seat whose turn it is; seconds left; turn id (clients answer each `tid` once — table_ui.gd:34, 279-283). |
| `level`, `sb`, `bb` | 119-121 | Blind level index into `BLINDS` (69); small/big blind. |
| `clock`, `last_hand` | 122-123 | Match clock; `last_hand` set when `clock >= match_time` (481-483). |
| `wet`, `wet_next` | 124-125 | Sprinkler: first card shown through this hand / next hand. |
| `dead` | 126 | Cheat fines waiting in the pot; added to pot[0] at showdown (886-890). |
| `house_in`, `lost`, `start_total` | 127-129 | Chips injected (finder's fees) / gone (fell out of world) / started with; `conserved()` checks `chip_total() + lost == start_total + house_in` (563-564). |
| `result_text`, `ended` | 130-131 | Last hand result line; match finished. |
| `loose` | 132 | Chip-prop entity id → chips it represents. |
| `dog`, `dog_target`, `dog_t`, `dog_next`, `event_cd` | 133-137 | Biscuit the pot-stealing dog; chaos event cooldown. |
| `_gm_phi`, `_gm_target`, `_gm_t`, `_gm_caught_t`, `_gm_hold` | 138-142 | Grandma's gaze angle (xz plane), current target seat, retarget timer, "just caught someone" flash, lab override. |
| `_prev` | 143 | pid → last button bitmask (edge detection for sit/stand/trash-talk presses). |
| `_send_t`, `_dirty` | 144-145 | Broadcast throttle. |
| `_cans` | 146 | Soda-can prop entities (kept stocked at 5, 368-378). |
| `_order` | 147 | Seats from the dealer's left this hand (decides odd-chip splits, cards.gd:298-300). |
| `_hist` | 148 | hand_no → every card version dealt to each seat + who was shown + wet flag (leak lab + swap history). |
| `_bot_seq` | 149 | Bot id/name counter. |
| awards: `biggest, caught, sneaky, scavenged, dog_saves, hands_won, final_chips` | 150-157 | Match stats feeding the results card (995-1020). |

### Timing / tuning (game.gd:95-102, 59-93)

`turn_time = 18.0`, `think = (0.9, 2.4)`, `between_t = 3.0`, `deal_t = 1.1`, `show_t = 5.5`, `runout_t = 2.4`, `level_time = 90.0`, `match_time = 660.0` (95-102). Geometry: `TABLE_R = 2.3`, felt height `TY = 0.88`, chair ring `RING = 3.05`, `GRANDMA_A = -PI/2`, card/board sizes, cooler position (59-65). Rules: `START_CHIPS = 1000`, the 11-step `BLINDS` table, `MIN_SEATS = 6`, `MAX_SEATS = 12`, `BOT_BASE = 900`, `GRANDMA_PID = 990`, `PEEK_TIME = 1.5`, `SWAP_TIME = 1.2`, `GM_CONE = 15°`, `GM_TURN = 2.4 rad/s`, bot names, trash-talk lines (68-93).

### Client state (game.gd:159-177)

`_cs` = the latest per-player table state the server sent (160); `_ui` = the TableUI instance (161); the 3D table nodes `_vis/_sv/_pot_mm/_btn/_ring/_cone` etc. (162-176); `_spy` for the leak lab (177).

---

## 4. Flow

### Setup

- `_init()` (game.gd:180-185): title, `cam_dist = 5.5`, `cam_pitch = -30`, `spawn_center = (0, 1.2, 5)`, `allow_place = true`.
- `build_static()` (214-262) runs on **every peer** (mode.gd:2-3): hard walls via `wall_in()` (215), grass, fences, house wall + patio, the card table (three cylinders, 229-231), sign label, string lights (with `OmniLight3D` on non-dedicated, 243-248), cooler, grill, scenery models, and on non-dedicated peers the card atlas + `TableUI` (259-262).
- `server_start()` (279-336): lab speed-ups (280-293, see §10); `poker_eval` runs unit tests and returns (297-299). Seat count `n = clamp(max(6, humans), 2, 12)` (302); humans are spread evenly across seat indices, the rest become bots (303-314). Each seat gets a frozen chair vehicle (315-320, `_freeze_chair` 355-358) and 1000 chips (321); bot bodies spawn and sit (322-323, 361-365). Grandma gets her own chair + player body with `peer = 990` (324-330). `start_total` recorded (331), soda cans stocked (332), `stage = "between"`, `stage_t = 2.0` (333-334); the noleak lab spawns its spy client (335-336).
- Late joiners: `on_player_spawned()` (421-442) seats them, or takes over a bot's seat and chips (428-441), or they join "the rail" as hecklers (442). Leavers are replaced by a bot that keeps their chips warm (450-463).

### `server_tick(dt)` (game.gd:477-513)

Called by the host every physics tick (scripts/game.gd:379). Order:

1. `clock += dt`; at `match_time` set `last_hand` and announce "TIME! This is the LAST HAND." (480-483).
2. `_lab_tick` (484), `_grandma_tick` (485, gaze sweep + catches), `_seat_inputs` (486, cheats/stand/trash talk), `_check_leavers` (487), `_loose_tick` (488, chair-slap polling + banking loose chips), `_dog_tick` (489), `_bots_tick` (490).
3. Stage machine (491-508): `between` → `_start_hand()`; `bet` → `act_t` countdown → `_timeout()`; `deal` → `_deal_street()`; `runout` → `_runout_step()`; `show` → `_end_hand()`.
4. Broadcast every 0.3 s, or immediately when `_dirty` (509-513).

### A hand

- `_start_hand()` (567-636): reset per-seat fields; end the match if fewer than 2 players have chips or `last_hand` (582-585); `hand_no++`; blind level from `clock / level_time` (587-592); apply `wet` (593-594); fresh shuffled deck (596); mark live seats (597-606); rotate dealer to the next live seat (607); build `_order` from the dealer's left (608-612); deal 2 cards each (613-615); record the deal in `_hist` (616-619); post blinds — heads-up: dealer posts SB (620-624); `cur_bet = min_raise = bb` (625-626); maybe schedule the dog event (627-631, odds 0.22, or 1.0 in the cheats lab, 639-640); announce soaked cards (632-633); `stage = "bet"`; `_advance(bb_i)` (635-636).
- Betting: `act(i, kind, to)` (715-767) handles fold/check/call/raise/allin. A raise of at least `min_raise` reopens betting for everyone else; a **short all-in** lets callers answer but locks them from re-raising (744-752). `_advance()` (656-668): one live player left → `_win_uncontested()`; betting round done → `_end_street()`; else next actor who must act or match. `_set_actor()` (692-701) also drags a standing human back to their chair ("Grandma drags you back") and rolls the bot think delay. `_timeout()` (781-791) auto-checks or auto-folds.
- Streets: `_end_street()` (794-819) clears bets; 5 board cards → `_showdown()`; ≤1 player able to act → `"runout"` (cards up, equity shown, 807-817); else `"deal"`. `_deal_street()` (837-845) burns one card, deals flop/turn/river (`_deal_one_street` 822-834, announces e.g. "THE FLOP: Ks 7h 2d"), maybe starts the dog on the flop (833-834). `_runout_step()` (848-855) deals the rest with equity updates (`_update_equity` 858-867, `Cards.equity_known`, cards.gd:362-413).
- `_showdown()` (870-919): score every live hand with `Cards.eval` (882), build side pots from contributions + fold flags (`Cards.build_pots`, 885), add `dead` fines to pot[0] (886-890), pay out with `Cards.distribute` (891), announce winners with `Cards.describe` (903-915), `stage = "show"`.
- `_win_uncontested()` (922-939): last player takes the whole pot.
- `_end_hand()` (942-955): the dog returns the pot if still out (943-944); `stage = "between"`; chip-conservation warning (952-953); `_table_chaos()` rolls sprinkler (55%) or wind gust (1484-1520).

### Match end

- `_finish()` (962-979): `stage = "done"`, `ended = true`, snapshot `final_chips`, broadcast; lab reporting + `quit()` (970-979).
- `is_over()` (516-517) returns `ended`; the host then runs `finish_match()` (scripts/game.gd:386-387, 427-438) which shows the results card built from `results_text()` (995-1020): winner line, full standings, and awards (biggest pot, sleight of hand, lawn scavenger, dog whisperer, Grandma's naughty list).
- `hud()` (1023-1044): hand number, blinds + time to next blind, pot, top-4 stacks, last result, match countdown.

---

## 5. Networking

Server-authoritative, listen-server or dedicated (scripts/net.gd:74-84). The mode adds **four RPCs of its own**, all in `games/poker/game.gd`:

| RPC | Direction | Reliability | What it carries | Line |
|-----|-----------|-------------|-----------------|------|
| `_c_state(d)` | server → each client (`rpc_id` per peer; host pid 1 gets a direct local call) | reliable | The whole per-player table state for one peer: public table + that peer's private data | 1682-1686 |
| `_s_act(kind, amount)` | client → server | reliable | One betting action: `"fold" / "check" / "call" / "raise" / "allin"` + raise target; sender id maps to a seat via `_act_from()` (1703-1707) | 1697-1700 |
| `_c_spy_ask()` | server → spy client | reliable | (noleak lab only) "send me your report" | 2419-2421 |
| `_s_spy_report(rep)` | spy client → server | reliable | (noleak lab only) everything the spy ever saw; validated against `_hist`, prints the LAB line, quits | 2441-2485 |

**State push model** (`_broadcast()`, 1671-1679): every 0.3 s (or on `_dirty`, 509-513) the server builds one public snapshot `_public()` (1628-1642) — stage, hand no, blinds, pot, current bet, board, dealer, actor + timer, turn id, Grandma's gaze angle, per-seat rows (name, chips, bet, tot, flags bitfield, last action, card count, shown cards, soaked card, trash talk, wobble count, pid, equity) — then sends **each audience member** (players + spectators, `Net.audience()`, scripts/net.gd:372-373) their own `_private(pub, pid)` (1645-1668): seat index, own hole cards, own peek results, peek/swap progress, seated flag, private note, and betting `options_for()` when it's their turn. Hole cards of others appear only via `shown` (showdown/runout) or `pub` (soaked first card) — the privacy invariant (1626-1627).

**Turn dedupe:** `tid` increments per turn (694); the client UI records the `tid` it answered and ignores repeats (table_ui.gd:34, 279-283, 287, 403).

**Shared RPCs used** (defined in scripts/game.gd): `_c_load_mode` (213), `_c_spawn` (250), `_c_despawn` (289), `_c_fx` (1080, unreliable), `_c_sfx` (1102, unreliable), `_c_announce` (1126, reliable), `_c_hud` (broadcast at 422), and client input `_s_input_ex` (697, unreliable_ordered) which fills `game.inputs[pid] = {m, r, a, b, pc, gd, td, o}` (701-705; button bits documented at 612). Entities (chairs, players, props) sync through the standard spawn + 30 Hz snapshot path (scripts/game.gd:240-247, 708-719).

---

## 6. Physics and entities used

### Entities spawned

| Entity | Kind | Details | Line |
|--------|------|---------|------|
| Chairs (6–12 + Grandma's) | `vehicle` kind `"chair"` | RigidBody3D, preset mass 15, seat offset (0, 0.85, 0.05), parts = cylinder base + box back (nocol) + cylinder stem + sphere foot (scripts/entities/vehicle.gd:47-56). Poker spawns them with `no_drive`, `no_exit`, model `furniture/chair` (317-318, 324-325), then **freezes** them: `chair.freeze = true`, `action_cd = 1e9` (so a seated Slap is trash talk, not a chair boost), meta `poker_seat` (355-358). |
| Player bodies (humans, bots, Grandma) | `player` | RigidBody3D capsule radius 0.38 height 1.7, mass 60, `collision_mask = 3` (layer 1 world + layer 2 player-only barriers) (scripts/entities/player.gd:250-263). Bots get peer ids 900+ (game.gd:348-352, 361-365); Grandma peer 990 (73, 327-328). |
| Chip stacks (spilled) | `prop` | 1–3 cylinder props (radius 0.11, height 0.09 + white nocol rim), mass 0.8, `fragility: 0`, `bounce: 0.3`, random launch velocity (game.gd:1403-1424). Tracked in `loose[eid] = chips` (1422). |
| Soda cans | `prop` | Cylinder 0.06×0.2, mass 0.4, fragility 0, model `food/soda-can`; kept stocked at 5 by the cooler (368-378); blown by wind gusts (1516-1518); restocked when one falls out of the world (1474). |
| Biscuit the dog | `prop` | 9 parts (box body, sphere head, 2 ear boxes nocol, collar cylinder nocol, 4 leg boxes nocol), mass 14, fragility 0, `lock_tilt` (angular x/z locked, scripts/entities/prop.gd:127-129), `damp: 0.5`, status label "BISCUIT STOLE THE POT!", initial velocity (0, 3, 4) (game.gd:1523-1535). |

### Physics behaviour relied on

- **Seated bodies are driven by hand:** `vehicle_step()` (1585-1611) is called from the chair's `_physics_process` (scripts/entities/vehicle.gd:433); for `poker_seat` chairs it writes the driver's `global_transform` directly every tick (with lean-while-peeking and jolt-while-caught offsets, 1600-1608), zeroes `linear_velocity`, and returns true so the vehicle's own driving code is skipped. Seating itself (`seat_in`, scripts/entities/player.gd:2119-2125) switches the player to kinematic freeze with collision layers/masks 0.
- **Chip scattering + banking:** `spill()` throws chips with random impulses (1417-1421); `_loose_tick()` banks a loose chip prop when it is slow (`linear_velocity.length() <= 2.0`) and nobody is holding it, within 1.0 m (xz) of a chair or 0.6 m of the stack spot above the felt (1432-1458). Chips that fall out of the world (`kill_y` check, scripts/game.gd:604-607 → `on_prop_fell`, 1461-1474) are refunded to the poorest seat and counted in `lost` so conservation still holds.
- **Chair slaps:** polled from the chair's `last_toucher` meta (set by the generic grab/slap code, scripts/entities/player.gd:1514-1515, 1617, 1962, 2014); `chair_slapped()` spills 6% of the victim's stack (clamped to [bb, 4·bb]) unless Grandma is watching (1373-1399). Slapping Grandma's chair gets the slapper whacked (1355-1361); slapping Grandma herself also whacks (`on_slap`, 1477-1479 → `_whack` 1364-1370: `knock()` + `apply_central_impulse` scaled by mass).
- **Dog steering:** `apply_central_force` toward wandering targets, `angular_velocity.y` clamped to ±10, random hop impulses when on the ground (1558-1571); grabbing it (meta `grabbers > 0`) pays a finder's fee of 2·bb from `house_in` (1548-1557).
- **No joints, no driving:** chairs are frozen and `no_drive`; the only dynamic bodies are chip props, cans and the dog.
- **Layers:** hard walls are `Build.barrier` — StaticBody3D on collision layer 2 that only players collide with (scripts/build.gd:705-716; `wall_in`, scripts/modes/mode.gd:227-244).

---

## 7. Player input used

Button bitmask sent by clients (scripts/game.gd:612): `1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch`. Defaults (scripts/controls.gd:14-19): jump = Space/A, grab = left mouse/RT, slap = right mouse/RB, use = E/X, sprint = Shift/LB.

**Seated** (`_seat_inputs`, game.gd:1105-1147; edge detection against `_prev`, 1123-1124):

| Input | Bit | Effect | Line |
|-------|-----|--------|------|
| {use} press | 8 | Stand up from the chair | 1134-1136 |
| {slap} press | 4 | Trash talk (3.5 s cooldown, random line) | 1137-1138, 1247-1254 |
| {grab} hold | 2 | Peek at a neighbour's card (needs `PEEK_TIME` 1.5 s; not on your own turn) | 1139, 1179-1202 |
| {sprint} hold | 16 | Sleeve swap (needs `SWAP_TIME` 1.2 s; once per hand; replaces your worst card with `deck.pop_back()`) | 1140, 1197-1200, 1226-1238 |
| move vector `m` | — | While peeking, picks which neighbour (left/right candidates, dot-product with stick direction) | 1158-1176 |

**Standing:** {use} press within 2.2 m (xz) of your chair sits you back down (1141-1144). {slap} next to someone else's chair spills their chips (prompt at 1735; handling 1348-1399). Carrying loose chips to your chair banks them (1432-1458).

**Betting panel** (client-side, table_ui.gd:341-370): {move_left}/{move_right} cycle FOLD / CHECK-CALL / RAISE / ALL IN (346-351); {move_up}/{move_down} or the mouse wheel adjust the raise amount in big-blind steps with repeat (352-366, 380-385); {jump} or {grab} confirms and calls `mode.send_act(kind, amount)` (369-370, 388-405). The panel only shows on your turn and only until you answer that `tid` (277-290).

**HUD prompts:** `prompt_for()` (1716-1738) — "sit down" near your chair, "spill X's chips" near theirs, "BUSTED"; `drive_prompt_for()` (1741-1747) — the seated control cheat-sheet while riding a chair. Both are called from scripts/entities/player.gd:2505-2506, 2539-2540.

---

## 8. Visuals / audio built

### World (build_static, game.gd:214-262)

Grass box, fence walls, house back wall with door + windows, patio slab, the card table (leg + wooden rim + green felt cylinders, 229-231), a "BACKYARD POKER / house rules: Grandma's" label (232), four string-light poles with coloured bulbs and `OmniLight3D`s on non-dedicated peers (234-249), cooler + grill (251-254), and Kenney models: `holiday/lights-colored`, `furniture/loungeChair`, `furniture/pottedPlant` ×2, `nature/tree_oak` (249-258).

### The 3D table (client only, `_build_vis` 1923-2009, `_update_vis` 2012-2090)

- **Cards:** `QuadMesh` (hole 0.22×0.30, board 0.26×0.355) with a per-face `StandardMaterial3D` sampling the atlas via `uv1_scale`/`uv1_offset` (`_card_mat`, 1794-1809); face −2 hidden, −1 face down, 0..51 face up; flip and drop-in animations (`_set_card` 1830-1850, `_anim_card` 1853-1873).
- **Chip stacks:** `MultiMeshInstance3D` over a small `CylinderMesh` (0.055 radius, 0.018 height) with per-instance vertex colours from `CHIP_COLS` (1876-1920); stacks capped at 36/12/60 instances for seat/bet/pot.
- **Labels:** per-seat `Label3D`s for chips, last action (colour-coded), equity %, trash talk; pot label; all constant-screen-size via `_small()` (`fixed_size`, `pixel_size`, 2490-2495).
- **Dealer button:** white cylinder + "D" label that moves to the dealer's seat (1966-1976, 2071-2075).
- **Actor ring:** emissive `TorusMesh` pulsing under the active seat, with a "THINKING... n" label (1978-1991, 2076-2086).
- **Grandma's glare:** a see-through unshaded cone from her head, yellow normally, red while she has just caught someone (1992-2009, 2087-2090).
- **Seated camera:** while seated, the mode overrides the orbit camera with a fixed behind-and-above-your-chair transform via `rig.override_xf` (`_seat_cam`, 1770-1786; scripts/camera_rig.gd:29, 188-197).

### Screen UI (table_ui.gd)

`CanvasLayer` (layer 5, 43-46): your two hole cards as `TextureRect`s with `AtlasTexture` regions (212-220, 256-263, dimmed when folded 265-267); hand-name label ("Pocket Kings", "Ace-King suited", or `Cards.describe` post-flop, 238-245, 268-270); the 4-box betting panel with colour-coded selection and scale pop (408-431); turn timer bar (295-298); peek/sleeve cheat meter (303-312); "You peeked: ..." list (313-324); fading private notes (325-333). Hidden with `--no-hud` (197-198). Key names come from the HUD's `key_of`/`_fill` so prompts match the player's bindings (227-234; scripts/ui/hud.gd:534-577).

### Sound and FX

| Event | Where | Line |
|-------|-------|------|
| `Audio.at("click")` on every betting action | `act()` | game.gd:765 |
| `Audio.at("jingle")` at showdown | `_showdown()` | 916 |
| `Audio.at("grab")` on sleeve swap | `_swap_success()` | 1237 |
| `Audio.at("impact_light")` when chips spill | `spill()` | 1423 |
| `Audio.ui("announce")` when your turn starts | table_ui.gd:283 | |
| `Audio.ui("click")` panel move / confirm | table_ui.gd:348, 351, 404 | |
| `game.fx("poof")` hand start, bets, street deals, dog despawn | 634, 778, 832, 1576 | |
| `game.fx("slap")` caught cheating, Grandma whacks you | 1327, 1370 | |
| `game.fx("splash")` sprinklers | 1503 | |
| `game.fx("steam")` wind gust | 1519 | |

`game.fx` spawns the visual **and** plays the matching sound on every peer (scripts/game.gd:1073-1077); "slap" has no special particle case so it draws the default grey puff (scripts/fx.gd:153-176) plus the `audio/slap/` wooshes. Sound files exist for all of these (`audio/click`, `audio/jingle`, `audio/grab`, `audio/impact_light`, `audio/announce`, `audio/slap`, `audio/poof`, `audio/splash`, `audio/steam`).

**Music:** `META.music = "casino"` (game.gd:35) → `Music.set_for()` reads it (scripts/music.gd:39-51) → the casino set.

---

## 9. Bots

Bots are **mode-internal** — they do not use `scripts/bots.gd` filler or `scripts/bot_brain.gd` steering.

- **Seating:** the table is filled to at least 6 seats with bots named from `BOT_NAMES` (game.gd:70, 78-79, 302-314, 348-352); each gets a real player body (peer 900+) that sits in its chair (361-365). Joining humans take over bot seats and chips (428-441); leavers are replaced by "(bot)" bodies that keep their chips (450-463).
- **Decisions** (`bot_decide`, 1074-1100): simulated equity via `Cards.equity(hole, board, n_opp, 110)` (1080; cards.gd:330-357), `strength = equity / fair_share`, pot odds from `to_call / (pot + to_call)` (1084), and a per-bot personality `pers = {aggr: 0.2-0.8, bluff: 0.03-0.12, loose: -0.04..0.06}` rolled at seat creation (344). Rules of thumb: short-stack shove with a decent hand (1087-1089); c-bet 45-90% of pot when free and strong or bluffing (1091-1092); value-raise 60-100% of pot when very strong (1094-1095); call when equity beats odds by 3% or it's a cheap look (1096-1097); occasional bluff raise (1098-1099); otherwise fold (1100).
- **Pacing:** each turn waits `think` seconds (0.9-2.4, rolled in `_set_actor`, 697) before acting (`_bots_tick`, 1058-1068). In labs everything acts instantly (`_auto`, 275-277; speed-ups 280-293).
- **Hijinks:** bots occasionally lean in for a peek on their own (0.6%/s chance, 1056-1057) and trash-talk after a raise/all-in (25%, 1069-1070). They can be caught by Grandma like anyone else (1280-1283, 1342-1343).
- **Timeouts:** a human who runs out the 18 s turn clock auto-checks/folds and is announced (781-791); `timeouts` is tracked per seat (345) and reset on any real action (762-763).

---

## 10. Labs

Listed in `META.labs` (game.gd:51) and run by `tools/check_game.sh poker` (tools/check_game.sh:55-64), which also runs the generic `smoke` lab (44) — poker handles `smoke` inside `_finish()` (game.gd:970-974: needs ≥3 hands, conserved chips, then quits). All labs but `poker_match` run at speed (`_lab_speed`, 271-272: turn 3 s, match 160 s, level 12 s, 280-288).

| Lab | Where | What it checks |
|-----|-------|----------------|
| `poker_eval` | `_lab_eval()` 2104-2229 | Pure unit tests: one hand of every category in order and strictly increasing (2110-2120); 17 beat-pairs covering kickers, the wheel, steel wheel vs full house, quads kicker, full-house pair order, flush 5th/2nd card, 6-high straight vs wheel, broadway, trips/two-pair/second-pair/pair kickers, high-card 5th card, aces-vs-kings (2122-2146); no wrap-around straights (2148-2150); ties play the board, suits never break ties (2152-2157); `describe()` strings (2159-2164); fast `eval` agrees with `eval_brute` on 3000 random hands (2166-2174); side-pot build + three payout cases incl. odd-chip split left of the dealer and uncalled-bet return (2176-2206); equity sanity AA-vs-1 and AA-vs-KK-on-the-turn (2208-2215); the card atlas loads, imported or as raw PNG (2217-2224). |
| `poker_cheats` | `_lab_cheats()` 2253-2377 | Scripted host (inputs injected via `s.lab_b`/`s.lab_m`, 1125-1127; event odds forced to 1.0, 639-640): peek unseen → sleeve swap unseen → deck stays unique + history records the swap → get caught by Grandma (fine, conservation) → slap a chair (spill, loose props exist) → carry chips to your chair (banked, scavenged stat) → grab the dog (finder's fee) → play the hand out; every step re-checks `conserved()` and `_lab_all_cards_unique()` (2239-2250). 120 s stuck timeout (2255-2258). |
| `poker_noleak` | `_lab_noleak()` 2405-2416, `_spawn_spy()` 2387-2395, `_spy_record()` 2424-2438, `_s_spy_report()` 2441-2485 | Spawns a **real second headless client** (`OS.create_process`, `--lab=poker_spy`, port from `--port=` or 7899, 2388-2394). The spy records every `_c_state` it receives (1685-1686). After 10 hands the server asks for the report (2414-2416); the server then verifies: every hole card the spy saw was actually dealt to that seat in that hand (`_hist`), shown cards only appear at showdown/runout and match the deal, soaked cards only on wet hands, and the spy never got peek data without peeking (2443-2484). Busted bots rebuy so the game lasts (577-581); a sprinkler hand is forced at hand +2 (1487-1489). |
| `poker_match` | `_finish()` 975-979 | Full-length bot match at normal speed: expects 3.0-15.5 minutes, ≥1 winner, conserved chips, then quits. |

`lab.sh` has **no** scenario for this mode (`mode_of()` has no poker case, lab.sh:5-90); the similarly named `casino_poker` is the lobby's casino poker table (scripts/lobby/casino/poker_lab.gd), a different game that happens to reuse `games/poker/cards.gd` (poker_lab.gd:20).

Unstuck hook: `unstuck_allowed()` refuses while seated ("press Use to stand up first") (2500-2503).

---

## 11. Port risks

### 11.1 Physics (Jolt / Godot RigidBody3D specifics)

- **Hand-driven seated bodies:** the server writes `global_transform` directly on a kinematic-frozen RigidBody3D every physics tick and zeroes velocity (game.gd:1585-1611; player.gd:2119-2125). In Unity this is a kinematic Rigidbody with transform writes + snapshot interpolation; the lean/jolt offsets (1600-1608) are pure math and port easily.
- **Chip props:** dynamic bodies with `bounce: 0.3` and randomised launch impulses (1417-1421). Scatter distance will differ between physics engines, but chip conservation is value-based (`loose[eid]`, 1422) and banking is a proximity + speed check (1440-1447), so the game stays correct even if bounces differ. Props falling out of the world are caught by a `kill_y` check and refunded to the poorest seat (scripts/game.gd:604-607; game.gd:1461-1470).
- **Dog:** `apply_central_force` + clamped `angular_velocity.y` + random hop impulses (1558-1571) and `lock_tilt` axis locks (prop.gd:127-129). Force-based steering is engine-sensitive; tune forces per engine.
- **Whacks:** `knock()` + `apply_central_impulse` scaled by mass (1364-1370) — impulse semantics are standard, low risk.
- **Frozen chairs:** `freeze = true` on a RigidBody3D (356) plus `vehicle_step` returning true to bypass the vehicle's own physics (vehicle.gd:433). Straightforward (static/kinematic body in Unity), but note the chairs still need to be *networked entities* (spawned via `_c_spawn`, despawned on player leave, 436-438).

### 11.2 Godot-only APIs with no direct Unity equivalent

- `MultiMeshInstance3D` chip stacks with per-instance colour (1876-1920) → Unity GPU instancing (`DrawMeshInstanced` / GPU instanced shader).
- Card quads with atlas UV offsets via `uv1_scale`/`uv1_offset` (1794-1809) → Unity material tiling/offset or per-card sprites; the atlas is 14×4 cells of 140×190 (cards.gd:6-7).
- `Label3D` with `fixed_size`/`pixel_size`/`no_depth_test` (build.gd:527; game.gd:2490-2495) → TextMeshPro with constant screen size.
- `TorusMesh` actor ring, `CylinderMesh` glare cone, `QuadMesh` cards (1978-2009, 1812-1826) → simple mesh primitives.
- `AtlasTexture` regions in the screen UI (table_ui.gd:212-220) → Unity sprite atlas / UV rects.
- `CanvasLayer` UI (table_ui.gd:1) → UGUI; `Control` anchors/offsets used throughout `_ready()` (48-198).
- Tween-based one-shot FX (scripts/fx.gd:179-183) and `GPUParticles3D` bursts (fx.gd:186-205).
- `OmniLight3D` string lights (243-248).
- `OS.create_process` for the spy client and `get_tree().quit()` in labs (2394, 974, 979, 2229, 2377, 2412, 2485) — lab-only, can be dropped or re-harnessed.
- `FileAccess` + `Image.load_png_from_buffer` atlas fallback (cards.gd:24-35) — lab-only robustness path.
- Physics interpolation for puppet smoothing (scripts/main.gd:47-48) → Unity interpolation or snapshot lerp.

### 11.3 Networking model

- **Per-player private payloads:** `_broadcast()` sends a *different* dictionary to every peer (`_private(pub, pid)`, 1671-1679). Unity networking (Netcode for GameObjects, NGO, Mirror, KCP) must support per-client RPC targets with arbitrary dictionaries; this is the single most important structural difference from broadcast-only modes.
- **Reliability mix:** state + actions + announces are reliable; FX/SFX/input are unreliable (ordered or not). Keep the same split or the table will stutter on loss.
- **Turn id (`tid`)** dedupe (118, table_ui.gd:279-283) must survive reordering/duplicates.
- **Broadcast cadence:** 0.3 s + dirty-flag (509-513); the betting panel's timer bar interpolates `act_t` client-side from `at`/`tt` (table_ui.gd:295-298).
- **Input:** clients send a button bitmask + move vector over unreliable_ordered with press counters (scripts/game.gd:610-705); poker only reads `b` and `m` (1120-1123), so the press-counter machinery is not strictly needed here, but the bitmask convention is.

### 11.4 Rules edge cases that must be reproduced exactly

- Short all-ins: callers may answer but not re-raise (`lock`, 744-752); `_broke_check()` turns a stack knocked to 0 outside betting into an all-in for what it already put in (1310-1318).
- Side pots with uncalled-bet return and folded-money handling (`Cards.build_pots`, cards.gd:266-295); odd chips go to the first winner left of the dealer (`_order`, cards.gd:318-323).
- Heads-up blinds (dealer = SB, 620-624).
- Chip conservation accounting (`dead`, `house_in`, `lost`, `conserved()`, 126-129, 563-564) — the labs assert it; keep the same bookkeeping or the tests (and trust) break.

### 11.5 Determinism and randomness

- Deck shuffle, equity simulations and event rolls all use Godot's global `randf()`/`randi()`/`shuffle()` on the **server only** (cards.gd:75, 344, 392; game.gd:629, 1056). No lockstep, so no determinism requirement — but if the Unity port ever moves logic client-side, seed carefully.
- `_hist` grows with every hand (148, 616-619); fine for 11 minutes, worth bounding in a longer port.

### 11.6 Things that are easy to miss

- The mode extends `mode.gd` directly, **not** `round_mode.gd` (game.gd:1, 4): no rounds, no best-of-3, its own `is_over()`/`results_text()`/`hud()`.
- `build_static()` runs on every peer and must stay deterministic (mode.gd:2-3); the `Net.dedicated` guards (243, 259) keep lights/UI off headless servers.
- Grandma and bots are **player entities with fake peer ids** (990, 900+) (73, 327-328, 348-352) — they ride the normal player spawn/snapshot path; `on_player_spawned` filters them out (422-423).
- The seated camera override (`rig.override_xf`, 1770-1786) is cleaned up in `_exit_tree` (1789-1791).
- `prompt_for`/`drive_prompt_for`/`vehicle_step`/`on_prop_fell`/`on_slap`/`on_player_spawned`/`on_player_fell` are mode hooks called by shared code (scripts/game.gd:309, 603, 607, 908-910; scripts/entities/vehicle.gd:433; scripts/entities/player.gd:2505-2540) — the Unity port needs equivalent hook points.