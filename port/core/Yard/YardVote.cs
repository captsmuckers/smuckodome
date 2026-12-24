using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Yard
{
    /// <summary>An add-on game's vote row (registry.gd game_rows: [id, NAME, type]) and the META extras the vote reads:
    /// "length" (any case; null = none), "players" (the raw META value: a 2-element [min, max] list counts, anything else
    /// means DEFAULT_PLAYERS) and "quick".</summary>
    public sealed class YardGame
    {
        public string Id = "", Name = "", Type = "";
        public string? Length;
        public IReadOnlyList<int>? Players;
        public bool Quick;
    }

    /// <summary>What the vote needs from the yard: the bodies (game.players_by_peer, in order), the roster (Net.players),
    /// the host, and the calls it makes (announce, Net.log_line, request_mode).</summary>
    public interface IYardRoom
    {
        /// <summary>game.players_by_peer keys, in insertion order (players() counts them).</summary>
        IReadOnlyList<int> Bodies { get; }
        /// <summary>Net.players.has(pid).</summary>
        bool InRoster(int pid);
        /// <summary>Net.players[pid].name.</summary>
        string RosterName(int pid);
        /// <summary>The body's pname ("" = none; a filler bot's name), for pname_of.</summary>
        string BodyName(int pid);
        bool IsHost(int pid);
        void Announce(string text);
        void Log(string line);
        void RequestMode(string id);
    }

    /// <summary>
    /// The yard's vote: scripts/modes/lobby.gd:6-35 (GAMES, TOWER_TYPES, LENGTH, PLAYERS, FILTERS, VOTE_TIME, VOTE_WINDOW),
    /// :660-938 (cast, the names / tags / player ranges of every entry, the pools a filter or a Random vote draws from,
    /// Start now, the tally with its window and countdown, the winner, the host's pick) and :703 PARKED. Engine-free:
    /// the yard (LobbyMode) supplies the bodies and roster through <see cref="IYardRoom"/>, the add-on rows from its
    /// registry, BOTS ON from the bots board, and the session's GLOBAL random (random_pick and _winner call randi()).
    /// Golden: port/golden/yard_vote (tools/port_export/yard_vote.gd).
    /// </summary>
    public sealed class YardVote
    {
        /// <summary>lobby.gd:6-15 GAMES: [mode id, NAME, type].</summary>
        public static readonly string[][] Games =
        {
            new[] { "moving", "MOVING DAY", "Teams" }, new[] { "elevator", "ELEVATOR OF DOOM", "Free-for-all" },
            new[] { "fire", "FIRE WARS", "Teams" }, new[] { "bridge", "DUCT TAPE BRIDGE", "Teams" }, new[] { "hottub", "HOT TUB RALLY", "Teams" },
            new[] { "tug", "TUG OF WAR", "Teams" }, new[] { "siege", "NEIGHBOR SIEGE", "Teams" },
            new[] { "kart", "SMUCKODOME GRAND PRIX", "Free-for-all" }, new[] { "paintball", "BACKYARD PAINTBALL", "Teams" },
            new[] { "lunch", "LUNCH WARS", "Teams" },
            new[] { "towers", "RAT RACE", "Free-for-all / Teams" },
        };
        /// <summary>lobby.gd:17 TOWER_TYPES: [vote id, mode id, label].</summary>
        public static readonly string[][] TowerTypes = { new[] { "towers:ltw", "ltw", "FREE-FOR-ALL" }, new[] { "towers:tltw", "tltw", "TEAMS" } };
        /// <summary>lobby.gd:20-22 LENGTH.</summary>
        public static readonly GdDict<string, string> LengthTable = new GdDict<string, string>
        {
            ["lunch"] = "LONG", ["towers"] = "LONG", ["ltw"] = "LONG", ["tltw"] = "LONG",
            ["moving"] = "MEDIUM", ["elevator"] = "MEDIUM", ["fire"] = "MEDIUM", ["bridge"] = "MEDIUM", ["hottub"] = "MEDIUM", ["tug"] = "MEDIUM",
            ["siege"] = "MEDIUM", ["kart"] = "MEDIUM", ["paintball"] = "MEDIUM",
        };
        /// <summary>lobby.gd:25-26 PLAYERS.</summary>
        public static readonly GdDict<string, int[]> PlayersTable = new GdDict<string, int[]>
        {
            ["lunch"] = new[] { 1, 12 }, ["towers"] = new[] { 1, 16 }, ["ltw"] = new[] { 1, 16 }, ["tltw"] = new[] { 2, 16 },
            ["paintball"] = new[] { 1, 16 }, ["kart"] = new[] { 1, 16 },
            ["moving"] = new[] { 2, 16 }, ["elevator"] = new[] { 2, 16 }, ["fire"] = new[] { 2, 16 }, ["bridge"] = new[] { 2, 16 },
            ["tug"] = new[] { 2, 16 }, ["siege"] = new[] { 2, 16 },
        };
        /// <summary>lobby.gd:27 DEFAULT_PLAYERS.</summary>
        public static readonly int[] DefaultPlayers = { 2, 12 };
        /// <summary>lobby.gd:29 QUICK (empty).</summary>
        public static readonly string[] QuickIds = Array.Empty<string>();
        /// <summary>lobby.gd:31-32 FILTERS: [id, label].</summary>
        public static readonly string[][] Filters =
        {
            new[] { "all", "All" }, new[] { "quick", "Quick" }, new[] { "Teams", "Teams" }, new[] { "Free-for-all", "Free-for-all" },
            new[] { "Co-op", "Co-op" }, new[] { "Crews", "Crews" }, new[] { "1 vs All", "1 vs All" },
        };
        public const double VoteTime = 5.0;      // lobby.gd:33
        public const double VoteWindow = 20.0;   // lobby.gd:35
        /// <summary>lobby.gd:703 PARKED.</summary>
        public static readonly string[] Parked = { "hottub", "hose_down", "poker", "blackjack", "ready_or_not", "duck_duck_goose", "moving", "yard_sale" };   // (yard_sale, PAWN SHOP: shelved by the owner 2026-12-23)
        /// <summary>The games that are finished: only these are on the board and can be the random pick (the owner, 2026-12-23: "if the games aren't finished they shouldn't
        /// be available"). Finished: its new look is done, it works for the host and for whoever joins, no known fault that matters, and somebody has looked at it as both.
        /// A game comes onto this list in the commit that brings its finished work. Not on it: still being worked on, or tabled.</summary>
        public static readonly string[] Ready =
        {
            "kart", "ltw", "tltw", "cookout_line", "siege", "driveway_avalanche", "prop_hunt", "driveway_hockey", "bumper", "floor_is_lava",
        };
        /// <summary>Tabled by the owner on 2026-12-23: no card on the board, never the random pick, and no work on them. Take one out and it's back. (Apart from
        /// <see cref="Parked"/>, because the recorded Godot votes play with some of these.) The robot fight has full-screen flashes.</summary>
        public static readonly string[] Tabled = { "sentai", "critter_court", "grandmas_nap", "bucket_brigade", "tug", "big_rick" };

        /// <summary>lobby.gd:42 static var last_played: survives the yard being rebuilt.</summary>
        public static string LastPlayed = "";

        readonly IYardRoom _room;
        readonly GodotGlobalRandom _rng;
        /// <summary>The add-on games (Registry.game_rows + META).</summary>
        public IReadOnlyList<YardGame> AddOns;
        /// <summary>Bots.on(): the yard's BOTS box.</summary>
        public bool BotsOn;
        /// <summary>Port-only: which mode ids this build can load (null = all, as Godot). A Unity build that hasn't
        /// ported a built-in game yet (kart, lunch, towers...) leaves it out of the list, the pools and random picks.</summary>
        public Func<string, bool>? Installed;

        /// <summary>lobby.gd:660 votes: peer -> vote id ("random" = surprise me).</summary>
        public readonly GdDict<int, string> Votes = new GdDict<int, string>();
        public double Countdown = -1.0;
        public double Window = -1.0;
        public int Voted, Total;
        public bool Forced;
        public int ForcedBy;
        public string LeaderId = "";
        public bool LeaderRandom;
        /// <summary>What the last closed vote picked and how (the vote labs' LAB line: picked, random, type, voted, total,
        /// forced, window_left); null until a vote closes.</summary>
        public GdDict<string, object?>? LastHow;

        public YardVote(IYardRoom room, GodotGlobalRandom rng, IReadOnlyList<YardGame>? addOns = null)
        {
            _room = room;
            _rng = rng;
            AddOns = addOns ?? Array.Empty<YardGame>();
        }

        /// <summary>lobby.gd:711-712 filter_of: "random" -> "all", "random:Teams" -> "Teams".</summary>
        public static string FilterOf(string randomId) => randomId.Contains(":") ? randomId.Split(':')[1] : "all";

        /// <summary>lobby.gd:716-720 random_name: "RANDOM GAME", "RANDOM TEAMS GAME"...</summary>
        public static string RandomName(string id)
        {
            string f = FilterOf(id);
            if (f == "" || f == "all")
                return "RANDOM GAME";
            return "RANDOM " + f.ToUpperInvariant() + " GAME";
        }

        /// <summary>lobby.gd:766-767 entry_of: "towers:ltw" -> "towers".</summary>
        public static string EntryOf(string id) => id.StartsWith("towers:", StringComparison.Ordinal) ? "towers" : id;

        /// <summary>lobby.gd:706-707 all_games: GAMES + the add-on rows, minus PARKED, as [id, NAME, type].</summary>
        public List<string[]> AllGames()
        {
            var o = new List<string[]>();
            foreach (var g in Games)
                if (Array.IndexOf(Parked, g[0]) < 0 && (Installed == null || Installed(g[0])))
                    o.Add(new[] { g[0], g[1], g[2] });
            foreach (var g in AddOns)
                if (Array.IndexOf(Parked, g.Id) < 0 && (Installed == null || Installed(g.Id)))
                    o.Add(new[] { g.Id, g.Name, g.Type });
            return o;
        }

        YardGame? Meta(string id)
        {
            foreach (var g in AddOns)
                if (g.Id == id)
                    return g;
            return null;
        }

        int PlayerCount => _room.Bodies.Count;

        /// <summary>mode.gd:283-287 pname_of.</summary>
        string PName(int pid)
        {
            if (_room.InRoster(pid))
                return _room.RosterName(pid);
            string b = _room.BodyName(pid);
            return b != "" ? b : "someone";
        }

        /// <summary>lobby.gd:689-696 _name_of.</summary>
        public string NameOf(string id)
        {
            foreach (var t in TowerTypes)
                if (t[0] == id || t[1] == id)
                    return t[1] == "tltw" ? "TEAM RAT RACE" : "RAT RACE";
            foreach (var g in AllGames())
                if (g[0] == id)
                    return g[1];
            return RandomName(id);
        }

        /// <summary>lobby.gd:723-724 is_quick.</summary>
        public bool IsQuick(string id) => Array.IndexOf(QuickIds, id) >= 0 || (Meta(id)?.Quick ?? false);

        /// <summary>lobby.gd:728-735 length_of: "QUICK", "MEDIUM" or "LONG" (an add-on's own META length, upper-cased).</summary>
        public string LengthOf(string id)
        {
            id = EntryOf(id);
            if (LengthTable.TryGetValue(id, out var l))
                return l;
            var m = Meta(id);
            if (m?.Length != null)
                return m.Length.ToUpperInvariant();
            return IsQuick(id) ? "QUICK" : "MEDIUM";
        }

        /// <summary>lobby.gd:739-745 players_of: [min, max].</summary>
        public int[] PlayersOf(string id)
        {
            id = EntryOf(id);
            if (PlayersTable.TryGetValue(id, out var r))
                return r;
            var p = Meta(id)?.Players;
            return p != null && p.Count == 2 ? new[] { p[0], p[1] } : DefaultPlayers;
        }

        /// <summary>lobby.gd:750-752 fits (bots.gd vote_ok).</summary>
        public bool Fits(string id, int n)
        {
            var r = PlayersOf(id);
            return (n >= r[0] || BotsOn) && n <= r[1];
        }

        /// <summary>lobby.gd:756-762 range_note: "NEEDS 3+" / "MAX 12" / "".</summary>
        public string RangeNote(string id, int n)
        {
            var r = PlayersOf(id);
            if (n < r[0] && !BotsOn)
                return "NEEDS " + r[0] + "+";
            if (n > r[1])
                return "MAX " + r[1];
            return "";
        }

        /// <summary>lobby.gd:771-772 default_tower_vote.</summary>
        public string DefaultTowerVote() => PlayerCount >= 4 ? "towers:tltw" : "towers:ltw";

        /// <summary>lobby.gd:777-787 mode_for: TOWER WARS -> the type most of its voters picked.</summary>
        public string ModeFor(string entry)
        {
            if (entry != "towers")
                return entry;
            int ltw = 0, tltw = 0;
            foreach (var kv in Votes)
            {
                if (kv.Value == TowerTypes[0][0])
                    ltw++;
                if (kv.Value == TowerTypes[1][0])
                    tltw++;
            }
            if (ltw == tltw)
                return DefaultTowerVote().Split(':')[1];
            return ltw > tltw ? "ltw" : "tltw";
        }

        /// <summary>lobby.gd:793-803 pool.</summary>
        public List<string> Pool(string filter, int n = -1, bool forRandom = false)
        {
            var o = new List<string>();
            foreach (var g in AllGames())
            {
                if (n >= 0 && !Fits(g[0], n))
                    continue;
                if (filter == "" || filter == "all")
                {
                    if (!forRandom || LengthOf(g[0]) != "LONG")
                        o.Add(g[0]);
                }
                else if ((filter == "quick" && IsQuick(g[0])) || g[2] == filter || (g[0] == "towers" && (filter == "Teams" || filter == "Free-for-all")))
                    o.Add(g[0]);
            }
            return o;
        }

        /// <summary>lobby.gd:807-815 random_pick (one randi() whenever the list isn't empty).</summary>
        public string RandomPick(string filter, int n = -1)
        {
            var ids = Pool(filter, n, true);
            if (ids.Count == 0)
                ids = Pool(filter, -1, true);
            if (ids.Count == 0)
                ids = Pool(filter);
            if (ids.Count > 1)
                ids.Remove(LastPlayed);
            return ids.Count > 0 ? ids[(int)(_rng.Randi() % (uint)ids.Count)] : Games[0][0];
        }

        /// <summary>lobby.gd:670-686 cast.</summary>
        public void Cast(int pid, string id)
        {
            if (id == "towers")
                id = DefaultTowerVote();
            bool random = id.StartsWith("random", StringComparison.Ordinal);
            bool ok = random && Pool(FilterOf(id)).Count > 0;
            foreach (var g in AllGames())
                if (g[0] == id)
                    ok = true;
            foreach (var t in TowerTypes)
                if (t[0] == id)
                    ok = true;
            if (ok && !random && !Fits(EntryOf(id), PlayerCount) && !_room.IsHost(pid))
                ok = false;   // out of its player range: only the host may pick it (testing)
            if (ok && _room.InRoster(pid))
            {
                Votes[pid] = id;
                _room.Announce(PName(pid) + " votes " + NameOf(id));
            }
            else if (_room.InRoster(pid))
                _room.Log("Vote from " + PName(pid) + " refused: " + id);
        }

        /// <summary>lobby.gd:825-840 start_now_by.</summary>
        public void StartNowBy(int pid, string pick = "")
        {
            if (pid == 0)
                pid = 1;
            if (!_room.IsHost(pid))
                return;
            if (Forced && (pick == "" || (Votes.TryGetValue(pid, out var mine) && EntryOf(mine) == pick)))
                return;
            if (pick != "")
                Cast(pid, pick);   // the tile the host has selected (their vote may not have reached us, or was refused)
            Forced = true;
            ForcedBy = pid;
            if (Countdown >= 0.0 && Votes.ContainsKey(pid))
            {
                LeaderId = HostPick();
                Countdown = Math.Min(Countdown, VoteTime);
            }
            _room.Announce(PName(pid) + " is starting the next game");
        }

        /// <summary>lobby.gd:849-890 _tally.</summary>
        public void Tally(double dt)
        {
            var bodies = _room.Bodies;
            foreach (int pid in Votes.Keys())
                if (!Contains(bodies, pid))
                    Votes.Remove(pid);
            Total = PlayerCount;
            Voted = Votes.Count;
            if (Votes.Count == 0)
                Window = -1.0;
            else if (Window < 0.0)
            {
                Window = VoteWindow;
                if (Voted < Total)
                    _room.Announce("Voting closes in " + (long)VoteWindow + " s");
            }
            else
                Window = Math.Max(Window - dt, 0.0);
            bool closing = Total > 0 && (Voted >= Total || Window == 0.0 || Forced);
            if (!closing)
            {
                Countdown = -1.0;
                LeaderId = "";
                LeaderRandom = false;
                return;
            }
            if (Countdown < 0)
            {
                Countdown = VoteTime;
                LeaderId = Forced && Votes.ContainsKey(ForcedBy) ? HostPick() : Winner();
            }
            Countdown -= dt;
            if (Countdown > 0)
                return;
            Countdown = -1.0;
            string pick = LeaderId;
            LastHow = new GdDict<string, object?>
            {
                ["picked"] = pick, ["random"] = LeaderRandom, ["type"] = TypeOf(pick),
                ["voted"] = (long)Voted, ["total"] = (long)Total, ["forced"] = Forced, ["window_left"] = GdMath.Snapped(Window, 0.1),
            };
            Votes.Clear();
            Forced = false;
            ForcedBy = 0;
            Window = -1.0;
            LastPlayed = pick == "ltw" || pick == "tltw" ? "towers" : pick;
            _room.RequestMode(pick);
        }

        static bool Contains(IReadOnlyList<int> l, int x)
        {
            for (int i = 0; i < l.Count; i++)
                if (l[i] == x)
                    return true;
            return false;
        }

        /// <summary>lobby.gd:892-900 type_of.</summary>
        public string TypeOf(string id)
        {
            if (id == "ltw")
                return "Free-for-all";
            if (id == "tltw")
                return "Teams";
            foreach (var g in AllGames())
                if (g[0] == id)
                    return g[2];
            return "";
        }

        /// <summary>lobby.gd:905-924 _winner: most votes; ties at random (always one randi()); a winning Random rolls.</summary>
        public string Winner()
        {
            var counts = new GdDict<string, long>();
            foreach (var kv in Votes)
            {
                string e = EntryOf(kv.Value);
                counts[e] = counts.Get(e, 0) + 1;
            }
            if (counts.Count == 0)
                counts["random"] = 1;   // the host started it before anyone voted
            long best = 0;
            var tied = new List<string>();
            foreach (var kv in counts)
            {
                if (kv.Value > best)
                {
                    best = kv.Value;
                    tied.Clear();
                    tied.Add(kv.Key);
                }
                else if (kv.Value == best)
                    tied.Add(kv.Key);
            }
            string win = tied.Count > 0 ? tied[(int)(_rng.Randi() % (uint)tied.Count)] : Games[0][0];
            LeaderRandom = win.StartsWith("random", StringComparison.Ordinal);
            if (LeaderRandom)
                win = RandomPick(FilterOf(win), PlayerCount);
            return ModeFor(win);
        }

        /// <summary>lobby.gd:932-938 _host_pick: the host's own vote (random picks still roll).</summary>
        public string HostPick()
        {
            string win = EntryOf(Votes[ForcedBy]);
            LeaderRandom = win.StartsWith("random", StringComparison.Ordinal);
            if (LeaderRandom)
                win = RandomPick(FilterOf(win), PlayerCount);
            return ModeFor(win);
        }
    }
}
