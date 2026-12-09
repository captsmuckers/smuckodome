> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Backyard Blackjack (`blackjack`) — Lab Test Specification

Every lab scenario for the `blackjack` mode, written as a test specification for the Unity port.
Each lab's checks are described exactly as the code makes them; nothing here judges or changes them.

Where the labs live:

- There is **no `*_lab.gd` file** for this mode. `games/blackjack/` contains only `game.gd`, `rules.gd` and the two PNGs.
- All lab logic is inside `games/blackjack/game.gd` (the "test bots and labs" section, `game.gd:1575-1784`), plus the pure unit tests in `games/blackjack/rules.gd:206-287`.
- The mode's META lists four labs: `"labs": ["bj_rules", "bj_holecard", "bj_hijinks", "bj_npcs"]` (`game.gd:54`).
- `lab.sh` has **no blackjack scenario**: its `mode_of()` has no `bj_*` case and falls through to `*) echo lab ;;` (`lab.sh:88`), and the scenario list (`lab.sh:91`) contains no `bj_*` names. Blackjack's labs are run by the add-on harness `tools/check_game.sh` instead.
- The generic `smoke` lab is not in META.labs, but the harness runs it first for every game (`check_game.sh:44`), and the mode has its own smoke setup, so it is specified here too.

## How the labs are run

Harness: `LAB_PORT=<7800-7999> tools/check_game.sh blackjack [--no-shot]` (`check_game.sh:3`).

- Per-lab command (`check_game.sh:36-40`):
  `timeout 800 godot --headless --path . --fixed-fps 60 -- --host --port="$PORT" --name=Check --mode=blackjack --lab=<lab>`
  where `PORT` is `${LAB_PORT:-7899}` (`check_game.sh:15`).
- Order: the `smoke` lab first (`check_game.sh:44`), then each lab in `META.labs` in order (`check_game.sh:56-64`; the list is parsed out of META at `check_game.sh:56`). Each lab is a fresh godot process (`run()` at `check_game.sh:36-40`, called at `:44` and `:58`).
- `--no-shot` skips the vote-menu screenshot step, which is not a lab check (`check_game.sh:13,72-81`).
- CI: `tools/all_tests.sh` turns every `games/*/` folder into a `game:<id>` job (`all_tests.sh:10-15`), and `tools/lab_parallel.sh` runs `LAB_PORT=$port tools/check_game.sh blackjack --no-shot` for it (`lab_parallel.sh:134`).

Flags: `--headless` (no window), `--fixed-fps 60` (fixed 60 Hz tick), `--host` (this process is the server; the host player is pid 1), `--port=N`, `--name=Check` (display name), `--mode=blackjack`, `--lab=<scenario>` (parsed at `scripts/main.gd:57-60,63-65`; stored in `Net.lab`, `scripts/net.gd:39`). The host adds itself to the roster at startup (`scripts/net.gd:83`), so `Net.players.size()` is 1 in these runs.

`--short` (`Net.short_rounds`, `scripts/main.gd:58`, `scripts/net.gd:37`) would set `hands_total = 3` (`game.gd:248-249`), but the per-lab `match` statement runs afterwards (`game.gd:250-258`) and overrides it, so the lab hand counts are unaffected.

Harness verdict (what makes a lab pass or fail):

- The lab must print a line starting with `LAB <name>` (`check_game.sh:47,59`); only the first such line is used (`head -1`).
- `smoke`: the line must exist and must not contain `FAIL` (`check_game.sh:48-52`).
- META labs: the line must exist and must not contain `fail` case-insensitively (`check_game.sh:59-62`).
- No `SCRIPT ERROR`, `Parse Error`, `Compile Error` or `skipped:` anywhere in the log (`check_game.sh:41,45,53,63`).
- Exit code 0 prints `READY FOR REVIEW: games/blackjack` (`check_game.sh:85-86`).
- In `lab_parallel.sh`, a `game:*` job fails on any `^  FAIL` line (except the "files outside" scope check) or a missing `READY`/`NOT READY` line (`lab_parallel.sh:153-155`).

## Shared lab machinery

