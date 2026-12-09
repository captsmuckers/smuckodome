using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Settings
{
    /// <summary>
    /// The map-vote catalogue as data: map_vote.gd:49-64 _base() and the kart single tracks of :68-74, with the
    /// values Godot computes from scripts/modes/paintball/maps.gd (names, range_of) and kart_race.gd (CUPS, TRACK_IDS,
    /// _title_of). Filled from golden/settings/maps.json; complete (not a port task).
    /// </summary>
    public static class MapCatalog
    {
        static MapCard Pb(string id, string name, long lo, long hi) => new MapCard
        {
            Id = id, Name = name, Pic = "res://ui/levels/paintball_" + id + ".png", Lo = lo, Hi = hi,
            ClipMode = "paintball", ClipLevels = new[] { id },
        };

        static MapCard Cup(string id, string name, string[] tracks, string[] titles) => new MapCard
        {
            Id = id, Name = name, Pic = "res://ui/levels/kart_" + id + ".png", Lo = 1, Hi = 16,
            ClipMode = "kart", ClipLevels = tracks, Tracks = titles,
        };

        /// <summary>map_vote.gd:55-58 (Maps.ORDER, Maps.make(id).name, Maps.range_of(id)).</summary>
        public static readonly IReadOnlyList<MapCard> Paintball = new[]
        {
            Pb("backyard", "THE BACKYARD", 1, 12),
            Pb("culdesac", "CUL-DE-SAC SHOWDOWN", 1, 10),
            Pb("park", "PINECONE PARK", 6, 16),
            Pb("site", "HALF-BUILT HOUSE", 1, 12),
            Pb("mall", "MALL PARKING LOT", 6, 16),
        };

        /// <summary>map_vote.gd:59-62 (KartRace.CUPS).</summary>
        public static readonly IReadOnlyList<MapCard> KartCups = new[]
        {
            Cup("cup_picnic", "PICNIC CUP", new[] { "court", "beach", "jungle", "factory" },
                new[] { "MAPLE COURT", "SUNNY BOARDWALK", "JUNGLE RUINS", "GIZMO WORKS" }),
            Cup("cup_thunder", "THUNDER CUP", new[] { "park", "harbour", "snow", "neon" },
                new[] { "PINECONE PARK", "PIRATE COVE", "FROSTBITE PASS", "NEON CITY" }),
            Cup("cup_inferno", "INFERNO CUP", new[] { "alley", "haunted", "volcano", "space" },
                new[] { "BACK ALLEY 500", "GHOUL MANOR", "MOUNT KABOOM", "STAR STATION" }),
        };

        /// <summary>kart_race.gd TRACK_IDS with KartRace._title_of(id), in order (map_vote.gd:71-73).</summary>
        public static readonly IReadOnlyList<(string Id, string Title)> KartTracks = new[]
        {
            ("court", "MAPLE COURT"), ("beach", "SUNNY BOARDWALK"), ("jungle", "JUNGLE RUINS"), ("factory", "GIZMO WORKS"),
            ("park", "PINECONE PARK"), ("harbour", "PIRATE COVE"), ("snow", "FROSTBITE PASS"), ("neon", "NEON CITY"),
            ("alley", "BACK ALLEY 500"), ("haunted", "GHOUL MANOR"), ("volcano", "MOUNT KABOOM"), ("space", "STAR STATION"),
        };

        /// <summary>map_vote.gd:49-64 _base(mode_id): the cards without the head-count check (Ok = false); empty for
        /// other modes.</summary>
        public static IReadOnlyList<MapCard> Base(string modeId)
        {
            switch (modeId)
            {
                case "paintball": return Paintball;
                case "kart": return KartCups;
                default: return Array.Empty<MapCard>();
            }
        }
    }

    /// <summary>
    /// scripts/map_vote.gd: the pre-game MAP VOTE (server side). The static helpers read <see cref="MapCatalog"/>.
    /// default_for / set_default / defaults (:92-107) live in <see cref="SettingsSchema.MapDefault"/> /
    /// <see cref="SettingsSchema.SetMapDefault"/>.
    /// </summary>
    public sealed class MapVote : IMapVote
    {
        /// <summary>:23.</summary>
        public const string Random = "random";
        /// <summary>:24.</summary>
        public static readonly string[] Modes = { "paintball", "kart" };

        /// <summary>The global generator winner() draws from (pool.pick_random(), :214).</summary>
        public MapVote(GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>:26 peer -&gt; map id or RANDOM.</summary>
        public GdDict<int, string> Votes { get; } = new GdDict<int, string>();
        /// <summary>:27 the host's lock ("" = the vote decides).</summary>
        public string Lock { get; set; } = "";
        /// <summary>:28 this pre-game's cards.</summary>
        public List<MapCard> Choices { get; private set; } = new List<MapCard>();
        /// <summary>:29 what RANDOM rolled.</summary>
        public string Rolled { get; private set; } = "";
        /// <summary>:110.</summary>
        public string Mode { get; private set; } = "";
        /// <summary>:111 the head count the cards were greyed for.</summary>
        public int NFit { get; private set; }

        /// <summary>:33-42 choices_for: copies of the base cards with Ok set; if none is Ok, all are.</summary>
        public static List<MapCard> ChoicesFor(string modeId, int players) => throw new NotImplementedException();
        /// <summary>:68-74 default_choices: choices_for(mode, 0) plus (kart) every single track (Lo 1, Hi 16, Ok, Single,
        /// clip ["kart", [id]], pic res://ui/levels/kart_&lt;id&gt;.png).</summary>
        public static List<MapCard> DefaultChoices(string modeId) => throw new NotImplementedException();
        /// <summary>:78-82 default_ok.</summary>
        public static bool DefaultOk(string modeId, string id, int players = 0) => throw new NotImplementedException();
        /// <summary>:85-86 has_maps.</summary>
        public static bool HasMaps(string modeId) => throw new NotImplementedException();

        /// <summary>:114-120 begin.</summary>
        public void Begin(string modeId, int players) => throw new NotImplementedException();
        /// <summary>:125-134 refit.</summary>
        public void Refit(int players) => throw new NotImplementedException();
        /// <summary>:137-138 active.</summary>
        public bool Active() => throw new NotImplementedException();
        /// <summary>:141-147 _ok.</summary>
        public bool Ok(string id) => throw new NotImplementedException();
        /// <summary>:151-157 steps: the Ok card ids, then RANDOM.</summary>
        public List<string> Steps() => throw new NotImplementedException();
        /// <summary>:161-179 ask: "map:&lt;id&gt;", "map_step:+1" / "map_step:-1", "map_lock" (host).</summary>
        public void Ask(int pid, string what, bool host, string current) => throw new NotImplementedException();
        /// <summary>IMapVote: ask with current "" (returns "").</summary>
        public string Ask(int pid, string what, bool editor) => throw new NotImplementedException();
        /// <summary>:182-187 tally: map id -&gt; votes among `voters` (in Votes order).</summary>
        public GdDict<string, long> Tally(IReadOnlyList<int> voters) => throw new NotImplementedException();
        /// <summary>:191-205 leader.</summary>
        public string Leader(IReadOnlyList<int> voters, string current) => throw new NotImplementedException();
        /// <summary>:209-216 winner (RANDOM: one pick_random among the Ok maps; sets Rolled).</summary>
        public string Winner(IReadOnlyList<int> voters, string current) => throw new NotImplementedException();
        /// <summary>:220-225 hud.</summary>
        public MapVoteHud Hud(IReadOnlyList<int> voters, string current) => throw new NotImplementedException();
        /// <summary>IMapVote: Lock != "".</summary>
        public bool Locked => throw new NotImplementedException();
        /// <summary>IMapVote: Votes[pid] = id.</summary>
        public void SetVote(int pid, string id) => throw new NotImplementedException();
        /// <summary>IMapVote: Lock = "".</summary>
        public void ClearLock() => throw new NotImplementedException();
    }

    /// <summary>map_vote.gd:225 the HUD's "maps" entry {"c", "v", "lock", "cur", "lead", "n"}.</summary>
    public sealed class MapVoteHud
    {
        public List<MapCard> C = new List<MapCard>();
        /// <summary>votes of the voters only (Votes order).</summary>
        public GdDict<int, string> V = new GdDict<int, string>();
        public string Lock = "";
        public string Cur = "";
        public string Lead = "";
        public GdDict<string, long> N = new GdDict<string, long>();
    }
}
