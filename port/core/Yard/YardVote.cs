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
            new[] { "kart", "CUL-DE-SAC CUP", "Free-for-all" }, new[] { "paintball", "BACKYARD PAINTBALL", "Teams" },
            new[] { "lunch", "LUNCH WARS", "Teams" },
            new[] { "towers", "TOWER WARS", "Free-for-all / Teams" },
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
        public static readonly string[] Parked = { "hottub", "hose_down", "poker", "blackjack", "ready_or_not", "duck_duck_goose", "moving" };

        /// <summary>lobby.gd:42 static var last_played: survives the yard being rebuilt.</summary>
        public static string LastPlayed = "";

        readonly IYardRoom _room;
        readonly GodotGlobalRandom _rng;
        /// <summary>The add-on games (Registry.game_rows + META).</summary>
        public IReadOnlyList<YardGame> AddOns;
        /// <summary>Bots.on(): the yard's BOTS box.</summary>
        public bool BotsOn;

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
        public static string FilterOf(string randomId) => throw new NotImplementedException();

        /// <summary>lobby.gd:716-720 random_name: "RANDOM GAME", "RANDOM TEAMS GAME"...</summary>
        public static string RandomName(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:766-767 entry_of: "towers:ltw" -> "towers".</summary>
        public static string EntryOf(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:706-707 all_games: GAMES + the add-on rows, minus PARKED, as [id, NAME, type].</summary>
        public List<string[]> AllGames() => throw new NotImplementedException();

        /// <summary>lobby.gd:689-696 _name_of.</summary>
        public string NameOf(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:723-724 is_quick.</summary>
        public bool IsQuick(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:728-735 length_of: "QUICK", "MEDIUM" or "LONG" (an add-on's own META length, upper-cased).</summary>
        public string LengthOf(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:739-745 players_of: [min, max].</summary>
        public int[] PlayersOf(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:750-752 fits (bots.gd vote_ok).</summary>
        public bool Fits(string id, int n) => throw new NotImplementedException();

        /// <summary>lobby.gd:756-762 range_note: "NEEDS 3+" / "MAX 12" / "".</summary>
        public string RangeNote(string id, int n) => throw new NotImplementedException();

        /// <summary>lobby.gd:771-772 default_tower_vote.</summary>
        public string DefaultTowerVote() => throw new NotImplementedException();

        /// <summary>lobby.gd:777-787 mode_for: TOWER WARS -> the type most of its voters picked.</summary>
        public string ModeFor(string entry) => throw new NotImplementedException();

        /// <summary>lobby.gd:793-803 pool.</summary>
        public List<string> Pool(string filter, int n = -1, bool forRandom = false) => throw new NotImplementedException();

        /// <summary>lobby.gd:807-815 random_pick (one randi() whenever the list isn't empty).</summary>
        public string RandomPick(string filter, int n = -1) => throw new NotImplementedException();

        /// <summary>lobby.gd:670-686 cast.</summary>
        public void Cast(int pid, string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:825-840 start_now_by.</summary>
        public void StartNowBy(int pid, string pick = "") => throw new NotImplementedException();

        /// <summary>lobby.gd:849-890 _tally.</summary>
        public void Tally(double dt) => throw new NotImplementedException();

        /// <summary>lobby.gd:892-900 type_of.</summary>
        public string TypeOf(string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:905-924 _winner.</summary>
        public string Winner() => throw new NotImplementedException();

        /// <summary>lobby.gd:932-938 _host_pick.</summary>
        public string HostPick() => throw new NotImplementedException();
    }
}