- **RNG:** every lab except `bj_rules` seeds the mode rng to **1234** (`game.gd:246-247`). `bj_rules` runs and quits before that line (`game.gd:240-245`).
- **Bots:** `_spawn_bots(n)` spawns fake players with peer ids **900+k** as real `"player"` entities and seats them (`game.gd:373-378`, `game.gd:345-359`).
- **Bot driving:** `_drive_bots` -> `_bot_input` (`game.gd:1579-1589`, `game.gd:1592-1626`). In every lab except `bj_hijinks` the **host (pid 1) is also bot-driven** (`game.gd:1584-1585`). Bot behaviour:
  - out of its chair: walks back; presses use (button 8) when within **1.3 m** of the chair (`game.gd:1598-1608`);
  - bet: aims for bet step `2 + (pid % 3)`; grab (2) raises, slap (4) lowers, jump (1) locks (`game.gd:1613-1616`);
  - play: basic strategy via `_npc_choice`, mapped to buttons `{H:2, S:4, D:1, P:16}`, acting while the decision timer has more than 0.3 s left (`game.gd:1619-1622`);
  - pay: takes the double-or-nothing flip when `pid % 2 == 0` (`game.gd:1623-1625`).
- **Button bitmask:** 1 = jump, 2 = grab, 4 = slap, 8 = use, 16 = sprint (`scripts/game.gd:612`; default bindings `scripts/controls.gd:14-19`).
- **Input edges:** the server edge-detects presses as `pressed = b & ~prev` per tick (`game.gd:521-525`), so a scripted press must alternate press/release to register.
- **`_lab_finish`** (`game.gd:1641-1669`), shared by `smoke`, `bj_holecard` and `bj_npcs`:
  - `stacks_moved` = number of seats whose chips differ from `START_CHIPS` (500, `game.gd:58`) or that took a loan (`game.gd:1642-1644`, reported at `:1650`). Reported only, never judged.
  - `winners` = number of entries in `awarded` with kind `"win"` (`game.gd:1646-1649`). These come from `results_text()` (`game.gd:1645`), which counts only non-NPC seats (`game.gd:1091-1093`), finds the biggest `chips - loan` (`game.gd:1095-1101`), and gives every tied winner a `"Blackjack winner"` win award (`game.gd:1108-1109`; `scripts/modes/mode.gd:388-390`).
  - Fail if `phase != "done"` -> `"the match never ended"` (`game.gd:1652-1653`); fail if `winners == 0` -> `"no winner"` (`game.gd:1654-1655`).
  - Prints `LAB <name> [FAIL: <reason> ]{hands, t, winners, results_chars, stacks_moved, ...}` (`game.gd:1650,1667`), clears the bots and quits (`game.gd:1668-1669`).
- **`_lab_tick`** (`game.gd:1629-1638`): `smoke`, `bj_holecard` and `bj_npcs` finish when `phase == "done"` or `elapsed > 900.0` s (`game.gd:1631-1633`). `bj_hijinks` runs its script each tick and fails if `elapsed > 120.0` s (`game.gd:1634-1638`).

---

## Lab: `smoke`

Generic harness lab (not in META.labs); the harness runs it first for every game (`check_game.sh:44`).

**How it is run:** `... --mode=blackjack --lab=smoke` (`check_game.sh:39,44`).

**What it sets up** (`game.gd:246-280`):

- rng seeded to 1234 (`game.gd:246-247`).
- `hands_total = 4` (`game.gd:251-252`).
- humans counted as `Net.players.size() + 3` (`game.gd:261-263`) -> host plus 3 counted bots.
- no NPC neighbours (only labs `""` and `bj_npcs` get them, `game.gd:267-268`).
- `two_tables = humans + npc_n > 7` -> `4 > 7` is false, so only table 0 is open (`game.gd:269-271`).
- 3 lab bots spawned, peer ids 900, 901, 902 (`game.gd:276-277`, `game.gd:373-378`).
- chaos events (sprinklers / cat-knocks-the-shoe) are disabled (`game.gd:996`).
- the host is bot-driven (`game.gd:1584-1585`).

**Checks it makes:**

1. The match must reach phase `"done"`; otherwise FAIL `"the match never ended"` (`game.gd:1652-1653`). The finish trigger is `phase == "done"` or `elapsed > 900.0` s (`game.gd:1631-1633`).
2. At least one `"win"` award must exist (`winners > 0`); otherwise FAIL `"no winner"` (`game.gd:1646-1649,1654-1655`).

