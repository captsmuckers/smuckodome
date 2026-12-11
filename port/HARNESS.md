# Port test harness: GDScript logic -> C#, checked against the Godot build

The Godot game is the specification. A small GDScript file runs the real game code with fixed inputs and
writes what it returned to JSON ("golden data"). The C# port must return the same thing. A test compares the two
and, on a mismatch, names the file, the item, the exact place that differs, and the inputs.

## Files

| Path | What |
| --- | --- |
| `port/core/<Area>/*.cs` | The C# port. Namespace `SmuckoDome.Core.<Area>`. Plain C#: no `UnityEngine`, no `Godot`. |
| `port/tests/<Area>/*Tests.cs` | NUnit tests, one class per ported file. |
| `port/tests/Harness/` | The harness (`Golden`, `Compare`, `Tol`, `JsonInput`). Do not edit it in a port task. |
| `port/golden/<area>/<case>.json` | Golden data. Generated. Never edit by hand. |
| `tools/port_export/<area>.gd` | The GDScript that writes the golden data for one area. |
| `tools/port_export.gd`, `tools/port_export.sh` | The export runner. |
| `port/run_checks.sh` | The gate: static check + build + all tests. |
| `port/dotnet/*.csproj`, `port/SmuckoDome.Port.sln` | Build files (bin/obj go to `port/dotnet/`, never into `port/core`). |

## Commands

```sh
tools/port_export.sh                 # regenerate ALL golden data (needs `godot`; about 1 s)
tools/port_export.sh blackjack       # one area
port/run_checks.sh                   # THE GATE: exit 0 = everything passes
port/run_checks.sh Blackjack         # quick loop: only test classes whose name contains "Blackjack"
port/run_checks.sh --locked          # also fail if port/golden or port/tests/Harness changed (overnight runner)
```

`.NET 8 SDK` is at `~/.dotnet/dotnet` (`run_checks.sh` finds it). The first build downloads NUnit from NuGet,
later builds work offline.

`run_checks.sh` prints one line per test class, then the first failures in full, then `RESULT: PASS` or
`RESULT: FAIL`:

```
PASS  static: port/core is engine-free
PASS  build (0 warnings)
FAIL  Blackjack.BlackjackRulesTests  4/5  failed: Payout
PASS  Rng.GodotRngTests  9/9

---- Blackjack.BlackjackRulesTests.Payout (Failed)
6 of 1515 items differ in blackjack/payout.json. First one:
GOLDEN MISMATCH blackjack/payout.json item #343 id="pay#343 [AS 10S] v [2H 6C KC 10D 5H]"
  at out.payout: expected 757 (int), got 758 (Int32)
  input: {"bet":303,"cards":[0,9],"dealer":[14,44,51,35,17],"from_split":false,"hot":false}

RESULT: FAIL (21/22 tests in 4 classes)
```

Read it like this: in `payout.json`, item 343, the C# `payout` was 758 but Godot said 757, for a bet of 303 on
ace + ten. (3:2 on 303 is 454.5; GDScript integer division rounds toward zero, so 454 + 303 = 757.)

## A golden file

One item per line. `in` = the inputs, `out` = what the GDScript returned. `id` is a readable name.

```json
{"area":"blackjack","case":"payout","count":1515,"generator":"tools/port_export/blackjack.gd","source":"games/blackjack/rules.gd","items":[
{"id":"pay#0 [JD 3H 7S 2S] v [7H AH QD]","in":{"bet":23,"cards":[36,15,6,1],"dealer":[19,13,37],"from_split":false,"hot":false},"out":{"insurance_cost":11,"insurance_payout":0,"payout":0}},
...
]}
```

Ints are written as `5`, GDScript floats always with a `.` or an exponent (`5.0`, `1e-09`), so the test can tell
them apart. Floats are written with full precision (they read back bit-exact).

## Step 1: add golden cases (GDScript side)

Create or extend `tools/port_export/<area>.gd`. It must have `func run(w) -> void` and call
`w.write_case(case_name, source_path, items)` once per case. Rules:

- `preload` the real game script and call its real functions. Never re-implement the logic here.
- Every random input comes from a `RandomNumberGenerator` with a fixed seed, and is written into `in`, so the C#
  test never needs to regenerate it.
