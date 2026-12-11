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
            new KartCupDef("cup_picnic", "PICNIC CUP", "court", "beach", "jungle", "factory"),
            new KartCupDef("cup_thunder", "THUNDER CUP", "park", "harbour", "snow", "neon"),
            new KartCupDef("cup_inferno", "INFERNO CUP", "alley", "haunted", "volcano", "space"),
        };
        public static readonly long[] CupPoints = { 15, 12, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };
        public const double StandingsT = 10.0;
        public static readonly string[] TrackIds = { "court", "beach", "jungle", "factory", "park", "harbour", "snow", "neon", "alley", "haunted", "volcano", "space" };

        /// <summary>The cup in progress (null = a single race).</summary>
        public KartCupState? Cup;
        /// <summary>The last standings shown (_c_standings: last_standings).</summary>
        public KartStandings? LastStandings;

        public static KartCupDef? CupOf(string id)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:211-214 cup_label: "THUNDER CUP 2/4" ("" = a single race).</summary>
        public string CupLabel() => throw new System.NotImplementedException();

        /// <summary>:868-905 _cup_race_over: points by finishing place, the standings for everyone; the last race
        /// ends the match (its results have the podium).</summary>
        public void CupRaceOver()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:918-928 standings: the cup, the race just run, the next track and a row per racer by points.</summary>
        public KartStandings Standings(GdDict<string, long> gained)
        {
            throw new System.NotImplementedException();
        }

        public static long LastPlace(KartStandingRow row) => throw new System.NotImplementedException();

        /// <summary>:937-942 _title_of: a track's title ("" for no track).</summary>
        public static string TitleOf(string t)
        {
            throw new System.NotImplementedException();
        }

        static readonly Dictionary<string, string> _titles = new Dictionary<string, string>();
    }
}
