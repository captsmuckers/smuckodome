using System;
using System.Collections.Generic;
using System.Linq;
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
            Cup("cup_picnic", "ROOKIE CUP", new[] { "court", "beach", "jungle", "factory" },
                new[] { "SMUCKODOME SPEEDWAY", "SUNNY BOARDWALK", "JUNGLE RUINS", "BOOM & SONS" }),
            Cup("cup_thunder", "THUNDER CUP", new[] { "park", "harbour", "snow", "neon" },
                new[] { "STAMPEDE VALLEY", "PIRATE COVE", "FROSTBITE PASS", "NEON CITY" }),
            Cup("cup_inferno", "INFERNO CUP", new[] { "alley", "haunted", "volcano", "space" },
                new[] { "GRIDLOCK", "GHOUL MANOR", "MOUNT KABOOM", "STAR STATION" }),
        };

        /// <summary>kart_race.gd TRACK_IDS with KartRace._title_of(id), in order (map_vote.gd:71-73).</summary>
        public static readonly IReadOnlyList<(string Id, string Title)> KartTracks = new[]
        {
            ("court", "SMUCKODOME SPEEDWAY"), ("beach", "SUNNY BOARDWALK"), ("jungle", "JUNGLE RUINS"), ("factory", "BOOM & SONS"),
            ("park", "STAMPEDE VALLEY"), ("harbour", "PIRATE COVE"), ("snow", "FROSTBITE PASS"), ("neon", "NEON CITY"),
            ("alley", "GRIDLOCK"), ("haunted", "GHOUL MANOR"), ("volcano", "MOUNT KABOOM"), ("space", "STAR STATION"),
        };

        /// <summary>A cup's card without the hidden tracks (KartRace.Hidden).</summary>
        static MapCard Shown(MapCard c)
        {
            if (SmuckoDome.Core.Kart.KartRace.Hidden.Length == 0)
                return c;
            var keep = Enumerable.Range(0, c.ClipLevels.Count).Where(i => !SmuckoDome.Core.Kart.KartRace.IsHidden(c.ClipLevels[i])).ToArray();
            return c with { ClipLevels = keep.Select(i => c.ClipLevels[i]).ToArray(), Tracks = keep.Select(i => c.Tracks[i]).ToArray() };
        }

        /// <summary>map_vote.gd:49-64 _base(mode_id): the cards without the head-count check (Ok = false); empty for
        /// other modes.</summary>
        public static IReadOnlyList<MapCard> Base(string modeId)
        {
            switch (modeId)
            {
                case "paintball": return Paintball;
                case "kart": return KartCups.Select(Shown).ToArray();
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

        readonly GodotGlobalRandom _g;

        /// <summary>The global generator winner() draws from (pool.pick_random(), :214).</summary>
        public MapVote(GodotGlobalRandom g)
        {
            _g = g;
        }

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
        public static List<MapCard> ChoicesFor(string modeId, int players)
        {
            var outList = new List<MapCard>();
            foreach (var c in MapCatalog.Base(modeId))
                outList.Add(c with { Ok = players <= 0 || (players >= c.Lo && players <= c.Hi) });
            if (outList.Count > 0 && !AnyOk(outList))
                for (int i = 0; i < outList.Count; i++)
                    outList[i] = outList[i] with { Ok = true };   // nothing suits: every map is open
            return outList;
        }

        /// <summary>:68-74 default_choices: choices_for(mode, 0) plus (kart) every single track (Lo 1, Hi 16, Ok, Single,
        /// clip ["kart", [id]], pic res://ui/levels/kart_&lt;id&gt;.png).</summary>
        public static List<MapCard> DefaultChoices(string modeId)
        {
            var outList = ChoicesFor(modeId, 0);
            if (modeId == "kart")
            {
                foreach (var (id, title) in MapCatalog.KartTracks)
                {
                    if (SmuckoDome.Core.Kart.KartRace.IsHidden(id))
                        continue;
                    outList.Add(new MapCard
                    {
                        Id = id, Name = title, Pic = "res://ui/levels/kart_" + id + ".png",
                        Lo = 1, Hi = 16, Ok = true, Single = true,
                        ClipMode = "kart", ClipLevels = new[] { id },
                    });
                }
            }
            return outList;
        }

        /// <summary>:78-82 default_ok.</summary>
        public static bool DefaultOk(string modeId, string id, int players = 0)
        {
            foreach (var c in DefaultChoices(modeId))
            {
                if (c.Id == id)
                    return players <= 0 || (players >= c.Lo && players <= c.Hi) || !AnyOk(ChoicesFor(modeId, players));
            }
            return false;
        }

        /// <summary>:85-86 has_maps.</summary>
        public static bool HasMaps(string modeId) => ChoicesFor(modeId, 0).Count > 0;

        static bool AnyOk(List<MapCard> cards)
        {
            foreach (var c in cards)
                if (c.Ok)
                    return true;
            return false;
        }

        /// <summary>:114-120 begin.</summary>
        public void Begin(string modeId, int players)
        {
            Votes.Clear();
            Lock = "";
            Rolled = "";
            Mode = modeId;
            NFit = players;
            Choices = ChoicesFor(modeId, players);
        }

        /// <summary>:125-134 refit.</summary>
        public void Refit(int players)
        {
            if (!Active() || players == NFit)
                return;
            NFit = players;
            Choices = ChoicesFor(Mode, players);
            foreach (int pid in Votes.Keys())   // Keys() is a copy: safe to erase while looping
                if (!Ok(Votes[pid]))
                    Votes.Remove(pid);
            if (Lock != "" && !Ok(Lock))
                Lock = "";
        }

        /// <summary>:137-138 active.</summary>
        public bool Active() => Choices.Count > 0;

        /// <summary>:141-147 _ok.</summary>
        public bool Ok(string id)
        {
            if (id == Random)
                return true;
            foreach (var c in Choices)
                if (c.Id == id)
                    return c.Ok;
            return false;
        }

        /// <summary>:151-157 steps: the Ok card ids, then RANDOM.</summary>
        public List<string> Steps()
        {
            var s = new List<string>();
            foreach (var c in Choices)
                if (c.Ok)
                    s.Add(c.Id);
            s.Add(Random);
            return s;
        }

        /// <summary>:161-179 ask: "map:&lt;id&gt;", "map_step:+1" / "map_step:-1", "map_lock" (host).</summary>
        public void Ask(int pid, string what, bool host, string current)
        {
            if (!Active())
                return;
            if (what.StartsWith("map:", StringComparison.Ordinal))
            {
                string id = what.Substring(4);
                if (Ok(id))
                    Votes[pid] = id;
            }
            else if (what.StartsWith("map_step:", StringComparison.Ordinal))
            {
                var s = Steps();
                string from = Votes.Get(pid, current);
                int i = s.IndexOf(from);
                int d = int.Parse(what.Substring(9));
                if (i < 0)
                    i = d > 0 ? 0 : s.Count - 1;
                else
                    i = (int)GdMath.PosMod(i + d, s.Count);
                Votes[pid] = s[i];
            }
            else if (what == "map_lock" && host)
            {
                Lock = Lock != "" ? "" : Votes.Get(pid, current);
            }
        }

        /// <summary>IMapVote: ask with current "" (returns "").</summary>
        public string Ask(int pid, string what, bool editor)
        {
            Ask(pid, what, editor, "");
            return "";
        }

        /// <summary>:182-187 tally: map id -&gt; votes among `voters` (in Votes order).</summary>
        public GdDict<string, long> Tally(IReadOnlyList<int> voters)
        {
            var n = new GdDict<string, long>();
            foreach (var kv in Votes)
                if (voters.Contains(kv.Key))
                    n[kv.Value] = n.Get(kv.Value, 0) + 1;
            return n;
        }

        /// <summary>:191-205 leader.</summary>
        public string Leader(IReadOnlyList<int> voters, string current)
        {
            if (Lock != "")
                return Lock;
            var n = Tally(voters);
            if (n.Count == 0)
                return current;
            long best = -1;
            foreach (var kv in n)
                best = Math.Max(best, kv.Value);
            if (n.Get(current, 0) == best)
                return current;
            foreach (var s in Steps())
                if (n.Get(s, 0) == best)
                    return s;
            return current;
        }

        /// <summary>:209-216 winner (RANDOM: one pick_random among the Ok maps; sets Rolled).</summary>
        public string Winner(IReadOnlyList<int> voters, string current)
        {
            string w = Leader(voters, current);
            if (w == Random)
            {
                var pool = Steps();
                pool.Remove(Random);
                w = pool.Count > 0 ? _g.PickRandom(pool) : current;   // one draw, only when the pool is not empty
                Rolled = w;
            }
            return w;
        }

        /// <summary>:220-225 hud.</summary>
        public MapVoteHud Hud(IReadOnlyList<int> voters, string current)
        {
            var mine = new GdDict<int, string>();
            foreach (var kv in Votes)
                if (voters.Contains(kv.Key))
                    mine[kv.Key] = kv.Value;
            return new MapVoteHud
            {
                C = Choices,
                V = mine,
                Lock = Lock,
                Cur = current,
                Lead = Leader(voters, current),
                N = Tally(voters),
            };
        }

        /// <summary>IMapVote: Lock != "".</summary>
        public bool Locked => Lock != "";

        /// <summary>IMapVote: Votes[pid] = id.</summary>
        public void SetVote(int pid, string id) => Votes[pid] = id;

        /// <summary>IMapVote: Lock = "".</summary>
        public void ClearLock() => Lock = "";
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
