using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes
{
    /// <summary>Award kinds (mode.gd:353 "win" 3 pts, "fame" 1, "shame" 0; wallet.gd:12-15 "pay:N" pays N, no title).</summary>
    public static class AwardKind
    {
        public const string Win = "win";
        public const string Fame = "fame";
        public const string Shame = "shame";
        /// <summary>"pay:N" (mode.gd:453, 477).</summary>
        public static string Pay(long n) => "pay:" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>N for a "pay:N" kind, else -1 (wallet.gd:118: maxi(0, int(k.substr(4)))).</summary>
        public static long PayOf(string kind) => throw new NotImplementedException();
    }

    /// <summary>One row of <c>mode.awarded</c>: GDScript <c>[peer, title, kind]</c> (mode.gd:354, 383-384).</summary>
    public sealed record Award(int Peer, string Title, string Kind);

    /// <summary>
    /// Who is a person and who is a bot, as mode.gd:338-343 is_bot_id decides it. Implemented by the game layer.
    /// </summary>
    public interface IRosterView
    {
        /// <summary>Net.is_bot(pid): a --bot test client (net.gd:419).</summary>
        bool IsBotClient(int pid);
        /// <summary>Net.players.has(pid): in the roster of connected people.</summary>
        bool InRoster(int pid);
        /// <summary>game.players_by_peer.has(pid): has a body in this match.</summary>
        bool HasBody(int pid);
        /// <summary>Net.lab != "".</summary>
        bool InLab { get; }
        /// <summary>mode.gd:283-287 pname_of: roster name, else the body's name, else "someone".</summary>
        string NameOf(int pid);
    }

    /// <summary>
    /// The engine-free part of scripts/modes/mode.gd: awards, titles, MVP and match pay, ranking lines.
    /// One instance per mode instance (ModeBase owns it). Dictionaries keyed by peer are GdDict because order breaks ties.
    /// </summary>
    public sealed class ModeScoring
    {
        public ModeScoring(IRosterView roster) => throw new NotImplementedException();

        /// <summary>mode.gd:354 <c>awarded</c>.</summary>
        public List<Award> Awarded { get; } = new List<Award>();
        /// <summary>mode.gd:355 <c>award_detail</c>: "peer|Title" -> "12 outs".</summary>
        public GdDict<string, string> AwardDetail { get; } = new GdDict<string, string>();
        /// <summary>mode.gd:34-37: damage_by, credit_by, scores, lives (peer -> value).</summary>
        public GdDict<int, double> DamageBy { get; } = new GdDict<int, double>();
        public GdDict<int, double> CreditBy { get; } = new GdDict<int, double>();
        public GdDict<int, double> Scores { get; } = new GdDict<int, double>();
        public GdDict<int, long> Lives { get; } = new GdDict<int, long>();
        /// <summary>mode.gd:401 play_time: peer -> seconds in play this match.</summary>
        public GdDict<int, double> PlayTime { get; } = new GdDict<int, double>();
        /// <summary>mode.gd:402-403.</summary>
        public bool PaysLength { get; set; } = true;
        public bool PaysMvp { get; set; } = true;

        /// <summary>mode.gd:338-343 is_bot_id.</summary>
        public bool IsBotId(int pid) => throw new NotImplementedException();

        /// <summary>mode.gd:316-325 top_of: best HUMAN in d (strict &gt;, so the earlier entry wins ties), 0 if none;
        /// values of -1 or less never win.</summary>
        public int TopOf(GdDict<int, double> d) => throw new NotImplementedException();

        /// <summary>mode.gd:329-332 bump: d[pid] += n, moving pid to the END of d (who reached a value first wins ties).</summary>
        public static void Bump(GdDict<int, double> d, int pid, double n = 1.0) => throw new NotImplementedException();

        /// <summary>mode.gd:359-380 award: appends "Title: name (value)" for TopOf(d) to lines, notes it, fills AwardDetail.
        /// fmt is a GDScript format string; one % = the name only, two = name and value (a float value prints as int).
        /// Returns the winner's peer or 0. hasPlayer(b): game.players_by_peer.has(b) or Net.players.has(b).</summary>
        public int AwardTop(List<string> lines, GdDict<int, double> d, string fmt, string kind = AwardKind.Fame) => throw new NotImplementedException();

        /// <summary>mode.gd:383-384 note.</summary>
        public void Note(int pid, string title, string kind = AwardKind.Fame) => throw new NotImplementedException();

        /// <summary>mode.gd:388-390 note_all: kind "win" for each.</summary>
        public void NoteAll(IEnumerable<int> pids, string title) => throw new NotImplementedException();

        /// <summary>mode.gd:302-309 blame_lines: "$name: $N in damages" for damage_by &gt;= 1, highest first.</summary>
        public List<string> BlameLines() => throw new NotImplementedException();

        /// <summary>mode.gd:535-541 ranking: "1. Alex  12" lines sorted high to low (GdSort.Custom).</summary>
        public List<string> Ranking(GdDict<int, double> d, string fmt = "%d") => throw new NotImplementedException();

        /// <summary>mode.gd:406-408 count_play_time: every peer with a body gets dt.</summary>
        public void CountPlayTime(IEnumerable<int> peersWithBodies, double dt) => throw new NotImplementedException();

        /// <summary>mode.gd:413-425 mvp_score default: award points (Net.POINTS) + up to 0.5 from the tiebreak share.</summary>
        public double DefaultMvpScore(int pid, GdDict<int, double> tiebreak) => throw new NotImplementedException();

        /// <summary>mode.gd:433-442 match_humans.</summary>
        public List<int> MatchHumans() => throw new NotImplementedException();

        /// <summary>
        /// mode.gd:446-482 match_pay. mvpScore and teamName are the mode's hooks (virtual on ModeBase); teams is mode.teams.
        /// Length pay and MVP bonus use <see cref="Economy.WalletRules.LengthPay"/> / MvpPay.
        /// </summary>
        public List<string> MatchPay(Func<int, double> mvpScore, GdDict<int, int> teams, Func<int, string> teamName) => throw new NotImplementedException();

        /// <summary>mode.gd:544-549 alive_count / 552-557 lives_text ("Alex xx   Bo OUT").</summary>
        public long AliveCount() => throw new NotImplementedException();
        public string LivesText() => throw new NotImplementedException();
    }

    /// <summary>Team helpers from mode.gd:615-656 that need no engine.</summary>
    public static class TeamRules
    {
        public static readonly string[] TeamNames = { "RED", "BLUE" };
        public static readonly Rgba[] TeamColors = { new Rgba(0.95f, 0.25f, 0.2f), new Rgba(0.25f, 0.5f, 1.0f) };

        /// <summary>mode.gd:623-631 team_of: the planned team, else the smaller team (ties RED). Writes into teams.</summary>
        public static int TeamOf(GdDict<int, int> teams, GdDict<int, int> teamPlan, int pid) => throw new NotImplementedException();

        /// <summary>mode.gd:642-643 team_name default.</summary>
        public static string DefaultTeamName(int t) => throw new NotImplementedException();
    }
}
