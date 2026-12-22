using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>bar.gd:18-30 one row of DRINKS (the colours and look flags are visual, left out).</summary>
    public sealed record BarDrink
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public int Price { get; init; }
        /// <summary>Buzz per drink (-1 = swamp juice: Earl's mystery recipe; 0 = not boozy).</summary>
        public double Buzz { get; init; }
        /// <summary>Sobering rate per second ("sober"; 0 = none).</summary>
        public double Sober { get; init; }
        /// <summary>... for this many seconds ("over").</summary>
        public double Over { get; init; }
        /// <summary>A scratcher, not a drink ("card").</summary>
        public bool Card { get; init; }
        /// <summary>Stops the hiccups ("cure").</summary>
        public bool Cure { get; init; }
    }

    /// <summary>The bar's ordering state (bar.gd:57-91): who cheated, Earl's queue, the tabs. (bar.gd:61 cut, the cut-off
    /// timers, is gone: the owner 2026-12-20, Lilith never cuts anyone off.)</summary>
    public sealed class BarOrders
    {
        /// <summary>bar.gd:70 cheats: caught cheating today (no Grandma's punch).</summary>
        public GdDict<int, bool> Cheats = new GdDict<int, bool>();
        /// <summary>bar.gd:71 _queue: [pid, drink index].</summary>
        public List<(int Pid, int Drink)> Queue = new List<(int Pid, int Drink)>();
        /// <summary>bar.gd:90 tab: pid -&gt; chips spent at the bar.</summary>
        public GdDict<int, long> Tab = new GdDict<int, long>();
    }

    /// <summary>
    /// scripts/lobby/casino/bar.gd: EARL'S, the rules only (card L1-39 bar): the drink menu and prices, buzz levels,
    /// ordering (cheats, one waiting order each, paying), the bell's round, and the scratcher odds and payouts.
    /// Left out: the rails, stools and counter geometry (rail_*, drink_spot, bell_spot, drink_near, at_counter), the
    /// drunk physics and per-tick effects (_tick_player, trips, whiffs, hiccups, naps, toasts: they need players and
    /// bodies), serving and sliding mugs (_serve, _tick_mugs, the wild-slide and swamp-juice draws inside _serve),
    /// the global randf() in the hiccup scheduler (unseeded), drawing, networking.
    /// </summary>
    public static class BarRules
    {
        /// <summary>The bar's name (Lilith's, the owner's working name 2026-12-19): the neon, the help card, the play name.</summary>
        public const string BarName = "LILITH'S";

        /// <summary>bar.gd:18-30 DRINKS.</summary>
        public static readonly BarDrink[] Drinks =
        {
            new BarDrink { Id = "suds", Name = "SUDS", Price = 10, Buzz = 18 },
            new BarDrink { Id = "pacifico", Name = "PACIFICO", Price = 10, Buzz = 26 },
            new BarDrink { Id = "bubbly", Name = "BUBBLY", Price = 15, Buzz = 22 },
            new BarDrink { Id = "swamp", Name = "SWAMP JUICE", Price = 20, Buzz = -1 },
            new BarDrink { Id = "hot", Name = "HOT SAUCE SHOT", Price = 25, Buzz = 30 },
            new BarDrink { Id = "moon", Name = "MOON MILK", Price = 30, Buzz = 22 },
            new BarDrink { Id = "grandma", Name = "THE GRANDMA", Price = 50, Buzz = 50 },
            new BarDrink { Id = "water", Name = "WATER", Price = 0, Buzz = 0, Sober = 20.0, Over = 10.0, Cure = true },
            new BarDrink { Id = "coffee", Name = "COFFEE", Price = 5, Buzz = 0, Sober = 40.0, Over = 15.0 },
            new BarDrink { Id = "pickle", Name = "PICKLE JUICE", Price = 5, Buzz = 0, Cure = true },
            new BarDrink { Id = "scratch", Name = "SCRATCHER", Price = 10, Card = true },
        };
        /// <summary>bar.gd:31 LEVELS: [name, buzz from].</summary>
        public static readonly string[] LevelNames = { "SOBER", "TIPSY", "BUZZED", "WASTED", "LEGLESS" };
        /// <summary>bar.gd:31 LEVELS[i][1].</summary>
        public static readonly int[] LevelFrom = { 0, 20, 45, 70, 90 };
        /// <summary>bar.gd:35 buzz per second, by itself.</summary>
        public const double Decay = 1.0 / 4.0;
        /// <summary>bar.gd:36 DRINKS index of the scratcher.</summary>
        public const int Scratch = 10;
        /// <summary>bar.gd:37</summary>
        public const int Sips = 3;
        /// <summary>bar.gd:38 seconds asleep after passing out (buzz reaches LEGLESS, <see cref="LevelFrom"/>[4] = 90).</summary>
        public const double Nap = 8.0;
        /// <summary>bar.gd:39 the buzz they wake up with (BUZZED).</summary>
        public const double WakeAt = 60.0;
        /// <summary>After waking from a nap they count as "just woke up" for this many seconds: Lilith's line may mock the nap
        /// and a boozy order in that time gets an insult (BarState.JustWokeUp). The owner 2026-12-20: there is NO cut-off. She
        /// keeps serving however drunk they get (bar.gd:40 CUT_OFF and its refusal are gone); buzz &gt;= 90 (LEGLESS) still passes
        /// them out for <see cref="Nap"/> s and they wake at <see cref="WakeAt"/>, then can order on.</summary>
        public const double JustWoke = 60.0;
        /// <summary>bar.gd:52</summary>
        public const int ToastChips = 10;
        /// <summary>bar.gd:54</summary>
        public static readonly string[] ScratchSyms = { "GNOME", "PIE", "FLAMINGO", "HORSESHOE", "BISCUIT", "TOILET" };
        /// <summary>bar.gd:55 SCRATCH_PAY: x the card's price, per symbol (ScratchSyms order).</summary>
        public static readonly int[] ScratchPay = { 2, 3, 5, 10, 20, 50 };
        /// <summary>bar.gd:529 SCRATCH_WEIGHTS: which symbol a winning card shows (ScratchSyms order).</summary>
        public static readonly double[] ScratchWeights = { 18.0, 7.0, 3.0, 1.2, 0.45, 0.15 };

        /// <summary>bar.gd:305-310 level_for: the last LEVELS row whose threshold b reaches.</summary>
        public static int LevelFor(double b)
        {
            int l = 0;
            for (int i = 0; i < LevelFrom.Length; i++)
                if (b >= LevelFrom[i])
                    l = i;
            return l;
        }

        /// <summary>bar.gd:313-314 level_of: 4 while asleep.</summary>
        public static int LevelOf(double buzz, bool asleep)
        {
            return asleep ? 4 : LevelFor(buzz);
        }

        /// <summary>bar.gd:317-320 add_buzz: clamped to 0..100; nothing while asleep.</summary>
        public static double AddBuzz(double buzz, double n, bool asleep)
        {
            if (asleep)
                return buzz;
            return GdMath.Clamp(buzz + n, 0.0, 100.0);
        }

        /// <summary>bar.gd:323-328 voice_fx: the voice filter for the level ("" asleep: snoring instead).</summary>
        public static string VoiceFx(double buzz, bool asleep, bool jitters)
        {
            if (asleep)
                return "";
            if (jitters)
                return "panic";
            return new[] { "", "tipsy", "drunk", "wasted", "wasted" }[LevelOf(buzz, asleep)];
        }

        /// <summary>bar.gd:399-404 drink_of (the Godot rail's button ids; the Unity port orders by talking, BarMenu) ("k0.r&lt;i&gt;" on the corner rail, "d&lt;i&gt;"), or -1.</summary>
        public static int DrinkOf(string bid)
        {
            if (bid.StartsWith("k0.r", StringComparison.Ordinal))
                return (int)GdVar.Int(bid.Substring(4));
            if (bid.StartsWith("d", StringComparison.Ordinal))
                return (int)GdVar.Int(bid.Substring(1));
            return -1;
        }

        /// <summary>bar.gd:344-373 order: "?" (no such drink), "cheat" (THE GRANDMA for a
        /// cheat), "queued" (already waiting), "chips" (can't pay), or "" = paid and queued (a shout jumps the queue).
        /// "Queued" counts only orders still in <see cref="BarOrders.Queue"/>: the drink she's making has left it (Unity
        /// BarTable.Serve), so each player may have one order waiting while she makes another; a third is refused.
        /// <paramref name="chips"/> = what the player has; <paramref name="spent"/> = what casino.spend took;
        /// <paramref name="nightDrinks"/> = the night row's drink count (null = no row), +1 for a boozy order.</summary>
        /// <summary>Why drink <paramref name="i"/> can't be ordered now, in <see cref="Order"/>'s order ("cheat", "queued",
        /// "chips"), or "" when it can. Never "cut": no cut-off, however drunk (the owner 2026-12-20; bar.gd refused "cut" for
        /// 60 s after a nap). Chips -1 = unknown (not checked). Her brain asks this before she answers,
        /// so her line says what really happens (2026-12-20 PC take 2: two orders were refused for chips after she'd
        /// already said she was pouring).</summary>
        public static string Refusal(int i, long chips, bool cheat, bool queued)
        {
            if (i < 0 || i >= Drinks.Length)
                return "?";
            BarDrink d = Drinks[i];
            if (d.Id == "grandma" && cheat)
                return "cheat";
            if (queued)
                return "queued";
            if (d.Price > 0 && chips >= 0 && chips < d.Price)
                return "chips";
            return "";
        }

        /// <param name="second">The second drink of one order ("a beer and a shot"): it waits behind the first.</param>
        public static string Order(BarOrders o, int pid, int i, bool shout, long chips, out long spent, ref long? nightDrinks, bool second = false)
        {
            spent = 0;
            if (i < 0 || i >= Drinks.Length)
                return "?";
            BarDrink d = Drinks[i];
            bool boozy = d.Buzz != 0.0;
            bool queued = false;
            foreach (var q in o.Queue)
                if (q.Pid == pid)
                    queued = true;
            string why = Refusal(i, chips, o.Cheats.Has(pid), queued && !second);
            if (why != "")
                return why;
            if (d.Price > 0)
                spent = d.Price;
            o.Tab[pid] = o.Tab.Get(pid, 0) + d.Price;
            if (nightDrinks.HasValue && boozy)
                nightDrinks = nightDrinks.Value + 1;
            if (shout)
                o.Queue.Insert(0, (pid, i));
            else
                o.Queue.Add((pid, i));
            return "";
        }

        // ------------------------------------------------------------------ serving (the Unity port, the owner 2026-12-19 / 20)
        // Every order gets the whole routine, one at a time in queue order: Lilith goes to the drink's station, makes it,
        // carries it to the buyer's spot behind the counter and sets it down in front of them, where it stays. The server
        // times it; every client animates the same legs from one serve-start message. (Godot served 0.9 s apart.)
        // 2026-12-20 (the owner, after the first demo video): "interacting with Lilith is the experience, not the drink".
        // No 4-6 s target any more: a serve takes as long as her slow, deliberate walk and work need. Her walk is the
        // Mixamo catwalk, and these numbers are its root motion at her size (LilithStudio.MeasureWalk), so the clients move
        // her exactly at the clip's stride: no foot sliding.

        /// <summary>The catwalk clips play at this rate (slower than Mixamo's own: sultry, unhurried).</summary>
        public const double WalkPace = 0.85;
        /// <summary>Her cruising speed (m/s): the catwalk loop's stride (1.016 m/s at her 1.86 m) at <see cref="WalkPace"/>.</summary>
        public const double ServeWalk = 1.016 * WalkPace;
        /// <summary>The walk-start clip (Female Start Walking) at <see cref="WalkPace"/>: seconds, and metres it covers.</summary>
        public const double StartT = 1.867 / WalkPace, StartD = 1.79;
        /// <summary>The walk-stop clip (Catwalk Walk Stop) at <see cref="WalkPace"/>: seconds, and metres it covers.</summary>
        public const double StopT = 1.933 / WalkPace, StopD = 0.892;
        /// <summary>A short walk (too short for the start and stop clips) eases in and out over this long at each end.</summary>
        public const double WalkEase = 0.7;
        /// <summary>Turning on the spot, eased: a fixed settle plus this many seconds per 180 degrees.</summary>
        public const double TurnSettle = 0.45, TurnPer180 = 1.7;
        // Her work is captured takes (2026-12-21, the owner: her arms like a real person's; the drink stays where she puts it). Their
        // seconds, clip time / rate. (captured = false everywhere below: the version before it, --lilith-takes=0.)
        /// <summary>Pour: glass down, bottle opened, poured, the glass over to the buyer; Shake: the shake in the middle of it; Stow: the
        /// bottle or shaker back under the counter; Set, SetLeft: a drink she brings, put down in front of them (from her right or left
        /// hand); Fetch: a glass and a bottle off the back bar; Reach: one thing off it; Low: a scratcher off the console; Pull: a beer.</summary>
        public const double TakePace = 0.9, PourTake = 10.6 / TakePace, PourDown = 8.9 / TakePace, ShakeTake = 5.6 / TakePace, StowTake = 0.95 / TakePace,
            SetTake = 3.2 / TakePace, SetDown = 1.8 / TakePace, SetLeftTake = 2.6 / TakePace, SetLeftDown = 0.9 / TakePace,
            FetchTake = 2.4 / TakePace, ReachTake = 1.6 / TakePace, LowTake = 2.0 / TakePace, PullTake = 5.65 / TakePace;
        /// <summary>Clearing a glass: from the start of her reach to her hand closing on it, and to the end of that take.</summary>
        public const double ClearPick = 1.15 / TakePace, ClearTake = 2.5 / TakePace;

        /// <summary>Whether she makes it in front of the buyer (poured, or shaken and poured), glass and bottle brought from the back bar.</summary>
        public static bool PouredThere(int drink, bool captured = true) => captured && ServeStation(drink) == "shelf" && Drinks[drink].Id != "pacifico";

        /// <summary>The last leg, at the counter, and when in it the drink stands in front of the buyer (the server puts it there then).</summary>
        public static double ServeFinish(int drink, bool captured = true) => !captured ? 1.8
            : PouredThere(drink) ? PourTake + (Shaken(drink) ? ShakeTake : 0.0) + StowTake : ServeStation(drink) == "taps" ? SetLeftTake : SetTake;
        public static double ServeDown(int drink, bool captured = true) => !captured ? 0.9
            : PouredThere(drink) ? PourDown + (Shaken(drink) ? ShakeTake : 0.0) : ServeStation(drink) == "taps" ? SetLeftDown : SetDown;

        /// <summary>Her one-shot actions (pour, reach, slide) play at this rate.</summary>
        public const double ActPace = 0.75;

        /// <summary>Where a drink is made: "taps" (draught), "shelf" (bottles and spirits), "glasses" (a glass from the
        /// rack: water, coffee), "register" (a scratcher). "" for no such drink.</summary>
        public static string ServeStation(int drink)
        {
            if (drink < 0 || drink >= Drinks.Length)
                return "";
            switch (Drinks[drink].Id)
            {
                case "suds":
                case "swamp":
                    return "taps";
                case "water":
                case "coffee":
                    return "glasses";
                case "scratch":
                    return "register";
                default:
                    return "shelf";
            }
        }

        /// <summary>How long she works at a station (picking up, pouring), before the captured takes.</summary>
        public static double ServeWork(string station)
        {
            switch (station)
            {
                case "taps": return 3.4;
                case "glasses": return 2.8;
                case "register": return 2.2;
                default: return 4.4;   // (the shelf: take the bottle down, then pour)
            }
        }

        /// <summary>Turning on the spot through deg degrees (eased; nothing under 3 degrees).</summary>
        public static double TurnTime(double deg)
        {
            deg = Math.Abs(deg);
            return deg < 3.0 ? 0.0 : TurnSettle + TurnPer180 * Math.Min(deg, 180.0) / 180.0;
        }

        /// <summary>Whether a walk of dist metres uses the start and stop clips (else it eases in and out).</summary>
        public static bool LongWalk(double dist) => dist >= StartD + StopD + 0.2;

        /// <summary>Moving dist metres from standing to standing: the start clip, cruising at <see cref="ServeWalk"/>, the stop
        /// clip; a short one eases in and out (a trapezoid of speed, ramps of <see cref="WalkEase"/>; a very short one a
        /// triangle). 0 for no distance.</summary>
        public static double MoveTime(double dist)
        {
            if (dist < 0.02)
                return 0.0;
            if (LongWalk(dist))
                return StartT + StopT + (dist - StartD - StopD) / ServeWalk;
            if (dist >= WalkEase * ServeWalk)
                return dist / ServeWalk + WalkEase;
            return 2.0 * Math.Sqrt(dist * WalkEase / ServeWalk);
        }

        /// <summary>A whole walk: turn to the way (turnIn degrees), move dist metres, turn to face the work (turnOut).</summary>
        public static double WalkTime(double dist, double turnIn, double turnOut) => TurnTime(turnIn) + MoveTime(dist) + TurnTime(turnOut);

        /// <summary>One serve's legs (seconds from its start): Go (to the station), Work (make it), Carry (to the buyer's
        /// spot), Finish (pour it there or not, and set it down in front of them).</summary>
        public readonly struct ServeLegs
        {
            public readonly double Go, Work, Carry, Finish, Down;
            public ServeLegs(double go, double work, double carry, double finish, double down)
            {
                Go = go;
                Work = work;
                Carry = carry;
                Finish = finish;
                Down = down;
            }
            public double Total => Go + Work + Carry + Finish;
            /// <summary>When the drink stands in front of the buyer (the server puts it there; her hand opens a moment later).</summary>
            public double Release => Go + Work + Carry + Down;
            /// <summary>The leg at time t (0 go, 1 work, 2 carry, 3 finish, 4 done).</summary>
            public int LegAt(double t) => t < Go ? 0 : t < Go + Work ? 1 : t < Go + Work + Carry ? 2 : t < Total ? 3 : 4;
        }

        /// <summary>The serve plan for a drink from her two walks' times (seconds, <see cref="WalkTime"/>: to the station,
        /// and from there to the buyer's spot): exactly as long as they and the work take. No padding, no hurrying.</summary>
        public static ServeLegs ServePlan(int drink, double goTime, double carryTime, bool captured = true)
            => new ServeLegs(Math.Max(0.0, goTime), ServeWorkFor(drink, captured), Math.Max(0.0, carryTime), ServeFinish(drink, captured), ServeDown(drink, captured));

        /// <summary>Before the captured takes: a shaken drink's work at the back bar (2026-12-20, the owner: "interacting with Lilith is the
        /// experience", drink speed doesn't matter): long enough for a slow shake at her pace, not a cut flair.</summary>
        public const double ShakeWork = 9.0;

        /// <summary>The drinks she shakes (in the Boston shaker) rather than pours: THE GRANDMA and MOON MILK.</summary>
        public static bool Shaken(int drink) => drink >= 0 && drink < Drinks.Length && (Drinks[drink].Id == "grandma" || Drinks[drink].Id == "moon");

        /// <summary>The work leg for a drink: <see cref="ShakeWork"/> when it's shaken, else its station's.</summary>
        public static double ServeWorkFor(int drink, bool captured = true)
        {
            string st = ServeStation(drink);
            if (!captured)
                return Shaken(drink) ? ShakeWork : ServeWork(st);
            return PouredThere(drink) ? FetchTake : st == "taps" ? PullTake : st == "register" ? LowTake : ReachTake;
        }

        /// <summary>bar.gd:424-436 buy_round: the bell's price, 10 chips a head at the counter.</summary>
        public static long RoundPrice(int atCounter)
        {
            return 10 * (long)atCounter;
        }

        /// <summary>bar.gd:530-537 scratch_rtp: the expected pay per WIN (x price).</summary>
        public static double ScratchRtp()
        {
            double tot = 0.0;
            double ev = 0.0;
            for (int i = 0; i < ScratchWeights.Length; i++)
                tot += ScratchWeights[i];
            for (int i = 0; i < ScratchWeights.Length; i++)
                ev += ScratchWeights[i] / tot * ScratchPay[i];
            return ev;
        }

        /// <summary>bar.gd:540-541 _win_chance: tuned to a 90% return.</summary>
        public static double WinChance()
        {
            return 0.90 / ScratchRtp();
        }

        /// <summary>bar.gd:544-553 _pick_win: which symbol a winning card shows (one randf() * total weight).</summary>
        public static string PickWin(GodotRng rng)
        {
            double tot = 0.0;
            for (int i = 0; i < ScratchWeights.Length; i++)
                tot += ScratchWeights[i];
            double r = rng.Randf() * tot;
            for (int i = 0; i < ScratchWeights.Length; i++)
            {
                r -= ScratchWeights[i];
                if (r <= 0.0)
                    return ScratchSyms[i];
            }
            return "GNOME";
        }

        /// <summary>bar.gd:557-560 scratch_sim: one whole scratcher's payout in chips.</summary>
        public static long ScratchSim(GodotRng rng)
        {
            if (rng.Randf() < WinChance())
            {
                string s = PickWin(rng);
                return Drinks[Scratch].Price * ScratchPay[Array.IndexOf(ScratchSyms, s)];
            }
            return 0;
        }

        /// <summary>bar.gd:512-520 (_spawn_card) a new scratcher's three symbols: a win (three of PickWin) or three
        /// <c>randi() % 6</c> draws, re-drawn until they are not all the same.</summary>
        public static List<string> CardSyms(GodotRng rng)
        {
            if (rng.Randf() < WinChance())
            {
                string s = PickWin(rng);
                return new List<string> { s, s, s };
            }
            while (true)
            {
                string a = ScratchSyms[rng.Randi() % 6];
                string b = ScratchSyms[rng.Randi() % 6];
                string c = ScratchSyms[rng.Randi() % 6];
                if (!(a == b && b == c))
                    return new List<string> { a, b, c };
            }
        }

        /// <summary>bar.gd:785-787 (_scratch) the card's text with <paramref name="shown"/> symbols scratched off.</summary>
        public static string CardText(IReadOnlyList<string> syms, int shown)
        {
            string txt = "";
            for (int i = 0; i < 3; i++)
                txt += (i < shown ? syms[i] : "?") + (i < 2 ? "  " : "");
            return txt;
        }

        /// <summary>bar.gd:789-791 (_scratch) what a fully scratched card pays: price * SCRATCH_PAY for three alike, else 0.</summary>
        public static long CardPay(IReadOnlyList<string> syms, int price)
        {
            if (syms[0] == syms[1] && syms[1] == syms[2])
                return price * ScratchPay[Array.IndexOf(ScratchSyms, syms[0])];
            return 0;
        }
    }
}