- Cover: every branch, edges (empty, zero, negative, max), and a few hundred random inputs. Thousands of items is
  fine; keep one area under about 1 MB.
- Results go into `out` in plain JSON shapes: ints, floats, strings, bools, Arrays, Dictionaries with String keys.
  Convert a `Vector3` to `[x, y, z]` yourself.
- Never use `randf()`, `shuffle()` or anything unseeded, and iterate Arrays (not Dictionaries) when order matters.
- Then run `tools/port_export.sh <area>` (it must end with `exit 0`) and run it twice: `git diff port/golden`
  must stay empty.

## Step 2: write the test (C# side)

`port/tests/<Area>/<Thing>Tests.cs`, one `[Test]` per golden case:

```csharp
[Test]
public void Payout() => Golden.Run("blackjack", "payout", item =>
{
    var mine = item.In.IntList("cards");          // read inputs by key
    int bet = item.In.Int("bet");
    return new                                     // member names = the keys of "out", exactly
    {
        payout = BlackjackRules.Payout(mine, item.In.Bool("from_split"), bet, item.In.IntList("dealer"), item.In.Bool("hot")),
        insurance_cost = BlackjackRules.InsuranceCost(bet),
        insurance_payout = BlackjackRules.InsurancePayout(BlackjackRules.InsuranceCost(bet), item.In.IntList("dealer")),
    };
});                                                // optional 4th argument: a tolerance (see below)
```

`Golden.Run` calls the lambda for every item and compares the returned value with `out`:

- an anonymous object, a class or a `Dictionary<string, T>` matches a JSON object (same keys, no extras);
- any list/array, or a value tuple like `(int Total, bool Soft)`, matches a JSON array;
- C# ints of any size match JSON ints exactly; strings and bools match exactly; floats use the tolerance.

Input readers (`using SmuckoDome.Core.Tests.Harness;`): `item.In.Int("k")`, `.Long`, `.Double`, `.Float`, `.Bool`,
`.Str`, `.IntList`, `.LongList`, `.DoubleList`, `.StrList`, `.List("k")` (raw elements), `.Get("k")`, `.Has("k")`,
by index for op lists: `op.Str(0)`, `op.Int(1)`, and `.ToObject()` (any JSON as long/double/string/bool/null/
`List<object?>`/`Dictionary<string, object?>`). To compare only part of `out`: `Golden.Check(item, value, "draws")`.

## Step 3: write the port (C#)

`port/core/<Area>/<Thing>.cs`. Port behaviour, keep every number, keep the order of random draws.
These GDScript habits matter for an exact match:

