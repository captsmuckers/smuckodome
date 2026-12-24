using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>
        /// line_tower_wars.gd 3285-3352 _view: the HUD's dictionary (ui/ltw_hud.gd show_view): clock (time played) /
        /// next (income in) / clock_sub (the next pest kind), the rush status, the YARDS board, and for your yard the lives
        /// bars (yours, your target's), gold / income / pests coming, the command card (the selected tower or group, else
        /// research or build, and the sends) and the portrait (else your yard's summary). li &lt; 0, out of range or no body
        /// (hasBody): watching. A lives drop since the last view adds "-N" to v.Flashes.
        /// </summary>
        public static GdDict<string, object?> View(LtwClient v, int li, bool hasBody)
        {
            var o = new GdDict<string, object?>();
            o["clock"] = v.Cel;
            o["next"] = v.Cit;
            string nxt = "";
            foreach (var c in LtwTables.Creeps)
                if (v.Cel < (long)c.Unlock)
                {
                    nxt = c.Name + " in " + Mmss((long)c.Unlock - v.Cel);
                    break;
                }
            o["clock_sub"] = nxt != "" ? "Next: " + nxt : "";
            if (v.Cel >= (long)LtwTables.OvertimeAt)
                o["status"] = new List<object?> { GdFormat.F("RUSH HOUR · pests x%.0f", BoldAt(v.Cel)), new Rgba(0.85f, 0.15f, 0.25f) };
            else if (v.Crush)
                o["status"] = new List<object?> { "RUSH HOUR!", new Rgba(0.95f, 0.3f, 0.3f) };
            else
                o["status"] = new List<object?> { "RUSH HOUR in " + Mmss(Math.Max(0, (long)LtwTables.RushAt - v.Cel)), new Rgba(0.23f, 0.6f, 0.4f) };
            var rows = new List<object?>();
            for (int i = 0; i < v.Cl.Count; i++)
            {
                var r = v.Cl[i];
                rows.Add(new GdDict<string, object?>
                {
                    ["name"] = r.Name, ["c"] = Lane(i),
                    ["v"] = new List<object?> { r.Alive ? r.Lives.ToString() : "OUT", "+" + r.Inc }, ["out"] = !r.Alive, ["me"] = i == li,
                });
            }
            o["board"] = new GdDict<string, object?> { ["title"] = "ALLEYS", ["cols"] = new List<object?> { "Lives", "Income" }, ["rows"] = rows };
            if (li < 0 || li >= v.Cl.Count || !hasBody)
            {
                o["port"] = new GdDict<string, object?> { ["glyph"] = "face", ["c"] = new Rgba(0.8f, 0.8f, 0.85f), ["title"] = "Watching", ["sub"] = "Next round you get an alley" };
                o["card"] = new GdDict<string, object?> { ["title"] = "", ["items"] = new List<object?>() };
                return o;
            }
            var me = v.Cl[li];
            long gold = me.Gold;
            int tgt = me.Target;
            if (v.MyLives >= 0 && me.Lives < v.MyLives)
                v.Flashes.Add("-" + (v.MyLives - me.Lives));
            v.MyLives = me.Lives;
            var mc = Lane(li);
            var lives = new List<object?>
            {
                new GdDict<string, object?> { ["text"] = me.Alive ? "YOU  " + me.Lives + " lives" : "YOU  OVERRUN", ["v"] = (double)me.Lives / LtwSetup.StartLives, ["c"] = mc },
            };
            if (tgt >= 0 && me.Alive)
            {
                var t = v.Cl[tgt];
                lives.Add(new GdDict<string, object?> { ["text"] = "> " + TrimBot(t.Name) + "  " + t.Lives, ["v"] = (double)t.Lives / LtwSetup.StartLives, ["c"] = Lane(tgt) });
            }
            o["lives"] = lives;
            long coming = 0;
            var parts = new List<string>();
            if (li < v.Cc.Count)
                for (int k = 0; k < v.Cc[li].Length; k++)
                {
                    coming += v.Cc[li][k];
                    if (v.Cc[li][k] > 0)
                        parts.Add(v.Cc[li][k] + " " + LtwTables.Creeps[k].Name.ToLowerInvariant());
                }
            o["res"] = new List<object?>
            {
                new List<object?> { "gold", "$" + gold, LtwHudIds.Gold },
                new List<object?> { "income", "+" + me.Inc, LtwHudIds.Green },
                new List<object?> { "pests", coming + "/" + LtwTables.MaxInLane, coming > 0 ? LtwHudIds.Red : LtwHudIds.Cream },
            };
            var items = new GdDict<string, object?>?[12];
            var port = new GdDict<string, object?>();
            if (!me.Alive)
                o["card"] = new GdDict<string, object?> { ["title"] = "", ["items"] = new List<object?>() };
            else
            {
                bool selTower = v.Sel >= 0 && v.VisKinds[li][v.Sel] != 0;
                if (selTower)
                    port = v.Many.Count > 1 ? CardGroup(v, items, gold, li) : CardTower(v, items, gold, li, v.Sel);
                else if (v.Page == 1)
                    port = CardResearch(v, items, gold, me);
                else
                    port = CardBuild(v, items, gold);
                var sp = CardSends(v, items, gold, tgt, me);
                if (port.Count == 0)
                    port = sp;
                string ctitle = v.Page == 1 ? "RESEARCH  ·  SEND" : "BUILD  ·  SEND";
                if (selTower)
                    ctitle = (v.Many.Count > 1 ? v.Many.Count + " x " : "") + (string)Stat(v.VisKinds[li][v.Sel], v.VisLvls[li][v.Sel])["name"]!;
                var il = new List<object?>(items);
                o["card"] = new GdDict<string, object?> { ["title"] = ctitle, ["items"] = il, ["tiers"] = TierTabs(v), ["tier"] = v.Tier };
            }
            if (port.Count == 0)
            {
                port = new GdDict<string, object?>
                {
                    ["glyph"] = "face", ["c"] = mc.Lerp(new Rgba(1, 1, 1), 0.2f), ["title"] = me.Name,
                    ["sub"] = coming > 0 ? "Coming at you: " + string.Join(", ", parts) : "Nothing coming at you (for now)",
                    ["stats"] = new List<object?>
                    {
                        new List<object?> { "Lives", me.Lives.ToString() }, new List<object?> { "Gold", "$" + gold }, new List<object?> { "Income", "+" + me.Inc },
                        new List<object?> { "Maze", GdFormat.F("%.1f tiles", me.Path10 / 10.0) }, new List<object?> { "Sends to", tgt >= 0 ? v.Cl[tgt].Name : "-" },
                    },
                    ["bar"] = new List<object?> { 1.0 - (double)v.Cit / LtwTables.IncomeT, "+$" + me.Inc + " income in " + v.Cit + "s", new Rgba(0.3f, 0.7f, 0.35f) },
                };
            }
            o["port"] = port;
            return o;
        }

        static Rgba Lane(int i) => LtwTables.LaneColors[i % LtwTables.LaneColors.Length];
        static string TrimBot(string s) => s.StartsWith("Bot ") ? s.Substring(4) : s;
    }
}
