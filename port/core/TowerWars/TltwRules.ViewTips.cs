using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3342-3364 _tower_tip: a tower's tooltip lines at level lvl.</summary>
        public static List<string> TowerTipLines(int k, int lvl)
        {
            var u = Ts(k, lvl);
            var out_ = new List<string> { Cap1((string)u["blurb"]!) + "." };
            bool shoots = TltwTables.Num(u.Get("dmg", 0.0)) > 0.0;   // Races.shoots(S)
            bool pulse = u.Has("pulse") && (bool)u["pulse"]!;
            if (shoots)
            {
                out_.Add(GdFormat.F("Damage %d%s · range %.1f · every %.2f s", (long)TltwTables.Num(u["dmg"]), pulse ? "/s" : "", TltwTables.Num(u["rng"]), TltwTables.Num(u["rate"])));
                out_.Add(DmgLine((string)u["dt"]!));
            }
            else
            {
                out_.Add(GdFormat.F("Range %.1f", TltwTables.Num(u["rng"])));
            }
            double slow = TltwTables.Num(u.Get("slow", 0.0));
            if (slow > 0.0)
                out_.Add(GdFormat.F("Slows %d%%", (long)(slow * 100)));
            double chill = TltwTables.Num(u.Get("chill", 0.0));
            if (chill > 0.0)
                out_.Add(GdFormat.F("Chills: slows what it hits %d%%", (long)(chill * 100)));
            long back = (long)TltwTables.Num(u.Get("back", 0L));
            if (back > 0)
                out_.Add(GdFormat.F("Bounces %s %d squares back", u.Has("multi") && (bool)u["multi"]! ? "every pest in range" : "pests", back));
            long chain = (long)TltwTables.Num(u.Get("chain", 0L));
            if (chain > 1)
                out_.Add(GdFormat.F("Zap jumps to %d pests", chain));
            if ((lvl >= 4 || k >= 4) && u.Has("splash"))
            {
                double sp = TltwTables.Num(((Array)u["splash"]!).GetValue(0));
                if (sp > 0.0)
                    out_.Add(GdFormat.F("Splash %.1f m", sp));
            }
            out_.AddRange(Races.SpecialLines(new RaceStats
            {
                Dt = (string)u.Get("dt", "")!,
                Dmg = TltwTables.Num(u.Get("dmg", 0.0)),
                Dot = TltwTables.Num(u.Get("dot", 0.0)),
                Stun = TltwTables.Num(u.Get("stun", 0.0)),
                Amp = TltwTables.Num(u.Get("amp", 0.0)),
                Aura = TltwTables.Num(u.Get("aura", 0.0)),
                Haste = TltwTables.Num(u.Get("haste", 0.0)),
                Gold = (long)TltwTables.Num(u.Get("gold", 0L)),
            }));
            if (shoots)
                out_.Add((bool)u["air"]! && !pulse ? "Hits flyers too" : "Ground only");
            return out_;
        }

        /// <summary>team_line_tower_wars.gd:3031-3044 pest_tip.</summary>
        public static LtwTip PestTip(int k, double hp)
        {
            var u = TltwTables.Creeps[k];
            var lines = new List<string>
            {
                GdFormat.F("HP %d%% of %d · speed %.1f", (long)(hp * 100), (long)u.Hp, u.Spd),
                ArmorLine(u.Arm),
                GdFormat.F("Puts out %d light%s", u.Lives, u.Lives == 1 ? "" : "s"),
            };
            if (u.Air)
                lines.Add("Flies over the maze (steam pipes and hydrants hit it)");
            if (u.Armor != 0)
                lines.Add(GdFormat.F("Armored: %d%% less damage", (long)(u.Armor * 100)));
            if (u.Boss || u.Heavy)
                lines.Add((u.Boss ? "Boss" : "Heavy") + ": too heavy to bounce, half slow");
            string nm = u.Name;
            if (u.N > 1 && nm.EndsWith("S", StringComparison.Ordinal))
                nm = nm.Substring(0, nm.Length - (nm.EndsWith("CHES", StringComparison.Ordinal) ? 2 : 1));   // (ROACHES)
            return new LtwTip { Title = nm, C = TltwTables.CreepCol[VisOf(k)], Lines = lines, Cost = GdFormat.F("Bounty $%d", u.Bounty) };
        }

        /// <summary>team_line_tower_wars.gd:3007-3009 _owner_l: the name of the yard that built tower tw.</summary>
        public static string OwnerL(TltwClient v, int[] tw)
        {
            var lanes = v.Cs.Lanes;
            int yard = tw[4];
            return lanes != null && lanes.Has(yard) ? lanes[yard].Name : "someone";
        }

        /// <summary>team_line_tower_wars.gd:3012-3024 tower_tip.</summary>
        public static LtwTip TowerTip(TltwClient v, int key)
        {
            var tw = v.Occ[key];
            int k = tw[2];
            int lvl = tw[3];
            var tk = TltwTables.Towers[k];
            long spent = SpentAt(k, lvl);
            var lines = TowerTipLines(k, lvl);
            bool ours = v.HasBody && (key / TltwGrid.N) / TltwGrid.MaxLanes == v.BodyTeam;
            string cost = (lvl < 3 ? GdFormat.F("Upgrade $%d", ((long[])tk["cost"]!)[lvl])
                : lvl == 3 ? "Branches at level 4" : "Max level")
                + GdFormat.F(" · sells $%d", (long)Math.Floor(spent * TltwTables.SellBack));
            return new LtwTip
            {
                Title = lvl < 4 ? GdFormat.F("%s  lv %d", (string)tk["name"]!, lvl) : GdFormat.Str(Ts(k, lvl)["name"]),
                C = TltwTables.TowerCol[k],
                Lines = lines,
                Cost = ours ? cost : GdFormat.F("Built by %s", OwnerL(v, tw)),
                Hint = ours ? GdFormat.F("Built by %s · click to select", OwnerL(v, tw)) : "",
            };
        }

        /// <summary>team_line_tower_wars.gd:3026-3028 _cap1: "slow, ceramic" -> "Slow, ceramic" (String.capitalize() would do every word).</summary>
        static string Cap1(string t) => t == "" ? t : t.Substring(0, 1).ToUpperInvariant() + t.Substring(1);
    }
}