`stacks_moved` is reported but not judged (`game.gd:1642-1644,1650`).

**What it prints:** `LAB smoke {"hands": <hand_n>, "t": <elapsed snapped to 0.1 s>, "winners": <n>, "results_chars": <length of results text>, "stacks_moved": <n>}` (`game.gd:1650,1667`). The harness requires this line and no `FAIL` in it (`check_game.sh:47-52`).

---

## Lab: `bj_rules`

Pure unit tests of the card rules (`games/blackjack/rules.gd`), run before any match exists (`game.gd:11`, `rules.gd:3`).

**How it is run:** `... --mode=blackjack --lab=bj_rules` (`check_game.sh:39,56-58`; META `game.gd:54`).

**What it sets up:** `server_start` randomises the rng (`game.gd:239`), then immediately calls `Rules.self_test()` (`game.gd:240-241`) — no tables, no seats, no rng seeding (it quits before `game.gd:246-247`) — and quits the process (`game.gd:244`). `self_test` (`rules.gd:207-287`) uses a `check` closure that counts a pass or collects the failure message (`rules.gd:208-214`). Card encoding in the tests: A=0, 2..9 = 1..8, 10 = 9, J = 10, Q = 11, K = 12 (spades), hearts +13; helper `c(n) = n - 1` gives pip card n as a spade (`rules.gd:215-220`).

**Checks it makes** — 55 assertions, each a `check.call` line:

Hand totals and descriptions (`rules.gd:221-234`):

1. A + 6 totals `[17, true]` — "A6 is soft 17" (`rules.gd:221`).
2. A + 6 + 5 totals `[12, false]` — "A65 is hard 12" (`rules.gd:222`).
3. A + A totals `[12, true]` — "AA is soft 12" (`rules.gd:223`).
4. A + A + 10 totals `[12, false]` — "AAT is hard 12" (`rules.gd:224`).
5. A + A + A + A + 7 totals `[21, true]` — "AAAA7 is soft 21" (`rules.gd:225`).
6. K + Q + 2 totals `[22, false]` — "KQ2 busts" (`rules.gd:226`).
7. `is_bust(K, Q, 2)` is true — "KQ2 is bust" (`rules.gd:227`).
8. `is_blackjack(A, K)` is true — "AK is blackjack" (`rules.gd:228`).
9. `is_blackjack(A, K, from_split=true)` is false — "AK after a split is not blackjack" (`rules.gd:229`).
10. `is_blackjack(7, 7, 7)` is false — "777 is not blackjack" (`rules.gd:230`).
11. `describe(A, 6)` == `"soft 17"` (`rules.gd:231`).
12. `describe(A, K)` == `"BLACKJACK"` (`rules.gd:232`).
13. `describe(K, Q, 5)` == `"BUST 25"` (`rules.gd:233`).
14. `total(A, -1)` == `[11, true]` — a face-down card (-1) is not counted (`rules.gd:234`).

Dealer (`rules.gd:236-241`):

15. `dealer_hits(K, 6)` is true — dealer hits 16 (`rules.gd:236`).
16. `dealer_hits(K, 7)` is false — stands on hard 17 (`rules.gd:237`).
17. `dealer_hits(A, 6)` is false — stands on soft 17 (S17) (`rules.gd:238`).
18. `dealer_hits(A, 5)` is true — hits soft 16 (`rules.gd:239`).
19. `dealer_hits(A, A, 2, 2)` is true — hits AA22 (soft 16) (`rules.gd:240`).
20. `dealer_peeks` is true for an ace, a queen and a ten, and false for a 9 — "dealer peeks under A and tens only" (`rules.gd:241`).

Splits and doubles (`rules.gd:243-251`):

