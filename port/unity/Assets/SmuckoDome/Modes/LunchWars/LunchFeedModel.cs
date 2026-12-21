using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// P4-LW-37 part (the kill feed's model), scripts/modes/lunch_ui.gd 2068-2109: each feed relay is a row (the team's
    /// border): who did it (a hero dot + the name, "Bot " cut, 12 letters; nobody = the team's name: toys or a tower), the
    /// word (KO / TOWER / WALL / LUNCH! / ICE CREAM!, else the kind in capitals), and on a KO who got it. Five at most
    /// (the oldest goes); each fades out over its 8th second. The HUD panel draws Rows.
    /// </summary>
    public sealed class LunchFeedModel
    {
        public sealed class Side
        {
            public string Text = "";
            public bool Kid;        // (false: a team name, no dot)
            public Rgba Dot, Ring;
        }

        public sealed class Row
        {
            public Side A = new Side();
            public string Word = "";
            public Side? B;
            public Rgba Border;
            public double Born, Alpha = 1.0;
        }

        public const int MAX = 5;
        public const double LIFE = 8.0;
        public readonly List<Row> Rows = new List<Row>();
        static readonly Dictionary<string, string> Words = new Dictionary<string, string>
            { ["ko"] = "KO", ["tower"] = "TOWER", ["wall"] = "WALL", ["alarm"] = "LUNCH!", ["truck"] = "ICE CREAM!" };

        static Rgba TeamCol(int team) => LunchRules.TEAM_COLORS[Math.Clamp(team, 0, 1)];

        /// <summary>lunch_ui.gd 2087-2097 _feed_kid.</summary>
        static Side Kid(string nm, int hi, int team)
        {
            if (nm == "")
                return new Side { Text = LunchRules.TEAM_NAMES[Math.Clamp(team, 0, 1)], Kid = false, Ring = TeamCol(team).Lerp(new Rgba(1, 1, 1), 0.4f) };
            var c = hi >= 0 && hi < LunchHeroes.HEROES.Length ? LunchHeroes.HEROES[hi].C : new Rgba(0.6f, 0.6f, 0.6f);
            string t = nm.Replace("Bot ", "");
            return new Side { Text = t.Length > 12 ? t.Substring(0, 12) : t, Kid = true, Dot = c, Ring = TeamCol(team) };
        }

        /// <summary>lunch_ui.gd 2070-2084 feed.</summary>
        public void Add(string kind, string an, int ah, string bn, int bh, int team, double now)
        {
            var r = new Row
            {
                A = Kid(an, ah, team), Word = Words.TryGetValue(kind, out var w) ? w : kind.ToUpperInvariant(),
                B = kind == "ko" ? Kid(bn, bh, 1 - team) : null, Border = TeamCol(team).Lerp(new Rgba(1, 1, 1), 0.1f), Born = now,
            };
            Rows.Add(r);
            while (Rows.Count > MAX)
                Rows.RemoveAt(0);
        }

        /// <summary>lunch_ui.gd 2100-2109 _feed_tick.</summary>
        public void Tick(double now)
        {
            for (int i = Rows.Count - 1; i >= 0; i--)
            {
                double age = now - Rows[i].Born;
                if (age > LIFE)
                    Rows.RemoveAt(i);
                else
                    Rows[i].Alpha = Math.Clamp(LIFE - age, 0.0, 1.0);
            }
        }
    }
}