| GDScript | C# |
| --- | --- |
| `int` is 64-bit | `long` where values can be big (seeds, hashes, money totals); `int` is fine for cards, counts |
| `float` is 64-bit | `double` |
| `a / b` on ints truncates toward zero | same in C# for `int`/`long` |
| `a % b` keeps the sign of `a` | same in C#; `posmod(a, b)` is `GdMath.PosMod(a, b)` (port/core/Gd) |
| `round(x)` rounds half away from zero | `Math.Round(x, MidpointRounding.AwayFromZero)` (plain `Math.Round` rounds half to even!) |
| `int(x)` on a float truncates | `(long)x` (not `Convert.ToInt64`, which rounds) |
| `str(2.0)` is `"2.0"`, `"%d" % x`, `"%.2f" % x` | `GdFormat.Str(x)` and `GdFormat.F(fmt, args)` (port/core/Gd; Godot-exact, `"%.1f" % 2.25` is `"2.2"`). Never `ToString`/`string.Format` for such text |
| `Dictionary` keeps insertion order | `GdDict<K, V>` (port/core/Gd: GDScript's order rules) or a `List`; C# `Dictionary` order is not guaranteed |
| `String.length()`, `unicode_at(i)` count code points | C# strings are UTF-16: use `char.ConvertToUtf32` for non-ASCII |
| `x in [2, 3, 4]` | `x == 2 \|\| x == 3 \|\| x == 4` |
| `match` with fall-through lists `1, 8:` | `case 1: case 8:` |

### Random numbers (port/core/Rng, bit-exact with Godot 4.7.2)

| GDScript | C# |
| --- | --- |
| `var rng := RandomNumberGenerator.new(); rng.seed = s` | `var rng = new GodotRng(s);` |
| `rng.seed = s` again / `rng.state` | `rng.Seed = s;` / `rng.State` (both `long`) |
| `rng.randi()` | `rng.Randi()` (`uint`) |
| `rng.randf()` | `rng.Randf()` (`float`; 2 draws) |
| `rng.randf_range(a, b)` | `rng.RandfRange((float)a, (float)b)` (`float` math, 2 draws) |
| `rng.randi_range(a, b)` | `rng.RandiRange((int)a, (int)b)` (inclusive, either order, may draw more than once) |
| `rng.rand_weighted(w)` | `rng.RandWeighted(floats)` |
| `rng.randfn(m, d)` | `rng.Randfn(m, d)` (close, not bit-exact: test with `Tol.Float32`) |
| `Seeded.new(seed, ["floor", k])` (scripts/procgen/seeded.gd) | `new Seeded(seed, new object[] { "floor", k })` (`SmuckoDome.Core.Procgen`) |
| `sd.f / i / chance / on_grid / pick / pick_weighted / shuffled` | `sd.F / I / Chance / OnGrid / Pick / PickWeighted / Shuffled` |
| global `seed(s)`, `randi()`, `randf()`, `randf_range()`, `randi_range()` | one `GodotGlobalRandom g` passed around: `g.Seed(s)`, `g.Randi()`, ... |
| `arr.shuffle()`, `arr.pick_random()` | `g.Shuffle(list)`, `g.PickRandom(list)` |

Traps:
- Global `randf()` is NOT `rng.randf()`: different math, 1 draw instead of 2. Global `randf_range` uses 64-bit math
  and 3 draws. Use `GodotGlobalRandom` for globals and `GodotRng` for `RandomNumberGenerator`.
- `arr.shuffle()` picks `j = rand() % (i+1)`; `Seeded.shuffled()` and blackjack's `new_shoe` pick
  `j = randi_range(0, i)`. Same seed, different order. Port the one the code uses.
- One extra or missing draw shifts every later number. If a test shows the first N values right and the rest
  wrong, look for a draw you added, dropped or reordered (`a if cond else b` only evaluates one side; `and`/`or`
  short-circuit, same as C#).
- Unseeded GDScript (`randf()` without `seed()`, `shuffle()` in game code) cannot have golden data. Those calls
  only need a `GodotGlobalRandom`; the tests check properties instead (or seed it in the export).
- `RandomNumberGenerator.new()` in Godot starts randomized. Our `GodotRng` always takes a seed.

## Tolerance rules

| Kind of value | Tolerance |
| --- | --- |
| ints, strings, bools, array lengths, dictionary keys | always exact |
| random draws, anything replayed on several peers (procgen, layouts, hashes) | `Tol.Exact` |
| double math ported as double math (the default) | `Tol.Default`: 1e-9 absolute or relative |
| values Godot computes in 32-bit float (`Vector3`, `Transform3D`, `randf_range` results used in further math) when the C# uses double | `Tol.Float32`: 1e-5 absolute or 1e-6 relative |
| `sin`/`cos`/`log`/`pow` chains | `Tol.Default`; if it still fails by ~1e-15 relative, `Tol.Relative(1e-12)` |
| anything looser | ask a human: it usually means the logic differs |

A tolerance is the 4th argument of `Golden.Run` / `Golden.Check`. Never loosen a tolerance to make a test pass.

## Worked example: games/blackjack/rules.gd

The real GDScript (excerpt):

```gdscript
static func payout(cards: Array, from_split: bool, bet: int, dealer: Array, hot := false) -> int:
	var mine := points(cards)
	var bj := is_blackjack(cards, from_split)
	var dbj := is_blackjack(dealer)
	var profit := 0
	if mine > 21:
		return 0
	if dbj:
		return bet if bj else 0
	if bj:
		profit = bet * 3 / 2
	...

static func new_shoe(rng: RandomNumberGenerator, decks := DECKS) -> Array:
	...
	for i in range(shoe.size() - 1, 0, -1):   # Fisher-Yates
		var j := rng.randi_range(0, i)
```

**1. Golden cases**, `tools/port_export/blackjack.gd` (excerpt):

```gdscript
extends RefCounted
const Rules = preload("res://games/blackjack/rules.gd")
const SRC := "games/blackjack/rules.gd"

func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2112                       # picks random inputs; they are written into "in"
	var items: Array = []
	for k in 1500:
		var mine: Array = _deal(g, g.randi_range(2, 5))
		var dealer: Array = _deal(g, g.randi_range(2, 5))
		var bet := g.randi_range(1, 500)
		var from_split := g.randf() < 0.25
		var hot := g.randf() < 0.2
		items.append({"id": "pay#%d" % k,
			"in": {"cards": mine, "from_split": from_split, "bet": bet, "dealer": dealer, "hot": hot},
			"out": {"payout": Rules.payout(mine, from_split, bet, dealer, hot),
				"insurance_cost": Rules.insurance_cost(bet),
				"insurance_payout": Rules.insurance_payout(Rules.insurance_cost(bet), dealer)}})
	w.write_case("payout", SRC, items)

	items = []                          # the shoe: the RNG itself is an input, so record the seed
	for s in [1, 7, 42]:
		for decks in [1, 6]:
			var rng := RandomNumberGenerator.new()
			rng.seed = s
			items.append({"id": "shoe seed=%d decks=%d" % [s, decks], "in": {"seed": s, "decks": decks},
				"out": {"shoe": Rules.new_shoe(rng, decks), "state": rng.state}})
	w.write_case("shoe", SRC, items)
```

`tools/port_export.sh blackjack` writes `port/golden/blackjack/payout.json` and `shoe.json`.

**2. Test**, `port/tests/Blackjack/BlackjackRulesTests.cs`: the `Payout` test shown in step 2, and:

```csharp
[Test]
public void Shoe() => Golden.Run("blackjack", "shoe", item =>
{
    var rng = new GodotRng(item.In.Long("seed"));
    var shoe = BlackjackRules.NewShoe(rng, item.In.Int("decks"));
    return new { shoe, state = rng.State };   // the state proves the number of draws matched too
});
```

**3. Port**, `port/core/Blackjack/BlackjackRules.cs` (excerpt):

```csharp
namespace SmuckoDome.Core.Blackjack
{
    public static class BlackjackRules
    {
        public static int Payout(IReadOnlyList<int> cards, bool fromSplit, int bet, IReadOnlyList<int> dealer, bool hot = false)
        {
            int mine = Points(cards);
            bool bj = IsBlackjack(cards, fromSplit);
            bool dbj = IsBlackjack(dealer);
            int profit;
            if (mine > 21)
                return 0;
            if (dbj)
                return bj ? bet : 0;
            if (bj)
                profit = bet * 3 / 2;   // int division truncates, like GDScript
            ...
        }

        public static List<int> NewShoe(GodotRng rng, int decks = Decks)
        {
            ...
            for (int i = shoe.Count - 1; i > 0; i--)
            {
                int j = rng.RandiRange(0, i);
                ...
```

**4. Check**: `port/run_checks.sh Blackjack`, then `port/run_checks.sh`. Done when it ends with `RESULT: PASS`.

## Ported so far

| GDScript | C# | Tests | Golden items |
| --- | --- | --- | --- |
| Godot `RandomNumberGenerator`, global `seed`/`rand*`, `Array.shuffle`/`pick_random` | `Rng/Pcg32.cs`, `Rng/GodotRng.cs`, `Rng/GodotGlobalRandom.cs` | `tests/Rng/GodotRngTests.cs` (9) | 8 cases, 516 items, about 24,000 draws over 64 seeds |
| `scripts/procgen/seeded.gd` (draw helpers, `mix`, `derive`, `layout_hash`; not the symmetry helpers yet) | `Procgen/Seeded.cs` | `tests/Procgen/SeededTests.cs` (4) | 4 cases, 833 items |
| `games/blackjack/rules.gd` (all but `self_test`) | `Blackjack/BlackjackRules.cs` | `tests/Blackjack/BlackjackRulesTests.cs` (5) | 5 cases, 2,473 items |
| `scripts/press_track.gd` (L1-01) | `Net/PressTrack.cs` | `tests/Net/PressTrackTests.cs` (1) | 1 case, 318 items |
| `scripts/looks.gd` (L1-02) | `Players/Looks.cs` | `tests/Players/LooksTests.cs` (2) | 2 cases, 336 items |
| `scripts/feel/climb.gd`, `scripts/feel/profiles.gd` (L1-03) | `Feel/ClimbTable.cs`, `Feel/Profiles.cs` | `tests/Feel/ClimbTableTests.cs` (1), `ProfilesTests.cs` (2) | 3 cases, 18 items |
| `GdVar` Int/Float/Truthy/Equal, `GdJson` Parse/Stringify (L1-00a, L1-00b) | `Gd/GdVar.cs` | `tests/Gd/GdVarTests.cs` (6), `GdJsonTests.cs` (4) | 7 cases, 2,090 items |
| `scripts/lobby/casino/store.gd`, `help.gd` (L1-05) | `Casino/Store.cs`, `Casino/Help.cs` | `tests/Casino/CasinoStoreTests.cs` (1), `CasinoHelpTests.cs` (2) | 3 cases, 30 items |
| `scripts/teams.gd` (L1-13; not overlay/dress) | `Teams/TeamPlanner.cs` | `tests/Teams/TeamPlannerTests.cs` (6, 2 property) | 4 cases, 641 items |
| `scripts/modes/ltw_races.gd` tables + team_tower/team_branch/special_lines/shoots (L1-11a) | `TowerWars/Races.cs` | `tests/TowerWars/RacesTests.cs` (7) | 6 of the 9 tower_wars cases |
| `scripts/procgen/seeded.gd` symmetry helpers (L1-16) | `Procgen/Seeded.Symmetry.cs` | `tests/Procgen/SymmetryTests.cs` (3) | 3 cases, 685 items |
| `scripts/procgen/walk.gd` (L1-17) | `Procgen/Walk.cs` | `tests/Procgen/WalkTests.cs` (2) | 2 cases, 200 items |
| `scripts/procgen/reach.gd` (L1-18) + player.gd PK_* constants | `Procgen/Reach*.cs`, `Feel/PlayerConsts.cs` | `tests/Procgen/ReachLimitsTests.cs` (6), `ReachGraphTests.cs` (3), `tests/Feel/PlayerConstsTests.cs` (1) | 10 cases, 2,000 items |
| `games/artillery/weapons.gd`, `names.gd` (L1-06) | `Artillery/Weapons.cs`, `Artillery/Names.cs` | `tests/Artillery/WeaponsTests.cs` (3), `NamesTests.cs` (3) | about 2,300 items |
| `scripts/modes/mode.gd` (awards, titles, MVP, match pay, ranking, lives, teams) + `scripts/modes/round_mode.gd` (the round machine, minus labs/bots/engine hooks) (L1-38) | `Modes/Scoring.cs`, `Modes/RoundMachine.cs` | `tests/Modes/ModeScoringTests.cs` (8), `RoundMachineGoldenTests.cs` (2), `RoundMachineTests.cs` (17; fakes in `RoundFakes.cs`) | 5 cases (`rounds`), ~950 items: 32 + 8 machine scenarios with a full snapshot after every op |

| `games/prop_hunt/procgen.gd` (all; walk.gd subset as a private `WalkGrid`) | `PropHunt/PropHuntProcgen.cs` + `.Generate.cs`, `PropHuntTypes.cs` | `tests/PropHunt/PropHuntProcgenATests.cs` (10), `...BTests.cs` (3) | 13 cases, ~2,100 items, 40 seeded houses (Tol.Exact) |
| `games/floor_is_lava/catalogue.gd`, `rooms.gd`, `procgen.gd` (all but the hand-piece library and _debug) (L1-23) | `FloorIsLava/LavaCatalogue.cs`, `LavaRooms.cs`, `LavaProcgen*.cs`, `LavaCtx.cs`, `LavaTypes.cs` | `tests/FloorIsLava/LavaRoomsTests.cs` (5), `LavaTowerTests.cs` (3) | areas `lava_procgen` (5 cases) + `lava_tower` (3 cases: 140 floors step by step, 98 checks, 20 towers; Tol.Exact; export ~70 s) |
| L1-39 casino rules: `scripts/lobby/casino/hilo.gd`, `cross.gd`, `lounge.gd`, `cage.gd` (rules only) | `Casino/HiloRules.cs`, `CrossRules.cs`, `LoungeRules.cs`, `CageRules.cs` | `tests/Casino/<Table>RulesTests.cs` | areas `casino_hilo`, `casino_cross`, `casino_lounge`, `casino_cage` |
| `scripts/directory.gd` (all), `scripts/server/panel.gd` _dur/_vtext, `os_tools.gd` _private_rank/lan_addresses, `bug_page.gd` rows | `RoomManager/*.cs` (console program: `port/roommanager`) | `tests/RoomManager/RoomManagerGoldenTests.cs` (5), `RoomManagerScenarioTests.cs` (19; fakes in `RoomManagerFakes.cs`) | area `roommanager`: 5 cases, 19 protocol scenarios with a snapshot after every op |

| P4-KART-01..04: `scripts/modes/kart/track.gd` (data + queries: setup, auto_pads, on_pad, chevron_arms, check_pad_arrows, seg, road_dist, shortcut_dist, dir_at, yaw_of, rows, grid_pos, box_spots, _row_spots, _can_pos) + the 12 tracks' define() / ground / water / keep_away (kit.gd data side; park's heightmap) | `Kart/KartTypes.cs`, `Kart/KartTrack.cs`, `Kart/TrackData.Kit.cs`, `Kart/TrackData.Classic.cs` | `tests/Kart/KartTrackTests.cs` (3) | area `kart_track`: 3 cases, 12 tracks, 2,136 probe points (Tol.Default: bit-exact); export loads the real track scripts through `tools/port_export/_kart_load.gd` |
| P4-KART-05: `scripts/modes/kart/track.gd:421-587` (seeded item-box rows: apply_rows, gen_rows, _row_s, _spaced, check_rows, _row_ok, _grid_at, _can_ok, _cans_fit) | `Kart/BoxRows.cs` | `tests/Kart/KartRowsTests.cs` (3) | area `kart_rows`: gen (46 seeds x 12 tracks), check, procgen (--lab=kart_procgen over 200 seeds, layout hashes; Tol.Exact) |
| P4-KART-06 / 07 / 09: `scripts/modes/kart_race.gd` rule parts (progress, laps, finish, rank, rubber band, controls, flags, boosts, pads, slipstream, bumps, grid start; item roll, spin, floatie; cups, standings; HUD, prompt, records, results) + mode.gd top_of / note / is_bot_id | `Kart/KartRace.cs`, `KartItems.cs`, `KartCup.cs`, `KartResults.cs` | `tests/Kart/KartRulesTests.cs` (5) | area `kart_rules`: tables, roll, race (4 scripted races, every tick), effects, cup (Tol.Default); export cuts the real functions into one flat script (`tools/port_export/kart_rules.gd`) |
| P4-KART-08: `scripts/modes/kart_race.gd:1773-2032` (the CPU driver: _reroll, _bot_drive, _route_turn, _route_dir, _nearest_seg, _bot_item_now, _bot_vary, _bot_sk) + `scripts/bot_brain.gd` skill | `Kart/KartBot.cs` | `tests/Kart/KartBotTests.cs` (3) | area `kart_bot`: reroll, drive (7 scripted runs x 3 CPUs x 260 ticks, the global random in order), item (Tol.Default) |
| P4-LW-01..08: `scripts/modes/lunch_heroes.gd` (all: the roster, ranks, stats, statuses, mitigation, XP, tick, aiming, cast + every hero's _cast, the basic attack, channels, bot_cast / bot_items) + `scripts/modes/lunch_items.gd:129-245` (buy / sell / use / tick) | `LunchWars/LunchTypes.cs` (ILunchHost, ILunchBody, LunchKid...), `LunchHeroData.cs`, `LunchHeroes.Stats / .Tick / .Cast / .Attack / .Bots.cs`, `LunchItems.Shop.cs` | `tests/LunchWars/LunchHeroesTests.cs` (5), `LunchItemsTests.Shop.cs` (Buy, BotCast); `LunchScenario.cs` = the fake mode | area `lunch_heroes`: data, stats, tick, attack, cast (8 heroes), bots (8), shop; each a scripted fight, a snapshot after every op (kids, HP, bodies, toys, the calls made on the mode, stats; Tol.Default). The export runs the REAL scripts against a recording fake mode (`tools/port_export/lunch_heroes.gd`) |
| P4-LW-09..11: `scripts/modes/lunch_wars.gd` 23-158 + 243-316 (constants, geometry, settings), 470-701 (server_start's slot / gate part, slots, spawn_data, taking over bots, _slots_tick, the hero pick, gates), 704-824 (on_button, button_enabled / refused / lit, led_text) + _send_why / _send / pay (1751-1789, 2545; pulled forward from LW-15) | `LunchWars/LunchRulesTypes.cs` (ILunchEngine, LunchSlot, LunchCs, LunchUnit, LunchSend...), `LunchRules.cs` (state), `LunchRules.Consts / .Pick / .Buttons.cs` | `tests/LunchWars/LunchRulesTests.cs` (3) | area `lunch_rules`: consts, pick (4 sessions), buttons (1 session + client states); a snapshot after every op (slots, teams, HP, kids, bodies, gates, sends, the engine calls; Tol.Default). Export: the real functions cut into one flat script (`tools/port_export/lunch_rules.gd`), the real heroes behind it |
| P4-LW-12..19: `scripts/modes/lunch_wars.gd` world rules: 832-1088 (clubhouse pieces, repairs, the lunch: steals, carries, drops, scoring), 1228-1335 + 1547-1710 (toys breaking, bounty / XP shares, armour, open buildings, toy attacks, _deal, hit_toy, _hurt_toy, hit_building(s), heal_toys), _spawn_toy's logic + 1336-1423 (toy targeting, stun; _toys_tick's steering stays LW-30's), 1711-1750 + 2537-2640 (waves, earn, allowance, act, buyback, net worth, feed, _snd_ok), 1796-1974 (towers), 1975-2099 + 2515-2536 (summons, fort, float, zones, later), 2100-2268 + callout (kids, KOs), 2269-2400 (aim helpers, walkie, channels) | `LunchWars/LunchWorldTypes.cs` (LunchToy, LunchTower, LunchPiece, LunchToyExtra, LunchWreck), `LunchRules.Club / .Combat / .Toys / .Economy / .Towers / .Zones / .Kids / .Aim.cs`; ILunchEngine / ILunchBody additions | `tests/LunchWars/LunchWorldTests.cs` (8) | area `lunch_world`: 8 scripted sessions on the real map (server_start builds clubhouses, lunches, towers; the real heroes cast in it), a snapshot of the whole world after every op (kids, HP, naps, slots, toys, towers, pieces, lunch, zones, wrecks, counters, callouts, bodies, the engine calls; Tol.Default). Export: the real functions cut into one flat script (`tools/port_export/lunch_world.gd`); entities are Objects freed at the end of the op, like queue_free |
| P4-LW-20, 23..25: `scripts/modes/lunch_wars.gd` 2697-2830 (pings: kinds, rate, recipients, bots answering), 2836-3102 (the bots' tick, the driver: plan into inputs, routes, detours), 3103-3448 (the plan, walkie, buyback, lane targets, shopping, sends; truck_up / _camp_for / is_wes / _kids_up pulled forward), 3449-3925 (group pushes, steal windows, strength, gaps, the carry route, the push / siege plan) | `LunchRules.Pings / .BotRoute / .BotPlan / .BotPush.cs`; LunchBrain (every brain key), LunchPush, LunchPing, LunchCamp; ILunchEngine SetInputs / ButtonPos / ButtonSpot / ButtonPress / ShowPingLocal / PingRpc | `tests/LunchWars/LunchBotsTests.cs` (6; the world replay is LunchWorldTests') | area `lunch_bots`: route (zones, routes, detours, box hits, carry routes over grids), plan, push, pings, drive (120 bot ticks), probes (one situation per threshold); snapshots add the brains, pushes, inputs, pings (Tol.Default). Export: `tools/port_export/lunch_bots.gd` extends lunch_world.gd (fake world buttons: a fixed spot per chest send key) |
| P4-LW-14b (GameDev 2026-12-11: the pure half of LW-30's toy steering): `scripts/modes/lunch_wars.gd` 1424-1545 _toys_tick (expiry, hover, the pool, held, stuns, the healing teddy, the magnet tank, target timers, turrets, the walk, facing, hops, unstuck) | `LunchRules.ToysTick.cs`; ILunchEngine EntityForward / SetYawRate (forces and impulses through ILunchBody: Unity applies them) | `tests/LunchWars/LunchSteerTests.cs` (1) | area `lunch_steer`: steer (a lane fight with the toys walked along, the odd states), a snapshot after every tick (Tol.Default). Export: `tools/port_export/lunch_steer.gd` extends lunch_world.gd (its entities gained a basis and a recorded angular_velocity) |
| P4-LW-21, 22: `scripts/modes/lunch_wars.gd` 6188-6592 (WOOF WES's pets: BISCUIT, his nap and BIG BISCUIT, summons and the cap, the pets' AI, FETCH! / HEEL / GOOD BOY! / GOOD AS NEW / the ult, the HUD card, wrecks), 6593-6800 (the jungle: camps setup, spawns, respawn timers, aggro, the camp AI, LEMONADE / SUGAR RUSH payouts) | `LunchRules.Pets / .Jungle.cs` (fill _toys_tick's PetTick / CampTick hooks, Combat's PetGone / CampAggro, Pick's CampsSetup); LunchPets, LunchPetOrder, LunchCamp; LunchUnit Kind / Still; LunchToy Frenzy / FrenzyT / Home / AngryT; ILunchEngine SpawnCampToy | `tests/LunchWars/LunchPetsTests.cs` (3; the world replay is LunchWorldTests') | area `lunch_pets`: pets (a WES session: summons past the cap, the ult, the nap and the whistle, WES leaving), jungle (camps up at 120 / 480 s, cleared, payouts, back timers), probes (one situation per threshold); snapshots add pets, camps, truck_n, rush_until, buffs (Tol.Default). Export: `tools/port_export/lunch_pets.gd` extends lunch_world.gd (keeps _camps_setup; the fake Game gained spawn_camp) |
| Phase 4 pure parts: `games/_template/game.gd`, `games/sprinkler_jump/game.gd` (INVENTORY "Phase 4 pure parts") | `Modes/Template/TemplateRules.cs`, `Modes/SprinklerJump/*.cs` | `tests/Modes/Template/` (5), `tests/Modes/SprinklerJump/` (8) | areas `template`, `sprinkler_jump` |

Phase 4 prepared as cards: driveway_hockey 80/81, patio_panic 82/83, tug_of_war 84/85, bucket_brigade 86/87, driveway_avalanche 88/89, yard_sale 90/91, tape_bridge 92/93,
fuse_box 94/95, mow_your_stripes 96/97, firefighters 98/99, lawn_chairs 100/101, bumper (procedural floor) 102/103 (areas named after the mode; INVENTORY "Phase 4 pure parts").
Mode exporters cut the real functions out of game.gd with `tools/port_export/_cut.gd` (see its header).

L1-39 casino tables prepared as cards (golden + tests + stubs; reference ports pass): roulette, craps, keno, wheel, slots,
derby, pachinko, pegdrop, balloon, climb, wing_machine, bar, cashier, cigars (areas `casino_<table>`, classes
`Casino/<Table>Rules.cs`, gates `Casino.<Table>RulesTests`). Casino blackjack and casino poker are not prepared yet.
Casino export pattern: instance methods run on `<Table>.new()` off the scene tree with small fake casino/mode/game
objects (bcast and sfx do nothing off-tree); free the node after.

Export notes: `tools/port_export/rounds.gd` builds one flat script from the real mode.gd / round_mode.gd functions
(cut out by name) with a fake `Net`/`game` (they name autoloads and preload engine scripts); see its header. `scripts/entities/player.gd` does not compile under `--script` (it names the Net/Boot autoloads);
`tools/port_export/reach.gd` shows the workaround (compile the real source with that preload swapped for an inner
class holding the constants). The day_id items in `economy` use this machine's timezone bias for the "real" calls.