21. `can_split(8, 8, 1 hand)` is true (`rules.gd:243`).
22. `can_split(K, 10, 1 hand)` is true — equal value can split (`rules.gd:244`).
23. `can_split(8, 9, 1 hand)` is false (`rules.gd:245`).
24. `can_split(8, 8, MAX_HANDS)` is false — no more than 4 hands (`rules.gd:246`; `MAX_HANDS` = 4, `rules.gd:16`).
25. `can_split(A, A, 2 hands, split_aces=true)` is false — split aces don't re-split (`rules.gd:247`).
26. `can_split(8, 8, 2)` is false — three cards can't split (`rules.gd:248`).
27. `can_double(5, 6)` is true — double on any first two cards (`rules.gd:249`).
28. `can_double(5, 3, 3)` is false — no double on 3 cards (`rules.gd:250`).
29. `can_double(A, 9, split_aces=true)` is false — no double on split aces (`rules.gd:251`).

Payouts — `payout(cards, from_split, bet, dealer, hot)` (`rules.gd:253-267`):

30. Blackjack vs a non-blackjack dealer, bet 20 -> returns 50 (3:2) (`rules.gd:253`).
31. Bet 25 -> returns 62 (3:2 rounded down: profit `25 * 3 / 2` = 37) (`rules.gd:254`; `rules.gd:124`).
32. 21 made after a split, bet 20 -> returns 40 (pays 1:1) (`rules.gd:255`).
33. Blackjack vs dealer blackjack, bet 20 -> returns 20 (push) (`rules.gd:256`).
34. 21 (K, 9, 2) vs dealer blackjack -> returns 0 (loses) (`rules.gd:257`).
35. 18 vs 17, bet 20 -> returns 40 (`rules.gd:258`).
36. 17 vs 17, bet 20 -> returns 20 (push) (`rules.gd:259`).
37. 16 vs 17, bet 20 -> returns 0 (`rules.gd:260`).
38. 16 vs a busting dealer (K, 6, K = 26), bet 20 -> returns 40 (`rules.gd:261`).
39. Player bust (K, 6, K) vs a busting dealer -> returns 0 (a bust loses even if the dealer busts) (`rules.gd:262`).
40. Doubled 21 (5, 6, K), bet 40, vs 17 -> returns 80 (double bet) (`rules.gd:263`).
41. Hot seat, 18 vs 17, bet 20 -> returns 60 (profit 20 paid twice: `20 + 2*20`) (`rules.gd:264`).
42. Hot seat blackjack, bet 20 -> returns 80 (`20 + 2*30`) (`rules.gd:265`).
43. Hot seat, 16 vs 17 -> returns 0 (loses normally) (`rules.gd:266`).
44. Insurance: `insurance_cost(25)` == 12; `insurance_payout(10, dealer A,K)` == 30; `insurance_payout(10, dealer A,9)` == 0 — insurance costs half the bet and pays 2:1 (`rules.gd:267`; `rules.gd:137-142`).

Shoe (`rules.gd:269-276`):

45. `new_shoe` with an rng seeded to 7 (`rules.gd:269-271`): shoe size == 312, 52 distinct cards, every card appears exactly 6 times (min == max == 6) — a 6-deck shoe (`rules.gd:275`; `DECKS` = 6, `rules.gd:14`).
46. `needs_shuffle(full shoe)` is false and `needs_shuffle(first 70 cards)` is true — reshuffle below 25% penetration (threshold `52 * 6 * 0.25` = 78 cards) (`rules.gd:276`; `RESHUFFLE_AT` = 0.25, `rules.gd:15,107-108`).

Basic strategy — `basic(cards, up, can_dbl, can_spl)` (`rules.gd:278-286`):

