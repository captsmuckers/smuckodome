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
        public bool Roll, Fin, Jet, Spin, Shield, Slowed, Slick;
        /// <summary>Just rescued off track (the screen dips).</summary>
        public bool Off;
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
            string suf = "th";
            if (n % 100 < 11 || n % 100 > 13)
                suf = new[] { "th", "st", "nd", "rd", "th", "th", "th", "th", "th", "th" }[n % 10];
            return GdFormat.F("%d%s", n, suf);
        }

        /// <summary>:2421-2422 _clock_str: "1:04.8".</summary>
        public static string ClockStr(double t) => GdFormat.F("%d:%04.1f", (long)t / 60, GdMath.FMod(t, 60.0));

        /// <summary>:2427-2434 hud: the clock and GET READY; the title with the track (and the cup).</summary>
        public KartHud Hud()
        {
            string center = "";
            if (State == "grid")
                center = GridT > 3.0 ? "GET READY" : "";
            string tt = T == null ? Title : GdFormat.F("%s: %s", Title, T.Title);
            if (CupLabel() != "" && T != null)
                tt = GdFormat.F("%s · %s", CupLabel(), T.Title);
            return new KartHud { Title = tt, Timer = State != "standings" ? TimeLeft : -1.0, Center = center };
        }

        /// <summary>:2466-2494 drive_prompt_for: place, lap (FINAL LAP), the item's button, the drift tier or what's
        /// wrong; on the grid the keys. null = nothing from the server yet.</summary>
        public static string DrivePromptFor(KartMe? me)
        {
            if (me == null)
                return "";
            string head = GdFormat.F("%s/%d    LAP %d/%d", Ord(me.Pos), me.N, me.Lap, me.Laps);
            if (me.Lap == me.Laps && me.Laps > 1 && me.State == "race")
                head = GdFormat.F("%s/%d    FINAL LAP", Ord(me.Pos), me.N);
            if (me.Fin)
                return GdFormat.F("%s    FINISHED", Ord(me.Pos));
            if (me.State == "grid")
                return "{drive}    {sprint} drift";
            var parts = new List<string> { head };
            if (me.Item != "")
                parts.Add("{slap}");   // (just the button: the weapon itself is on the kart)
            if (me.Drift >= 0)
                parts.Add(new[] { "DRIFT", "DRIFT: BLUE", "DRIFT: ORANGE", "DRIFT: PURPLE!" }[me.Drift]);
            else if (me.Spin)
                parts.Add("WHOA");
            else if (me.Slick)
                parts.Add("NO GRIP");
            else
                parts.Add("{sprint} drift");
            return string.Join("    ", parts);
        }

        /// <summary>:2500-2513 records_stats.</summary>
        public KartRecords RecordsStats()
        {
            var o = new KartRecords { Level = TrackId };
            string tt = T != null ? T.Title : TrackId;
            foreach (var r in Racers)
            {
                if (r.Cpu)
                    continue;
                if (r.BestLap > 0.0)
                {
                    o.Lap[r.Pid] = GdMath.Snapped(r.BestLap, 0.1);
                    o.Notes[r.Pid] = tt;
                }
                if (r.Fin)
                    o.Race[r.Pid] = GdMath.Snapped(r.FinT, 0.1);
            }
            return o;
        }

        /// <summary>The order for the results card: everyone's place, people and CPUs (those still driving by how far they got); a cup's last race: the
        /// place on points. (After <see cref="ResultsText"/>.)</summary>
        public GdDict<int, int> Places()
        {
            var o = new GdDict<int, int>();
            if (Cup != null && LastOf(Cup) && !Practicing)
            {
                foreach (var r in Standings(new GdDict<string, long>()).Rows)
                    o[r.Pid] = o.Count + 1;
                return o;
            }
            Rank();
            foreach (var r in Racers)
                o[r.Pid] = r.Rank + 1;
            return o;
        }

        /// <summary>:2516-2519 results_text.</summary>
        public string ResultsText()
        {
            if (Cup != null && LastOf(Cup) && !Practicing)
                return CupResultsText();
            return RaceResultsText();
        }

        /// <summary>:2524-2569 _cup_results_text: the final standings, the cup to the best human on points (alone with the
        /// CPUs: only 1st overall), podium fame, then the last race's own awards.</summary>
        public string CupResultsText()
        {
            CupRaceOver();   // (the last race's points, if the clock or the finish window ended it)
            var d = Standings(new GdDict<string, long>());
            var c = CupOf(Cup!.Id)!;
            var titles = new List<string>();
            foreach (var t in c.Open) titles.Add(TitleOf(t));
            var lines = new List<string> { GdFormat.F("%s: FINAL STANDINGS", c.Name), string.Join(" · ", titles), "" };
            var rows = d.Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var pl = new List<string>();
                foreach (var x in r.Places) pl.Add(x > 0 ? GdFormat.Str(x) : "-");
                lines.Add(GdFormat.F("%s  %s%s   %d pts   (%s)", Ord(i + 1), r.Name, r.Cpu ? " (CPU)" : "", r.Pts, string.Join(" / ", pl)));
            }
            lines.Add("");
            var humans = rows.FindAll(r => !r.Cpu && H.InRoster(r.Pid));
            var w = humans.Count > 0 ? humans[0] : null;
            if (w != null && humans.Count == 1 && rows[0] != w)
                w = null;   // alone with the CPUs: only 1st on points wins
            if (w != null)
            {
                lines.Add(GdFormat.F("%s WINS THE %s", w.Name, c.Name));
                WinnerPid = w.Pid;
                Note(w.Pid, "Won the " + GdStrings.Capitalize(c.Name), "win");
                for (int k = 1; k < Math.Min(3, humans.Count); k++)
                    if (rows.IndexOf(humans[k]) < 3)
                        Note(humans[k].Pid, "Cup podium", "fame");
            }
            else if (humans.Count > 0)
            {
                lines.Add(GdFormat.F("%s: %s on points. The computers took the cup. They felt nothing.", humans[0].Name, Ord(rows.IndexOf(humans[0]) + 1)));
                if (rows.IndexOf(humans[0]) < 3)
                    Note(humans[0].Pid, "Cup podium", "fame");
            }
            lines.Add("");
            lines.Add(RaceResultsText(false));
            return string.Join("\n", lines);
        }

        /// <summary>:2572-2643 _race_results_text: the order with times, who won, then the awards (fastest lap, drift
        /// royalty, menace, shortcuts, crash test dummy, scenic route). full = false: the last race of a cup (no winner here).</summary>
        public string RaceResultsText(bool full = true)
        {
            Rank();
            var lines = new List<string> { GdFormat.F("SMUCKODOME GRAND PRIX: %s", T != null ? T.Title : ""), LevelSeed.Label(BoxSeed, "Hooks", "Classic hooks"), "" };
            if (!full)
                lines = new List<string> { GdFormat.F("LAST RACE: %s", T != null ? T.Title : "") };
            var order = new List<KartRacer>(Racers);
            GdSort.Custom(order, (x, y) => x.Rank < y.Rank);
            foreach (var r in order)
            {
                string t = r.Fin ? ClockStr(r.FinT) : GdFormat.F("DNF (lap %d)", (long)Math.Min(r.Laps + 1, Laps));
                string bl = r.BestLap > 0.0 ? GdFormat.F("   best lap %.1fs", r.BestLap) : "";
                lines.Add(GdFormat.F("%s  %s%s   %s%s", Ord(r.Rank + 1), r.Name, r.Cpu ? " (CPU)" : "", t, bl));
            }
            lines.Add("");
            var humans = order.FindAll(r => !r.Cpu);
            bool solo = humans.Count == 1;
            KartRacer? w = null;
            if (humans.Count > 0 && (humans[0].Fin || TimedOut))
                w = humans[0];   // finished first among humans, or furthest along when the clock ran out
            if (w != null && solo && w.Rank != 0)
                w = null;        // alone with the CPUs: only 1st place overall wins
            if (!full)
                w = null;
            if (w != null)
            {
                lines.Add(TimedOut && !w.Fin ? GdFormat.F("%s WINS THE CUP (furthest along at the bell)", w.Name) : GdFormat.F("%s WINS THE CUP", w.Name));
                WinnerPid = w.Pid;
                Note(w.Pid, "Won the Smuckodome Grand Prix", "win");
                for (int k = 1; k < Math.Min(3, humans.Count); k++)
                    if (humans[k].Fin)
                        Note(humans[k].Pid, "Podium", "fame");
            }
            else if (!full)
            {
            }
            else if (humans.Count > 0 && humans[0].Fin)
            {
                lines.Add(GdFormat.F("%s: %s. The computers took the cup. They felt nothing.", humans[0].Name, Ord(humans[0].Rank + 1)));
                if (humans[0].Rank < 3)
                    Note(humans[0].Pid, "Podium", "fame");
            }
            else if (humans.Count > 0)
                lines.Add("No human finished. The computers are being gracious about it, which is worse.");
            lines.Add("");
            var fastest = new GdDict<int, double>();
            var drifts = new GdDict<int, double>();
            var hits = new GdDict<int, double>();
            var spun = new GdDict<int, double>();
            var swims = new GdDict<int, double>();
            var cuts = new GdDict<int, double>();
            foreach (var r in humans)
            {
                if (r.BestLap > 0.0) fastest[r.Pid] = 1000.0 - r.BestLap;
                if (r.Drifts > 0) drifts[r.Pid] = r.Drifts;
                if (r.Hits > 0) hits[r.Pid] = r.Hits;
                if (r.Spun > 0) spun[r.Pid] = r.Spun;
                if (r.Respawns > 0) swims[r.Pid] = r.Respawns;
                if (r.Shortcuts > 1) cuts[r.Pid] = r.Shortcuts;
            }
            int fp = TopOf(fastest);   // (the best human: 0 when only CPUs set a lap)
            if (fp != 0)
            {
                lines.Add(GdFormat.F("Fastest lap: %s (%.1fs)", ByPid[fp].Name, 1000.0 - fastest[fp]));
                Note(fp, "Fastest lap");
            }
            AwardNamed(lines, drifts, "Drift royalty: %s (%d drift boosts)", "fame");
            AwardNamed(lines, hits, "Uninsurable: %s (%d karts hit)", "fame");
            AwardNamed(lines, cuts, "Knows a shortcut: %s (%d shortcuts taken)", "fame");
            AwardNamed(lines, spun, "Crash test dummy: %s (spun out %d times)", "shame");
            AwardNamed(lines, swims, "Took the scenic route: %s (%d trips back to a checkpoint)", "shame");
            return string.Join("\n", lines);
        }

        /// <summary>:2646-2653 _award_named (the counts are ints: "%d").</summary>
        void AwardNamed(List<string> lines, GdDict<int, double> d, string fmt, string kind)
        {
            if (d.Count == 0)
                return;
            int b = TopOf(d);
            if (b == 0)
                return;
            lines.Add(GdFormat.F(fmt, ByPid[b].Name, (long)d[b]));
            Note(b, GdStrings.StripEdges(fmt.Split(':')[0]), kind);
        }

        /// <summary>mode.gd:316-325 top_of: the best HUMAN in d, 0 if none (ties: the earlier entry).</summary>
        public int TopOf(GdDict<int, double> d)
        {
            int best = 0;
            double bv = -1.0;
            foreach (var kv in d)
            {
                if (IsBotId(kv.Key))
                    continue;
                if (kv.Value > bv)
                {
                    bv = kv.Value;
                    best = kv.Key;
                }
            }
            return best;
        }

        /// <summary>mode.gd:336-341 is_bot_id: --bot clients and bodies not in the roster (in labs a body counts).</summary>
        public bool IsBotId(int pid)
        {
            if (H.IsBot(pid))
                return true;
            if (H.InRoster(pid))
                return false;
            return !(H.Lab != "" && H.HasBody(pid));
        }

        /// <summary>mode.gd:383-384 note.</summary>
        public void Note(int pid, string title, string kind = "fame") => Awarded.Add(new Award(pid, title, kind));
    }
}
