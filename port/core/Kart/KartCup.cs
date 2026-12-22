using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>kart_race.gd:43-47 one cup: four tracks in order.</summary>
    public sealed class KartCupDef
    {
        public readonly string Id, Name;
        public readonly string[] Tracks;
        public KartCupDef(string id, string name, params string[] tracks) { Id = id; Name = name; Tracks = tracks; }
        /// <summary>The tracks it's raced on now: all of them but the hidden (<see cref="KartRace.Hidden"/>).</summary>
        public string[] Open => Array.FindAll(Tracks, t => !KartRace.IsHidden(t));
    }

    /// <summary>kart_race.gd:81-82 the cup in progress (the server's, between the races: each race is its own load of
    /// the mode, so Unity keeps this static): {"id", "race" (0-based), "pts", "names", "cpu", "places", "play"}, plus the
    /// "scored_N" marks.</summary>
    public sealed class KartCupState
    {
        public string Id = "";
        public int Race;
        public GdDict<string, long> Pts = new GdDict<string, long>();
        public GdDict<string, string> Names = new GdDict<string, string>();
        public GdDict<string, bool> Cpu = new GdDict<string, bool>();
        public GdDict<string, List<long>> Places = new GdDict<string, List<long>>();
        public GdDict<string, double> Play = new GdDict<string, double>();
        /// <summary>The "scored_N" keys: races already scored (in order).</summary>
        public List<int> Scored = new List<int>();
    }

    public sealed class KartStandingRow
    {
        public int Pid;
        public string Name = "";
        public bool Cpu;
        public long Pts, Got;
        public List<long> Places = new List<long>();
    }

    /// <summary>kart_race.gd:918-928 standings(): the board's data.</summary>
    public sealed class KartStandings
    {
        public string Cup = "", Track = "", Next = "", NextTitle = "";
        public int Race;
        public bool Final;
        public List<KartStandingRow> Rows = new List<KartStandingRow>();
    }

    /// <summary>
    /// P4-KART-07 (cup half): CUPS / CUP_POINTS (kart_race.gd:43-49), cup_of, cup_label, a cup race's points by place
    /// (_cup_race_over :868-905), the standings board's rows (:918-928), _last_place, the next track's title. Loading the
    /// next race and drawing the board are Unity's.
    /// </summary>
    public partial class KartRace
    {
        public static readonly KartCupDef[] Cups =
        {
            new KartCupDef("cup_picnic", "ROOKIE CUP", "court", "beach", "jungle", "factory"),
            new KartCupDef("cup_thunder", "THUNDER CUP", "park", "harbour", "snow", "neon"),
            new KartCupDef("cup_inferno", "INFERNO CUP", "alley", "haunted", "volcano", "space"),
        };
        public static readonly long[] CupPoints = { 15, 12, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };
        public const double StandingsT = 10.0;
        public static readonly string[] TrackIds = { "court", "beach", "jungle", "factory", "park", "harbour", "snow", "neon", "alley", "haunted", "volcano", "space" };

        /// <summary>Tracks that aren't ready: nobody is offered them, no cup goes there and no random pick lands on them (an explicit --track=
        /// still does). THE list (2026-12-22): empty it to have them all back.</summary>
        public static readonly string[] NotReady = { "neon", "space", "beach" };
        /// <summary>What's hidden now. The game hides <see cref="NotReady"/> as it starts (AppEntry); the tests see every track.</summary>
        public static string[] Hidden = Array.Empty<string>();
        public static bool IsHidden(string track) => Array.IndexOf(Hidden, track) >= 0;

        /// <summary>How many races a cup has now (by its id or its name).</summary>
        public static int CupRaces(string cup) => Array.Find(Cups, c => c.Id == cup || c.Name == cup)?.Open.Length ?? 4;
        /// <summary>Is this the cup's last race?</summary>
        public static bool LastOf(KartCupState cup) => cup.Race >= CupRaces(cup.Id) - 1;

        /// <summary>The cup in progress (null = a single race).</summary>
        public KartCupState? Cup;
        /// <summary>The last standings shown (_c_standings: last_standings).</summary>
        public KartStandings? LastStandings;

        public static KartCupDef? CupOf(string id)
        {
            foreach (var c in Cups)
                if (c.Id == id)
                    return c;
            return null;
        }

        /// <summary>:211-214 cup_label: "THUNDER CUP 2/4" ("" = a single race).</summary>
        public string CupLabel() => Cup == null ? "" : GdFormat.F("%s %d/%d", CupOf(Cup.Id)!.Name, (long)(Cup.Race + 1), (long)CupRaces(Cup.Id));

        /// <summary>:868-905 _cup_race_over: points by finishing place, the standings for everyone; the last race
        /// ends the match (its results have the podium).</summary>
        public void CupRaceOver()
        {
            var cup = Cup!;
            if (cup.Scored.Contains(cup.Race))
                return;
            cup.Scored.Add(cup.Race);
            Rank();
            if (!LastOf(cup) && !Practicing)
                H.RecordStats();
            var order = new List<KartRacer>(Racers);
            GdSort.Custom(order, (x, y) => x.Rank < y.Rank);
            var gained = new GdDict<string, long>();
            foreach (var r in order)
            {
                string k = r.Pid.ToString();
                long pts = r.Rank < CupPoints.Length ? CupPoints[r.Rank] : 0;
                gained[k] = pts;
                cup.Pts[k] = cup.Pts.Get(k, 0L) + pts;
                cup.Names[k] = r.Name;
                cup.Cpu[k] = r.Cpu;
                if (!cup.Places.ContainsKey(k))
                    cup.Places[k] = new List<long>();
                while (cup.Places[k].Count < cup.Race)
                    cup.Places[k].Add(0);   // (joined late: no place in the races before)
                cup.Places[k].Add(r.Rank + 1);
            }
            foreach (var kv in PlayTime)
                cup.Play[kv.Key.ToString()] = cup.Play.Get(kv.Key.ToString(), 0.0) + kv.Value;
            LabM["cup_races"] = (long)(cup.Race + 1);
            H.LogLine(GdFormat.F("Cup %s race %d/%d (%s): %s", cup.Id, (long)(cup.Race + 1), (long)CupRaces(cup.Id), TrackId, GdFormat.Str(gained)));
            if (LastOf(cup))
                return;   // (state stays "done": the match ends here)
            State = "standings";
            StandT = H.Lab == "" ? StandingsT : 3.0;
            LastStandings = Standings(gained);
        }

        /// <summary>:918-928 standings: the cup, the race just run, the next track and a row per racer by points.</summary>
        public KartStandings Standings(GdDict<string, long> gained)
        {
            var cup = Cup!;
            var rows = new List<KartStandingRow>();
            foreach (var kv in cup.Pts)
                rows.Add(new KartStandingRow
                {
                    Pid = int.Parse(kv.Key), Name = cup.Names.Get(kv.Key, "?"), Cpu = cup.Cpu.Get(kv.Key, false), Pts = kv.Value,
                    Got = gained.Get(kv.Key, 0L), Places = cup.Places.TryGetValue(kv.Key, out var pl) ? pl : new List<long>(),
                });
            GdSort.Custom(rows, (a, b) => a.Pts != b.Pts ? a.Pts > b.Pts : LastPlace(a) < LastPlace(b));
            var c = CupOf(cup.Id)!;
            string nxt = !LastOf(cup) ? c.Open[cup.Race + 1] : "";
            return new KartStandings
            {
                Cup = c.Name, Race = cup.Race + 1, Track = T != null ? T.Title : "", Next = nxt, NextTitle = TitleOf(nxt), Rows = rows,
                Final = LastOf(cup),
            };
        }

        public static long LastPlace(KartStandingRow row) => row.Places.Count > 0 ? row.Places[row.Places.Count - 1] : 99;

        /// <summary>:937-942 _title_of: a track's title ("" for no track).</summary>
        public static string TitleOf(string t)
        {
            if (t == "")
                return "";
            lock (_titles)
            {
                if (!_titles.TryGetValue(t, out var s))
                    _titles[t] = s = KartTracks.Make(t)?.Title ?? "";
                return s;
            }
        }

        static readonly Dictionary<string, string> _titles = new Dictionary<string, string>();
    }
}