47. 16 vs 7 -> `"H"` (hits) (`rules.gd:278`).
48. 16 vs 6 -> `"S"` (stands) (`rules.gd:279`).
49. 11 vs 10, can double -> `"D"` (doubles) (`rules.gd:280`).
50. 8,8 vs 10, can split -> `"P"` (splits) (`rules.gd:281`).
51. A,A vs 6, can split -> `"P"` (`rules.gd:282`).
52. 10,K vs 6 -> `"S"` (tens stand) (`rules.gd:283`).
53. Soft 18 (A,7) vs 9 -> `"H"` (hits) (`rules.gd:284`).
54. Soft 18 (A,7) vs 4, cannot double -> `"S"` (stands when it can't double) (`rules.gd:285`).
55. 2,2 vs 4, can split -> `"P"` (`rules.gd:286`).

**Pass criterion:** zero failing checks. The `FAIL ` prefix is printed only when the failure list is non-empty (`game.gd:242-243`).

**What it prints:** `LAB bj_rules {"passed": <n>, "broken": [<messages>]}`, or `LAB bj_rules FAIL {"passed": <n>, "broken": [...]}` when any check fails (`game.gd:242-243`), then the process quits (`game.gd:244`).

---

## Lab: `bj_holecard`

Checks that the dealer's hole card never leaves the server before it is turned over (`game.gd:24-26`).

**How it is run:** `... --mode=blackjack --lab=bj_holecard` (`check_game.sh:39,56-58`; META `game.gd:54`).

**What it sets up** (`game.gd:246-280`):

- rng seeded to 1234 (`game.gd:246-247`).
- `hands_total = 10` (`game.gd:253-254`).
- humans counted as `Net.players.size() + 3` (`game.gd:261-263`) -> host plus 3 counted bots.
- no NPC neighbours (`game.gd:267-268`); `two_tables` false (`4 > 7` is false, `game.gd:269-271`).
- 3 lab bots spawned (`game.gd:276-277`).
- chaos events disabled (`game.gd:996`).
- the host is bot-driven (`game.gd:1584-1585`).

**Checks it makes:** every outgoing public state is inspected. `_send_state` runs when the state is dirty or every 0.5 s (`game.gd:558-560`, `game.gd:1042-1044`), and for this lab calls `_lab_check_state(st)` on the state dict before it is sent (`game.gd:1046-1047`). That dict is exactly what `_public_state` builds and `_c_table` sends to every peer (`game.gd:1018-1039`, `game.gd:1052-1056`); the hole card is masked to -1 there until `revealed` (`game.gd:1021-1023`).

In `_lab_check_state` (`game.gd:1674-1687`):

1. A `states` counter increments for every state checked (`game.gd:1675`).
2. For each table that already has 2 or more cards (`game.gd:1676-1680`):
   - **Before the reveal** (`real.revealed` false): a `hidden` counter increments (`game.gd:1681-1682`), and a **leak** is counted if any of these hold (`game.gd:1683-1685`):
     - the public dealer card array is not exactly 2 cards (`d.size() != 2`);
     - the public second card is not -1 (`int(d[1]) != -1`);
     - the public dealer description is not equal to `Rules.describe([real upcard])` — i.e. the shown total must be the upcard's alone (`str(pub.dd) != Rules.describe([real.cards[0]])`).
     Any of these increments the `leaks` counter (`game.gd:1685`).
   - **After the reveal:** a `reveals` counter increments (`game.gd:1686-1687`). No content is checked once revealed.

**Pass criterion** (`_lab_finish`, `game.gd:1656-1659`): `leaks == 0` **and** `hidden > 0` **and** `reveals > 0`; otherwise FAIL `"hole card leaked or never checked"`. Plus the shared checks: `phase == "done"` (`"the match never ended"`, `game.gd:1652-1653`) and `winners > 0` (`"no winner"`, `game.gd:1654-1655`). Finish trigger: `phase == "done"` or `elapsed > 900.0` s (`game.gd:1631-1633`).

**What it prints:** `LAB bj_holecard {"hands": <n>, "t": <s>, "winners": <n>, "results_chars": <n>, "stacks_moved": <n>, "states": <n>, "hidden_checks": <n>, "reveals": <n>, "leaks": <n>}` (`game.gd:1650,1657,1667`).

---

## Lab: `bj_hijinks`

Scripts the host through every physical trick the mode has (`game.gd:1690-1692`).

**How it is run:** `... --mode=blackjack --lab=bj_hijinks` (`check_game.sh:39,56-58`; META `game.gd:54`).

**What it sets up** (`game.gd:246-280`):

- rng seeded to 1234 (`game.gd:246-247`).
- `hands_total = 8` (`game.gd:255-256`).
- humans counted as `Net.players.size() + 2` (`game.gd:261-265`) -> host plus 2 counted bots.
- no NPC neighbours (`game.gd:267-268`); `two_tables` false (`game.gd:269-271`).
- 2 lab bots spawned, peer ids 900 and 901 (`game.gd:276-277`).
- the per-decision clock is widened: `_decide_t = 30.0` s instead of the normal 10 (`game.gd:278-279`; `DECIDE_T` = 10.0, `game.gd:66`).
- chaos events are **not** disabled for this lab (`game.gd:996` excludes only `smoke` and `bj_holecard`).
- the host is bot-driven until the script takes over: `host_scripted` is true when step > 0 and < 9, or when step == 0 and phase == `"play"` (`game.gd:1695`). While scripted, `_drive_bots` does not auto-drive the host; instead the lab's injected input is put into `game.inputs[1]` every tick (`game.gd:1584-1587`).

**The script** (`_lab_hijinks`, `game.gd:1693-1781`, called every server tick at `game.gd:1634-1635`). The host's input is injected via `game.inputs[1]` (`game.gd:1704-1706`); the `press` helper alternates press/release on every tick so each press is a fresh edge (`game.gd:1702-1706`; edge detection `game.gd:521-525`). Each step transition prints `hijinks step <from> -> <to>  phase=... hand=... t=...` (`game.gd:1707-1710`).

- **Step 0 — wait for a live hand** (`game.gd:1712-1717`): waits for `phase == "play"` and the host to have a live hand (`_has_live_hand`, `game.gd:714-715`). Sets table 0's `nap_in = 99.0` so the dealer does not doze naturally before the scripted peek (`game.gd:1714`; natural nap timing is set at `game.gd:493` and ticked at `game.gd:955-965`). If the host is in a chair, stands them up (`game.gd:1715-1716`; `respawn` removes from vehicle, `scripts/modes/mode.gd:207-209`).
- **Step 1 — dump a bot out of its chair** (`game.gd:1718-1729`): finds Bot0's seat (pid 900, `game.gd:1719`), respawns the host 0.9 m outside the chair along the seat direction at y = 1.0, facing the chair (`game.gd:1720-1723`), and presses slap (button 4) toward it (`game.gd:1724`; a slap press calls `_slap`, `scripts/entities/player.gd:583-584`). Pass marker: `st_dumps[1] > 0` -> `dumped = true` (`game.gd:1725-1727`). The dump mechanic: a slap on a non-player entity sets the `last_toucher` meta (`scripts/entities/player.gd:2012-2014`); `vehicle_step` then ejects a rider whose last toucher is someone else and whose seat is not immune (`DUMP_IMMUNE` = 6.0 s, `game.gd:72`), knocks them, and increments `st_dumps` (`game.gd:424-435`). Timeout: 3.0 s, then moves on regardless (`game.gd:1728-1729`).
- **Step 2 — slap Grandma** (`game.gd:1730-1740`): respawns the host 1 m to the side of table 0's dealer position (`game.gd:1731-1732`), presses slap (button 4) toward her (`game.gd:1733-1735`). Pass marker: `st_burns[1] > 0` -> `burned = Rules.name_of(tb.burn)`, the burned card's name string (`game.gd:1736-1738`; `name_of`, `rules.gd:31-34`). The bump mechanic: `_hijinks` detects a fresh slap press (bit 4) within **1.9 m** of the dealer during phase `insure`/`play`/`dealer`, with both the per-player bump cooldown (`BUMP_CD` = 5.0 s, `game.gd:71`) and the table bump cooldown (1.5 s) clear (`game.gd:928-930`, `game.gd:942-943`); `_bump_dealer` draws the top card to the burn pile and increments `st_burns` (`game.gd:941-952`). Timeout: 3.0 s (`game.gd:1739-1740`).
- **Step 3 — peek while she naps** (`game.gd:1741-1757`): on entry (within the first tick, `L.t < dt * 1.5`) forces table 0 to doze: `nap = 1`, `nap_left = 3.0` (`game.gd:1743-1745`), and records the host's chips as `chips_before` (`game.gd:1746`). Respawns the host inside the sneak zone behind the dealer (`game.gd:1747-1748`; the zone is a 3.0 x 4.0 x 1.5 m AABB behind the table, `game.gd:113-114`). The peek mechanic: standing in the zone while the dealer naps and the table is unrevealed, after **PEEK_T = 0.7 s** accumulated (`game.gd:73`, `game.gd:932-935`), and if the seat has not peeked this hand and the table has 2+ cards, the server sends the hole card to that player alone (`_send_peek`, `game.gd:936-938`, `game.gd:1059-1065`): it logs `[pid, table]` to `_peek_log` (`game.gd:183`, `game.gd:1060`) and sends `_c_peek` to the peeker only — the host gets it by direct call (`game.gd:1062-1063`); `_c_peek` stores the card in `_lab_peek_seen` (`game.gd:1287-1290`, `game.gd:1784`).
  - When any peek has been sent: `peek_to` = the list of recipient pids (`game.gd:1749-1750`); `peek_card_ok` = the card the host saw equals the real hole card `tb.cards[1]` (`game.gd:1751`).
  - The forced nap ends after 3.0 s (`_nap_tick` counts `nap_left` down and wakes the dealer, `game.gd:966-973`). `_wake` catches anyone standing in the zone out of a chair: increments `st_caught[pid]` and deducts a fine = `min(chips, max(MIN_BET, 10% of chips rounded down to tens))` (`game.gd:977-992`; `MIN_BET` = 10, `game.gd:59`, `game.gd:986`), then launches and knocks them (`game.gd:989-990`). When the lab sees `nap` back to 0: `caught = st_caught[1] > 0` (`game.gd:1752-1753`); `fined` = the host's chips are now below `chips_before` (`game.gd:1754`). Timeout: 6.0 s (`game.gd:1756-1757`).
- **Step 4 — sit back down** (`game.gd:1758-1770`): for the first 2 s respawns the host beside their chair and releases all input (`game.gd:1761-1763`); afterwards presses use (button 8) toward the chair (`game.gd:1765`) — a use press while standing calls `_try_enter_vehicle`, which enters the nearest undriven vehicle within **2.6 m** (`scripts/entities/player.gd:585-586`, `scripts/entities/player.gd:2095-2107`). Pass marker: `_seated(host seat)` (`game.gd:396-400`) -> `sat_back = true` (`game.gd:1766-1768`). Timeout: 5.0 s (`game.gd:1769-1770`).
- **Step 9 — verdict** (`game.gd:1771-1781`): records `hole_hidden_during = (leaks == 0)` (`game.gd:1772`). Note: the `leaks` counter is only incremented by `_lab_check_state`, which runs only for `bj_holecard` (`game.gd:1046-1047`), so in this lab it is always 0; the flag is stored in the lab state but is not printed and is not part of the pass condition. Builds the result map from the 7 keys `dumped`, `burned`, `peek_to`, `peek_card_ok`, `caught`, `fined`, `sat_back`, defaulting missing keys to false (`game.gd:1773-1775`).

**Pass condition** (`game.gd:1776-1777`): all of —

- `dumped` is true;
- `burned` is a String and not empty (`str(m.burned) != "" and m.burned is String`);
- `peek_to` is an Array equal to `[1]` (only the host received a peek);
- `peek_card_ok` is true;
- `caught` is true;
- `fined` is true;
- `sat_back` is true.

Any false -> the line gets a `FAIL ` prefix (`game.gd:1778`).

**Failure exits:**

- The match reaches phase `"done"` first: prints `LAB bj_hijinks FAIL: the match ended at step <n>` and quits (`game.gd:509-513`).
- `elapsed > 120.0` s: prints `LAB bj_hijinks FAIL: stuck at step <n> (phase <phase>, hand <n>)` and quits (`game.gd:1636-1638`).

**What it prints:** per-step transition lines `hijinks step <from> -> <to>  phase=... hand=... t=...` (`game.gd:1708`); the final line `LAB bj_hijinks [FAIL ]{"dumped": <b>, "burned": "<card name>"|false, "peek_to": [<pids>], "peek_card_ok": <b>, "caught": <b>, "fined": <b>, "sat_back": <b>}` (`game.gd:1773-1778`); then the bots are cleared and the process quits (`game.gd:1779-1780`).

---

## Lab: `bj_npcs`

Checks that NPC neighbours fill the empty seats, actually play, and cannot win (`game.gd:267-268`, `game.gd:1660-1666`).

**How it is run:** `... --mode=blackjack --lab=bj_npcs` (`check_game.sh:39,56-58`; META `game.gd:54`).

**What it sets up** (`game.gd:246-280`):

- rng seeded to 1234 (`game.gd:246-247`).
- `hands_total = 3` (`game.gd:257-258`).
- humans = `Net.players.size()` = 1 (host only; no extra humans are counted for this lab, `game.gd:261`).
- `npc_n = maxi(0, MIN_SEATS - humans)` = `4 - 1` = **3** NPC neighbours (`game.gd:266-268`; `MIN_SEATS` = 4, `game.gd:74`). The three are Aunt Linda, Cousin Dale and Uncle Ray — the first three of `NPCS` (`game.gd:87-92`) — seated at table 0 via `_new_seat` + `_place_seat` (`game.gd:272-275`).
- `two_tables = humans + npc_n > 7` -> `4 > 7` is false, so only table 0 is open (`game.gd:269-271`).
- no lab bots are spawned (`game.gd:276` excludes `bj_npcs`).
- the host is bot-driven (`game.gd:1584-1585`).

**Checks it makes:**

1. **NPC stacks moved:** while sending state, if any NPC seat has a hand with 2 or more cards, `_lab["npc_moved"]` is set true (`game.gd:1048-1051`) — this proves the NPCs were dealt cards and played.
2. **NPC count:** at finish, the number of seats with `npc >= 0` must equal `MIN_SEATS - 1` = **3** (the host takes the fourth seat); otherwise FAIL (`game.gd:1661-1663,1665`).
3. **Winner is the host:** `awarded` must contain an entry with kind `"win"` and pid 1 (`winner_is_host`, `game.gd:1664`). The `"win"` awards come from `results_text()`, which counts only non-NPC seats (`game.gd:1091-1093`) and gives every player tied at the biggest `chips - loan` a `"Blackjack winner"` win award (`game.gd:1095-1109`; `scripts/modes/mode.gd:388-390`). In this lab the host is the only non-NPC seat.

If any of the three fails: FAIL `"neighbours didn't fill in, or one of them won"` (`game.gd:1665-1666`). Plus the shared checks: `phase == "done"` (`"the match never ended"`, `game.gd:1652-1653`) and `winners > 0` (`"no winner"`, `game.gd:1654-1655`). Finish trigger: `phase == "done"` or `elapsed > 900.0` s (`game.gd:1631-1633`).

**What it prints:** `LAB bj_npcs {"hands": <n>, "t": <s>, "winners": <n>, "results_chars": <n>, "stacks_moved": <n>, "npcs": <n>, "npc_stacks_moved": <bool>, "winner_is_host": <bool>}` (`game.gd:1650,1664,1667`).

---

## Summary table

| Lab | Hands | Seats | Distinct checks | Pass condition |
|-----|-------|-------|-----------------|----------------|
| `smoke` | 4 (`game.gd:251-252`) | host + 3 bots (`game.gd:261-263,276-277`) | match ends; a winner exists (`game.gd:1652-1655`) | `LAB smoke` line without `FAIL` (`check_game.sh:47-52`) |
| `bj_rules` | none (quits before a match, `game.gd:240-245`) | none | 55 rule assertions (`rules.gd:221-286`) | zero failing checks (`game.gd:242-243`) |
| `bj_holecard` | 10 (`game.gd:253-254`) | host + 3 bots (`game.gd:261-263,276-277`) | every outgoing state: hole card masked to -1, shown total is the upcard's alone (`game.gd:1674-1687`) | 0 leaks, hidden > 0, reveals > 0 (`game.gd:1656-1659`) |
| `bj_hijinks` | 8 (`game.gd:255-256`) | host + 2 bots (`game.gd:261-265,276-277`) | dump, burn, peek (host only, correct card), caught, fined, sat back (`game.gd:1771-1778`) | all 7 markers true (`game.gd:1776-1777`); match must not end (`game.gd:509-513`); 120 s cap (`game.gd:1636-1638`) |
| `bj_npcs` | 3 (`game.gd:257-258`) | host + 3 NPCs (`game.gd:261-268`) | 3 NPCs seated, NPC stacks moved, host is the winner (`game.gd:1660-1666`) | all three true (`game.gd:1665`) |

All labs except `bj_rules` seed the rng to 1234 (`game.gd:246-247`) and print a `LAB <name> {...}` JSON line, then quit the process (`game.gd:1667-1669`, `game.gd:1778-1780`, `game.gd:243-244`).

See also: `docs/port/blackjack.md` (the full port notes for this mode).