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

    /// <summary>The bar's ordering state (bar.gd:57-91): who is cut off, who cheated, Earl's queue, the tabs.</summary>
    public sealed class BarOrders
    {
        /// <summary>bar.gd:61 cut: pid -&gt; seconds cut off.</summary>
        public GdDict<int, double> Cut = new GdDict<int, double>();
        /// <summary>bar.gd:70 cheats: caught cheating today (no Grandma's punch).</summary>
        public GdDict<int, bool> Cheats = new GdDict<int, bool>();
        /// <summary>bar.gd:71 _queue: [pid, drink index].</summary>
        public List<(int Pid, int Drink)> Queue = new List<(int Pid, int Drink)>();
        /// <summary>bar.gd:90 tab: pid -&gt; chips spent at the bar.</summary>
        public GdDict<int, long> Tab = new GdDict<int, long>();
    }

    /// <summary>
    /// scripts/lobby/casino/bar.gd: EARL'S, the rules only (card L1-39 bar): the drink menu and prices, buzz levels,
    /// ordering (cut-offs, cheats, one order at a time, paying), the bell's round, and the scratcher odds and payouts.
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
        /// <summary>bar.gd:38</summary>
        public const double Nap = 8.0;
        /// <summary>bar.gd:39</summary>
        public const double WakeAt = 60.0;
        /// <summary>bar.gd:40</summary>
        public const double CutOff = 60.0;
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

        /// <summary>bar.gd:399-404 drink_of: the DRINKS index a button orders ("k0.r&lt;i&gt;" on the corner rail, "d&lt;i&gt;"), or -1.</summary>
        public static int DrinkOf(string bid)
        {
            if (bid.StartsWith("k0.r", StringComparison.Ordinal))
                return (int)GdVar.Int(bid.Substring(4));
            if (bid.StartsWith("d", StringComparison.Ordinal))
                return (int)GdVar.Int(bid.Substring(1));
            return -1;
        }

        /// <summary>bar.gd:344-373 order: "?" (no such drink), "cut" (boozy and cut off), "cheat" (THE GRANDMA for a
        /// cheat), "queued" (already waiting), "chips" (can't pay), or "" = paid and queued (a shout jumps the queue).
        /// <paramref name="chips"/> = what the player has; <paramref name="spent"/> = what casino.spend took;
        /// <paramref name="nightDrinks"/> = the night row's drink count (null = no row), +1 for a boozy order.</summary>
        public static string Order(BarOrders o, int pid, int i, bool shout, long chips, out long spent, ref long? nightDrinks)
        {
            spent = 0;
            if (i < 0 || i >= Drinks.Length)
                return "?";
            BarDrink d = Drinks[i];
            bool boozy = d.Buzz != 0.0;
            if (boozy && o.Cut.Has(pid))
                return "cut";
            if (d.Id == "grandma" && o.Cheats.Has(pid))
                return "cheat";
            foreach (var q in o.Queue)
                if (q.Pid == pid)
                    return "queued";
            if (d.Price > 0)
            {
                if (chips < d.Price)
                    return "chips";
                spent = d.Price;
            }
            o.Tab[pid] = o.Tab.Get(pid, 0) + d.Price;
            if (nightDrinks.HasValue && boozy)
                nightDrinks = nightDrinks.Value + 1;
            if (shout)
                o.Queue.Insert(0, (pid, i));
            else
                o.Queue.Add((pid, i));
            return "";
        }

        // ------------------------------------------------------------------ serving (the Unity port, the owner 2026-12-19)
        // Every order gets the whole routine, one at a time in queue order: Lilith goes to the drink's station, makes it,
        // carries it to the buyer's spot behind the counter and slides it the last bit along the counter. The server
        // times it; every client animates the same legs from one serve-start message. (Godot served 0.9 s apart.)

        /// <summary>Walking speed behind the bar (m/s).</summary>
        public const double ServeWalk = 1.6;
        /// <summary>The shortest a walk leg takes (a turn on the spot when she's already there).</summary>
        public const double ServeTurn = 0.4;
        /// <summary>Setting the drink down and pushing it off along the counter.</summary>
        public const double ServeSlide = 0.8;
        /// <summary>When, into the slide, the drink leaves her hand (the server spawns it then).</summary>
        public const double ServeRelease = 0.35;
        /// <summary>A whole serve takes this long, whatever the walks: padded at the station, or she hurries.</summary>
        public const double ServeMin = 4.0, ServeMax = 6.0;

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

        /// <summary>How long she works at a station (picking up, pouring).</summary>
        public static double ServeWork(string station)
        {
            switch (station)
            {
                case "taps": return 1.6;
                case "glasses": return 1.2;
                case "register": return 0.9;
                default: return 2.0;
            }
        }

        /// <summary>One serve's legs (seconds from its start): Go (to the station), Work (make it), Carry (to the buyer's
        /// spot), Slide (set it down and push it off).</summary>
        public readonly struct ServeLegs
        {
            public readonly double Go, Work, Carry, Slide;
            public ServeLegs(double go, double work, double carry, double slide)
            {
                Go = go;
                Work = work;
                Carry = carry;
                Slide = slide;
            }
            public double Total => Go + Work + Carry + Slide;
            /// <summary>When the drink leaves her hand (the server spawns it).</summary>
            public double Release => Go + Work + Carry + ServeRelease;
            /// <summary>The leg at time t (0 go, 1 work, 2 carry, 3 slide, 4 done).</summary>
            public int LegAt(double t) => t < Go ? 0 : t < Go + Work ? 1 : t < Go + Work + Carry ? 2 : t < Total ? 3 : 4;
        }

        /// <summary>The serve plan for a drink, from her walking distances (metres) to the station and from there to the
        /// buyer's spot: walks at <see cref="ServeWalk"/> (each at least <see cref="ServeTurn"/>); a serve shorter than
        /// <see cref="ServeMin"/> works longer at the station, one longer than <see cref="ServeMax"/> hurries the walks.</summary>
        public static ServeLegs ServePlan(int drink, double goDist, double carryDist)
        {
            double go = Math.Max(ServeTurn, Math.Max(0.0, goDist) / ServeWalk);
            double carry = Math.Max(ServeTurn, Math.Max(0.0, carryDist) / ServeWalk);
            double work = ServeWork(ServeStation(drink));
            double total = go + work + carry + ServeSlide;
            if (total < ServeMin)
                work += ServeMin - total;
            else if (total > ServeMax)
            {
                double room = Math.Max(2.0 * ServeTurn, ServeMax - work - ServeSlide);
                double k = room / (go + carry);
                go = Math.Max(ServeTurn, go * k);
                carry = Math.Max(ServeTurn, carry * k);
                double over = go + carry - room;
                if (over > 1e-9)
                {
                    // (one leg hit the floor: the other gives up the difference)
                    if (go > carry) go -= over; else carry -= over;
                }
            }
            return new ServeLegs(go, work, carry, ServeSlide);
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
