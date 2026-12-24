using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        static Rgba TeamCol(int t) => TeamRules.TeamColors[Math.Clamp(t, 0, 1)];

        /// <summary>team_line_tower_wars.gd 3300-3305 _send_from_client: the yard a send goes from: the one your body stands
        /// in if it's your team's (laneAt = _lane_at(body x)), else your own.</summary>
        public static int SendFromClient(TltwClient v, int laneAt, int own)
        {
            var lanes = v.Cs.Lanes;
            if (laneAt >= 0 && laneAt / TltwGrid.MaxLanes == v.BodyTeam && lanes != null && lanes.Has(laneAt))
                return laneAt;
            return own;
        }

        /// <summary>
        /// team_line_tower_wars.gd 3216-3297 _view: the HUD's dictionary (ui/ltw_hud.gd show_view): both teams' flamingo
        /// bars, the time played and the next wave, the block party status, income in, the feed, the YARDS board (each team's
        /// head row, then its yards), and for your yard gold / income / pests, the command card (the selected tower or
        /// group, else research or build; the HOA board or the sends from where you stand, with the tier tabs off the HOA
        /// page) and the portrait (else your summary). No body or no record: watching. laneAt: _lane_at(body x).
        /// </summary>
        public static GdDict<string, object?> View(TltwClient v, int laneAt)
        {
            var cs = v.Cs;
            var tm = cs.Team ?? new List<TltwTeamRow>();
            var lanes = cs.Lanes ?? new GdDict<int, TltwLaneRow>();
            var o = new GdDict<string, object?>();
            var lives = new List<object?>();
            for (int t = 0; t < Math.Min(2, tm.Count); t++)
                lives.Add(new GdDict<string, object?>
                {
                    ["text"] = TltwTables.TeamNames[t] + "  " + tm[t].Lives + " lights", ["v"] = (double)tm[t].Lives / Math.Max(1.0, tm[t].Max), ["c"] = TeamCol(t),
                });
            o["lives"] = lives;
            long el = cs.El;
            o["clock"] = el;
            o["clock_sub"] = "WAVE " + cs.WaveN + " in " + cs.WaveT + "s";
            if (el >= (long)TltwTables.OvertimeAt)
                o["status"] = new List<object?> { GdFormat.F("BLOCK PARTY · pests x%.1f", HpMulAt(el)), new Rgba(0.85f, 0.15f, 0.3f) };
            else if (cs.Party)
                o["status"] = new List<object?> { "BLOCK PARTY  x1.5", new Rgba(0.95f, 0.3f, 0.6f) };
            else if (el >= 0)
                o["status"] = new List<object?> { "BLOCK PARTY in " + Mmss(Math.Max(0, (long)TltwTables.PartyAt - el)), new Rgba(0.23f, 0.6f, 0.4f) };
            o["next"] = cs.IncT;
            var feed = new List<object?>();
            if (cs.Feed != null)
                foreach (var (t, line) in cs.Feed)
                    feed.Add(new List<object?> { line, TeamCol(t).Lerp(new Rgba(1, 1, 1), 0.55f) });
            o["feed"] = feed;
            long myPid = v.HasBody ? v.BodyPid : v.MyId;
            var rows = new List<object?>();
            for (int t = 0; t < Math.Min(2, tm.Count); t++)
            {
                rows.Add(new GdDict<string, object?>
                {
                    ["name"] = TltwTables.TeamNames[t] + "  " + tm[t].Lives + " lights", ["c"] = TeamCol(t),
                    ["v"] = new List<object?> { tm[t].N, "+" + tm[t].Inc }, ["head"] = true, ["out"] = tm[t].Lives <= 0,
                });
                for (int L = t * TltwGrid.MaxLanes; L < (t + 1) * TltwGrid.MaxLanes; L++)
                {
                    if (!lanes.TryGetValue(L, out var ln))
                        continue;
                    rows.Add(new GdDict<string, object?>
                    {
                        ["name"] = ln.Name, ["c"] = TeamCol(t), ["v"] = new List<object?> { ln.N + ln.Q, "+" + ln.Inc }, ["me"] = ln.Pid == myPid,
                    });
                }
            }
            o["board"] = new GdDict<string, object?> { ["title"] = "ALLEYS", ["cols"] = new List<object?> { "Pests", "Income" }, ["rows"] = rows };
            var mine = cs.Me.Has(myPid) ? cs.Me[myPid] : null;
            if (!v.HasBody || mine == null)
            {
                o["res"] = new List<object?>();
                o["port"] = new GdDict<string, object?> { ["glyph"] = "face", ["c"] = new Rgba(0.8f, 0.8f, 0.85f), ["title"] = "Watching", ["sub"] = "No alley of your own this match" };
                o["card"] = new GdDict<string, object?> { ["title"] = "", ["items"] = new List<object?>() };
                return o;
            }
            long gold = mine.Gold;
            int myL = mine.L;
            int team = v.BodyTeam;
            var row = lanes.Has(myL) ? lanes[myL] : new TltwLaneRow();
            long inside = row.N, gate = row.Q;
            bool hot = inside + gate > 0;
            o["res"] = new List<object?>
            {
                new List<object?> { "gold", "$" + gold, LtwHudIds.Gold },
                new List<object?> { "income", "+" + mine.Inc, LtwHudIds.Green },
                new List<object?> { "pests", (inside + gate) + "/" + TltwTables.LaneCap, hot ? LtwHudIds.Red : LtwHudIds.Cream },
            };
            var items = new GdDict<string, object?>?[12];
            var port = new GdDict<string, object?>();
            string title = "BUILD  ·  SEND";
            if (v.Sel >= 0 && v.Occ.Has(v.Sel))
            {
                port = v.Many.Count > 1 ? CardGroup(v, items, gold) : CardTower(v, items, gold, myL);
                title = (v.Many.Count > 1 ? v.Many.Count + " x " : "") + (string)Ts(v.Occ[v.Sel][2], v.Occ[v.Sel][3])["name"]!;
            }
            else if (v.TPage == 1)
            {
                port = CardResearch(v, items, gold, mine);
                title = "RESEARCH";
            }
            else
                port = CardBuild(v, items, gold);
            GdDict<string, object?> bp;
            if (v.Page == 1 && team >= 0 && team < tm.Count)
            {
                bp = CardHoa(v, items, team, gold, tm[team]);
                title = v.Sel < 0 ? "THE BACK ROOM" : title;
            }
            else
                bp = CardSends(v, items, SendFromClient(v, laneAt, myL), gold, mine);
            if (port.Count == 0)
                port = bp;
            var card = new GdDict<string, object?> { ["title"] = title, ["items"] = new List<object?>(items) };
            if (v.Page != 1)
            {
                card["tiers"] = TierTabs(v);
                card["tier"] = v.Tier;
            }
            o["card"] = card;
            if (port.Count == 0)
            {
                int tc = Math.Clamp(team, 0, 1);
                port = new GdDict<string, object?>
                {
                    ["glyph"] = "face", ["c"] = TeamCol(tc).Lerp(new Rgba(1, 1, 1), 0.2f), ["title"] = v.PnameOf(myPid),
                    ["sub"] = TltwTables.TeamNames[tc] + " team  ·  your alley: " + (hot ? inside + " pests in, " + gate + " at the gate" : "all quiet"),
                    ["stats"] = new List<object?>
                    {
                        new List<object?> { "Gold", "$" + gold }, new List<object?> { "Income", "+" + mine.Inc }, new List<object?> { "Pests", (inside + gate).ToString() },
                    },
                    ["bar"] = new List<object?> { 1.0 - (double)cs.IncT / TltwTables.IncomeT, "+$" + mine.Inc + " income in " + cs.IncT + "s", new Rgba(0.3f, 0.7f, 0.35f) },
                };
            }
            o["port"] = port;
            return o;
        }
    }
}
