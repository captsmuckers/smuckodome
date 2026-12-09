using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes
{
    /// <summary>Award kinds (mode.gd:353 "win" 3 pts, "fame" 1, "shame" 0; wallet.gd:12-15 "pay:N" pays N, no title).</summary>
    public static class AwardKind
    {
        public const string Win = "win";
        public const string Fame = "fame";
        public const string Shame = "shame";
        /// <summary>"pay:N" (mode.gd:453, 477: <c>"pay:%d" % n</c>).</summary>
        public static string Pay(long n) => "pay:" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>N for a "pay:N" kind, else -1 (wallet.gd:118: maxi(0, int(k.substr(4)))).</summary>
        public static long PayOf(string kind)
        {
            if (!kind.StartsWith("pay:", StringComparison.Ordinal))
                return -1;
            return Math.Max(0L, GdVar.Int(GdStrings.Substr(kind, 4)));
        }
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
        readonly IRosterView _roster;

        public ModeScoring(IRosterView roster) => _roster = roster;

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
        public bool IsBotId(int pid)
        {
            if (_roster.IsBotClient(pid))
                return true;
            if (_roster.InRoster(pid))
                return false;
            return !(_roster.InLab && _roster.HasBody(pid));
        }

        /// <summary>mode.gd:316-325 top_of: best HUMAN in d (strict &gt;, so the earlier entry wins ties), 0 if none;
        /// values of -1 or less never win.</summary>
        public int TopOf(GdDict<int, double> d)
        {
            int best = 0;
            double bv = -1.0;   // (as before: a value of -1 or less never takes a title)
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

        /// <summary>mode.gd:316-325 top_of on an int-valued dictionary (float(d[k]) widens).</summary>
        public int TopOf(GdDict<int, long> d) => TopOf(Widen(d));

        /// <summary>mode.gd:329-332 bump: d[pid] += n, moving pid to the END of d (who reached a value first wins ties).</summary>
        public static void Bump(GdDict<int, double> d, int pid, double n = 1.0)
        {
            double v = d.Get(pid, 0.0) + n;
            d.Remove(pid);
            d[pid] = v;
        }

        /// <summary>mode.gd:359-380 award: appends "Title: name (value)" for TopOf(d) to lines, notes it, fills AwardDetail.
        /// fmt is a GDScript format string; one % = the name only, two = name and value (a float value prints as int).
        /// Returns the winner's peer or 0. hasPlayer(b): game.players_by_peer.has(b) or Net.players.has(b).</summary>
        public int AwardTop(List<string> lines, GdDict<int, double> d, string fmt, string kind = AwardKind.Fame)
        {
            if (d.IsEmpty)
                return 0;
            int b = TopOf(d);
            if (b == 0 || !_roster.HasBody(b) && !_roster.InRoster(b))
                return 0;
            // `if v is float: v = int(v)`: the value always prints as an integer.
            long v = (long)d[b];
            return AwardLine(lines, b, v, fmt, kind);
        }

        /// <summary>mode.gd:359-380 award on an int-valued dictionary (the value is already an int).</summary>
        public int AwardTop(List<string> lines, GdDict<int, long> d, string fmt, string kind = AwardKind.Fame)
        {
            if (d.IsEmpty)
                return 0;
            int b = TopOf(d);
            if (b == 0 || !_roster.HasBody(b) && !_roster.InRoster(b))
                return 0;
            return AwardLine(lines, b, d[b], fmt, kind);
        }

        int AwardLine(List<string> lines, int b, long v, string fmt, string kind)
        {
            if (GdStrings.Count(fmt, "%") <= 1)
                lines.Add(GdFormat.F(fmt, _roster.NameOf(b)));
            else
                lines.Add(GdFormat.F(fmt, _roster.NameOf(b), v));
            string t = GdStrings.StripEdges(GdStrings.GetSlice(fmt, ":", 0));
            Note(b, t, kind);
            // The results card's hover detail: what's after the name, without the brackets ("12 outs").
            string rest = fmt.Contains(":") ? GdStrings.GetSlice(fmt, ":", 1) : "";
            rest = rest.Contains("%s") ? GdStrings.Substr(rest, rest.IndexOf("%s", StringComparison.Ordinal) + 2) : "";
            if (rest.Contains("%"))
                rest = GdFormat.F(rest, v);
            AwardDetail[GdFormat.F("%d|%s", (long)b, t)] =
                GdStrings.StripEdges(GdStrings.TrimSuffix(GdStrings.TrimPrefix(GdStrings.StripEdges(rest), "("), ")"));
            return b;
        }

        /// <summary>mode.gd:383-384 note.</summary>
        public void Note(int pid, string title, string kind = AwardKind.Fame) => Awarded.Add(new Award(pid, title, kind));

        /// <summary>mode.gd:388-390 note_all: kind "win" for each.</summary>
        public void NoteAll(IEnumerable<int> pids, string title)
        {
            foreach (int pid in pids)
                Note(pid, title, AwardKind.Win);
        }

        /// <summary>mode.gd:302-309 blame_lines: "$name: $N in damages" for damage_by &gt;= 1, highest first.</summary>
        public List<string> BlameLines()
        {
            var output = new List<string>();
            var ids = DamageBy.Keys();
            GdSort.Custom(ids, (a, b) => DamageBy[a] > DamageBy[b]);
            foreach (int pid in ids)
            {
                if (DamageBy[pid] >= 1.0)
                    output.Add(GdFormat.F("%s: $%d in damages", _roster.NameOf(pid), (long)DamageBy[pid]));
            }
            return output;
        }

        /// <summary>mode.gd:535-541 ranking: "1. Alex  12" lines sorted high to low (GdSort.Custom). The value goes to
        /// fmt as a float (so "%s" prints "12.0", as GDScript does for a float dictionary).</summary>
        public List<string> Ranking(GdDict<int, double> d, string fmt = "%d")
        {
            var ids = d.Keys();
            GdSort.Custom(ids, (a, b) => d[a] > d[b]);
            var output = new List<string>();
            for (int i = 0; i < ids.Count; i++)
                output.Add(GdFormat.F("%d. %s  " + fmt, (long)(i + 1), _roster.NameOf(ids[i]), d[ids[i]]));
            return output;
        }

        /// <summary>mode.gd:535-541 ranking on an int-valued dictionary (round_mode results: round wins).</summary>
        public List<string> Ranking(GdDict<int, long> d, string fmt = "%d")
        {
            var ids = d.Keys();
            GdSort.Custom(ids, (a, b) => d[a] > d[b]);
            var output = new List<string>();
            for (int i = 0; i < ids.Count; i++)
                output.Add(GdFormat.F("%d. %s  " + fmt, (long)(i + 1), _roster.NameOf(ids[i]), d[ids[i]]));
            return output;
        }

        /// <summary>mode.gd:406-408 count_play_time: every peer with a body gets dt.</summary>
        public void CountPlayTime(IEnumerable<int> peersWithBodies, double dt)
        {
            foreach (int pid in peersWithBodies)
                PlayTime[pid] = PlayTime.Get(pid, 0.0) + dt;
        }

        /// <summary>mode.gd:413-425 mvp_score default: award points (Net.POINTS) + up to 0.5 from the tiebreak share.</summary>
        public double DefaultMvpScore(int pid, GdDict<int, double> tiebreak)
        {
            double pts = 0.0;
            foreach (var a in Awarded)
            {
                if (a.Peer == pid)
                    pts += PartyLedger.Points(a.Kind);
            }
            var tb = tiebreak;
            if (tb.Has(pid))
            {
                double hi = 0.0;
                foreach (var kv in tb)
                    hi = Math.Max(hi, kv.Value);
                if (hi > 0.0)
                    pts += 0.5 * GdMath.Clamp(tb[pid] / hi, 0.0, 1.0);
            }
            return pts;
        }

        /// <summary>mode.gd:433-442 match_humans.</summary>
        public List<int> MatchHumans()
        {
            var output = new List<int>();
            foreach (var kv in PlayTime)
            {
                int pid = kv.Key;
                if (!output.Contains(pid) && !IsBotId(pid))
                    output.Add(pid);
            }
            foreach (var a in Awarded)
            {
                int pid = a.Peer;
                if (!output.Contains(pid) && !IsBotId(pid) && _roster.HasBody(pid))
                    output.Add(pid);
            }
            return output;
        }

        /// <summary>
        /// mode.gd:446-482 match_pay. mvpScore and teamName are the mode's hooks (virtual on ModeBase); teams is mode.teams.
        /// Length pay and MVP bonus use <see cref="Economy.WalletRules.LengthPay"/> / MvpPay.
        /// </summary>
        public List<string> MatchPay(Func<int, double> mvpScore, GdDict<int, int> teams, Func<int, string> teamName)
        {
            var lines = new List<string>();
            var humans = MatchHumans();
            if (PaysLength)
            {
                foreach (int pid in humans)
                {
                    long n = WalletRules.LengthPay(PlayTime.Get(pid, 0.0));
                    if (n > 0)
                        Note(pid, "Match length", AwardKind.Pay(n));
                }
            }
            if (!PaysMvp || humans.Count < 2)
                return lines;
            // Team games (humans on both teams): one MVP per team; otherwise one for the match.
            var groups = new GdDict<int, List<int>>();
            foreach (int pid in humans)
            {
                int t = teams.Has(pid) ? teams.Get(pid, -1) : -1;
                if (!groups.Has(t))
                    groups[t] = new List<int>();
                groups[t].Add(pid);
            }
            bool teamGame = groups.Has(0) && groups.Has(1);
            var keys = groups.Keys();
            GdSort.Natural(keys);
            foreach (int t in keys)
            {
                if (teamGame && t < 0)
                    continue;   // (a helper with no team)
                var sc = new GdDict<int, double>();
                foreach (int pid in teamGame ? groups[t] : humans)
                {
                    double v = mvpScore(pid);
                    if (v > 0.0)
                        sc[pid] = v;
                }
                int mvp = TopOf(sc);
                if (mvp != 0)
                {
                    long n = WalletRules.MvpPay(PlayTime.Get(mvp, 0.0));
                    Note(mvp, "MVP", AwardKind.Pay(n));
                    string tag = teamGame ? (teamName(t) + " MVP") : "MVP";
                    lines.Add(GdFormat.F("%s: %s (+%d Smuckbucks)", tag, _roster.NameOf(mvp), n));
                }
                if (!teamGame)
                    break;
            }
            return lines;
        }

        /// <summary>mode.gd:544-549 alive_count / 552-557 lives_text ("Alex xx   Bo OUT").</summary>
        public long AliveCount()
        {
            long n = 0;
            foreach (var kv in Lives)
            {
                if (kv.Value > 0 && _roster.HasBody(kv.Key))
                    n += 1;
            }
            return n;
        }

        public string LivesText()
        {
            var parts = new List<string>();
            foreach (var kv in Lives)
            {
                if (_roster.HasBody(kv.Key))
                    parts.Add(GdFormat.F("%s %s", _roster.NameOf(kv.Key), kv.Value > 0 ? new string('x', (int)kv.Value) : "OUT"));
            }
            return string.Join("   ", parts);
        }

        static GdDict<int, double> Widen(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }
    }

    /// <summary>Team helpers from mode.gd:615-656 that need no engine.</summary>
    public static class TeamRules
    {
        public static readonly string[] TeamNames = { "RED", "BLUE" };
        public static readonly Rgba[] TeamColors = { new Rgba(0.95f, 0.25f, 0.2f), new Rgba(0.25f, 0.5f, 1.0f) };

        /// <summary>mode.gd:623-631 team_of: the planned team, else the smaller team (ties RED). Writes into teams.</summary>
        public static int TeamOf(GdDict<int, int> teams, GdDict<int, int> teamPlan, int pid)
        {
            if (!teams.Has(pid) && teamPlan.Has(pid))
                teams[pid] = teamPlan[pid];
            if (!teams.Has(pid))
            {
                var n = new long[] { 0, 0 };
                foreach (var kv in teams)
                    n[kv.Value] += 1;   // (a team other than 0/1 here is an index error in GDScript too)
                teams[pid] = n[0] <= n[1] ? 0 : 1;
            }
            return teams[pid];
        }

        /// <summary>mode.gd:642-643 team_name default.</summary>
        public static string DefaultTeamName(int t)
            => t >= 0 && t < TeamNames.Length ? TeamNames[t] : GdFormat.F("TEAM %d", (long)(t + 1));
    }
}
