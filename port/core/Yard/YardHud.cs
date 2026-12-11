using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>THE YARD's HUD rows (lobby.gd:993-1016 hud) and the prompt line for your own player
    /// (lobby.gd:941-966 in_wardrobe / prompt_for, without the casino), with vote_menu.gd:706-831 tally_text /
    /// voted_order / nice_name / _title_of.</summary>
    public sealed class YardHudRows
    {
        public string Title = "";
        public double Timer;
        public string Chips = "";
        public bool HostTag;
        public List<string> Lines = new List<string>();
        public string Voted = "";
        public string Center = "";
        /// <summary>vote entry -&gt; voter names, in vote order.</summary>
        public GdDict<string, List<string>> Votes = new GdDict<string, List<string>>();
    }

    public static class YardHud
    {
        /// <summary>lobby.gd:186 WARDROBE (the mirror booth).</summary>
        public static readonly Vector3 Wardrobe = new Vector3(-5.5f, 0, 3.5f);

        /// <summary>lobby.gd:993-1016 hud. hostName: Net.host_name(); pnameOf: mode.pname_of.</summary>
        public static YardHudRows Hud(YardVote v, string hostName, Func<int, string> pnameOf)
        {
            string center = "";
            if (v.Countdown >= 0 && v.LeaderId != "")
                center = GdFormat.F(v.LeaderRandom ? "Random pick: %s in %d" : "%s in %d", v.NameOf(v.LeaderId), GdMath.CeilI(v.Countdown));
            var byGame = new GdDict<string, List<string>>();
            foreach (var kv in v.Votes)
            {
                string id = YardVote.EntryOf(kv.Value);   // (TOWER WARS' two types share its card)
                if (!byGame.ContainsKey(id))
                    byGame[id] = new List<string>();
                byGame[id].Add(pnameOf(kv.Key));
            }
            bool closes = v.Window > 0.0 && v.Countdown < 0;
            return new YardHudRows
            {
                Title = "THE YARD",
                Timer = -1.0,
                Chips = GdFormat.F("{vote} vote   %d/%d voted%s", v.Voted, v.Total, closes ? GdFormat.F("   closes in %d s", GdMath.CeilI(v.Window)) : ""),
                HostTag = hostName != "" && v.Total > 1,
                Lines = new List<string> { TallyText(v, byGame) },
                Voted = GdFormat.F("%d / %d voted%s", v.Voted, v.Total, closes ? GdFormat.F("   ·   closes in %d s", GdMath.CeilI(v.Window)) : ""),
                Center = center,
                Votes = byGame,
            };
        }

        /// <summary>vote_menu.gd:779-786 tally_text.</summary>
        public static string TallyText(YardVote v, GdDict<string, List<string>> byGame, string sep = " · ", int most = 3)
        {
            var parts = new List<string>();
            var order = VotedOrder(v, byGame);
            for (int i = 0; i < order.Count && i < most; i++)
                parts.Add(GdFormat.F("%s %d", NiceName(v, order[i]), byGame[order[i]].Count));
            if (order.Count > most)
                parts.Add(GdFormat.F("+%d more", order.Count - most));
            return string.Join(sep, parts);
        }

        /// <summary>vote_menu.gd:706-715 voted_order.</summary>
        public static List<string> VotedOrder(YardVote v, GdDict<string, List<string>> byGame)
        {
            var ids = new List<string>();
            foreach (var kv in byGame)
                if (kv.Value.Count > 0)
                    ids.Add(kv.Key);
            GdSort.Custom(ids, (a, b) =>
            {
                int na = byGame[a].Count;
                int nb = byGame[b].Count;
                return na > nb || (na == nb && Titles.CompareCodePoints(TitleOf(v, a), TitleOf(v, b)) < 0);
            });
            return ids;
        }

        static readonly string[] Small = { "of", "the", "a", "and", "in", "on" };

        /// <summary>vote_menu.gd:790-804 nice_name.</summary>
        public static string NiceName(YardVote v, string id)
        {
            if (id.StartsWith("random", StringComparison.Ordinal))
            {
                string f = YardVote.FilterOf(id);
                return f == "" || f == "all" ? "Random" : "Random " + GdStrings.Capitalize(f);
            }
            var words = new List<string>();
            foreach (string w in TitleOf(v, id).Split(' '))
            {
                string lw = w.ToLowerInvariant();
                if (words.Count > 0 && Array.IndexOf(Small, lw) >= 0)
                    words.Add(lw);
                else
                {
                    var parts = new List<string>();
                    foreach (string p in lw.Split('-'))
                        parts.Add((p.Length > 0 && parts.Count == 0) || p.Length > 3 ? p.Substring(0, 1).ToUpperInvariant() + p.Substring(1) : p);
                    words.Add(string.Join("-", parts));
                }
            }
            return string.Join(" ", words);
        }

        /// <summary>vote_menu.gd:827-831 _title_of.</summary>
        public static string TitleOf(YardVote v, string id)
        {
            foreach (var g in v.AllGames())
                if (g[0] == id)
                    return g[1];
            return YardVote.RandomName(id);
        }

        /// <summary>lobby.gd:941-945 in_wardrobe.</summary>
        public static bool InWardrobe(Vector3 pos)
        {
            var d = pos - Wardrobe;
            return Math.Abs(d.X) < 2.6 && Math.Abs(d.Z) < 1.6 && d.Y < 2.5;
        }

        /// <summary>lobby.gd:950-966 prompt_for without the casino: the mirror booth line, then the toys', the courts'
        /// and the throws' prompts. A part's line starting with "=" replaces the default carry prompt.</summary>
        public static string PromptFor(Vector3 pos, string toysLine, string courtsLine, string throwsLine)
        {
            var o = new List<string>();
            bool eq = false;
            if (InWardrobe(pos))
                o.Add("{use} change look");
            foreach (string s0 in new[] { toysLine, courtsLine, throwsLine })
            {
                string s = s0;
                if (s.StartsWith("=", StringComparison.Ordinal))
                {
                    eq = true;
                    s = s.Substring(1);
                }
                if (s != "")
                    o.Add(s);
            }
            string txt = string.Join("    ", o);
            return eq ? "=" + txt : txt;
        }
    }
}
