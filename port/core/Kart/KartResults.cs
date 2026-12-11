using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Kart
{
    /// <summary>kart_race.gd:2440-2444 _send_me: a player's own kart status for the prompt line.</summary>
    public sealed class KartMe
    {
        public long Pos, N, Lap, Laps = KartRace.LapsDefault;
        public string Item = "", State = "";
        public bool Roll, Fin, Jet, Spin, Shield, Fined, Slick;
        /// <summary>The drift tier, -1 = not drifting.</summary>
        public long Drift = -1;
    }

    /// <summary>kart_race.gd:2427-2434 hud().</summary>
    public sealed class KartHud
    {
        public string Title = "", Center = "";
        public double Timer;
    }

    /// <summary>records_stats(): a fastest lap per human (the track as its note) and their race time on this track.</summary>
    public sealed class KartRecords
    {
        public GdDict<int, double> Lap = new GdDict<int, double>();
        public GdDict<int, string> Notes = new GdDict<int, string>();
        public GdDict<int, double> Race = new GdDict<int, double>();
        public string Level = "";
    }

    /// <summary>
    /// P4-KART-09: the HUD, the prompt line, records and the results text (kart_race.gd:2414-2663): _ord, _clock_str,
    /// hud, drive_prompt_for, records_stats, results_text, _cup_results_text, _race_results_text, _award_named; with
    /// mode.gd's top_of / note / is_bot_id. Who wins: the best-placed human who finished (alone with the CPUs: only 1st
    /// overall), the furthest-along human when the clock ran out; a cup: the best human on points.
    /// </summary>
    public partial class KartRace
    {
        /// <summary>:2414-2418 _ord: 1st, 2nd, 3rd, 4th, 11th..13th, 21st.</summary>
        public static string Ord(long n)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2421-2422 _clock_str: "1:04.8".</summary>
        public static string ClockStr(double t) => throw new System.NotImplementedException();

        /// <summary>:2427-2434 hud: the clock and GET READY; the title with the track (and the cup).</summary>
        public KartHud Hud()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2466-2494 drive_prompt_for: place, lap (FINAL LAP), the item, the floatie, the drift tier or what's
        /// wrong; on the grid the keys. null = nothing from the server yet.</summary>
        public static string DrivePromptFor(KartMe? me)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2500-2513 records_stats.</summary>
        public KartRecords RecordsStats()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2516-2519 results_text.</summary>
        public string ResultsText()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2524-2569 _cup_results_text: the final standings, the cup to the best human on points (alone with the
        /// CPUs: only 1st overall), podium fame, then the last race's own awards.</summary>
        public string CupResultsText()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2572-2643 _race_results_text: the order with times, who won, then the awards (fastest lap, drift
        /// royalty, menace, shortcuts, gnome magnet, scenic route). full = false: the last race of a cup (no winner here).</summary>
        public string RaceResultsText(bool full = true)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2646-2653 _award_named (the counts are ints: "%d").</summary>
        void AwardNamed(List<string> lines, GdDict<int, double> d, string fmt, string kind)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>mode.gd:316-325 top_of: the best HUMAN in d, 0 if none (ties: the earlier entry).</summary>
        public int TopOf(GdDict<int, double> d)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>mode.gd:336-341 is_bot_id: --bot clients and bodies not in the roster (in labs a body counts).</summary>
        public bool IsBotId(int pid)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>mode.gd:383-384 note.</summary>
        public void Note(int pid, string title, string kind = "fame") => throw new System.NotImplementedException();
    }
}
