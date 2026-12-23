using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3359-3381 _tower_tip: a gadget's tooltip lines at level byte lv.</summary>
        public static List<string> TowerTipLines(int k, int lv)
        {
            var s = Stat(k, lv);
            var out_ = new List<string> { (lv >= 4 ? Cap1(GdFormat.Str(s.Get("tip", null))) : LtwTables.Role[k]) + "." };
            bool shoots = LtwTables.Num(s.Get("dmg", 0.0)) > 0.0;   // Races.shoots(S)
            if (shoots)
            {
                out_.Add(GdFormat.F("Damage %d · range %.1f · every %.2f s", (long)LtwTables.Num(s["dmg"]), LtwTables.Num(s["rng"]), LtwTables.Num(s["cd"])));
                out_.Add(DmgLine((string)s["dt"]!));
            }
            else
            {
                out_.Add(GdFormat.F("Range %.1f", LtwTables.Num(s["rng"])));
            }
            double slow = LtwTables.Num(s.Get("slow", 0.0));
            if (slow > 0.0)
                out_.Add(GdFormat.F("Slows %d%%", (long)(slow * 100)));
            double chill = LtwTables.Num(s.Get("chill", 0.0));
            if (chill > 0.0)
                out_.Add(GdFormat.F("Chills: slows what it hits %d%%", (long)(chill * 100)));
            long back = (long)LtwTables.Num(s.Get("back", 0L));
            if (back > 0)
                out_.Add(GdFormat.F("Bounces %s %d tiles back", (bool)s.Get("multi", false)! ? "every pest in range" : "pests", back));
            long chain = (long)LtwTables.Num(s.Get("chain", 0L));
            if (chain > 1)
                out_.Add(GdFormat.F("Zap jumps to %d pests", chain));
            double splash = LtwTables.Num(s.Get("splash", 0.0));
            if (splash > 0.0)
                out_.Add(GdFormat.F("Splash %.1f m", splash));
            out_.AddRange(Races.SpecialLines(new RaceStats
            {
                Dt = (string)s.Get("dt", "")!,
                Dmg = LtwTables.Num(s.Get("dmg", 0.0)),
                Dot = LtwTables.Num(s.Get("dot", 0.0)),
                Stun = LtwTables.Num(s.Get("stun", 0.0)),
                Amp = LtwTables.Num(s.Get("amp", 0.0)),
                Aura = LtwTables.Num(s.Get("aura", 0.0)),
                Haste = LtwTables.Num(s.Get("haste", 0.0)),
                Gold = (long)LtwTables.Num(s.Get("gold", 0L)),
            }));
            if (shoots)
                out_.Add((bool)s["air"]! ? "Hits flyers too" : "Ground only");
            return out_;
        }

        /// <summary>line_tower_wars.gd:3384-3400 _armor_line: what hits this armour hard / soft.</summary>
        public static string ArmorLine(string arm)
        {
            var strong = new List<string>();
            var weak = new List<string>();
            foreach (var kv in Races.Mult)
            {
                double m = kv.Value.Get(arm, 1.0);
                if (m > 1.05)
                    strong.Add(kv.Key);
                else if (m < 0.95)
                    weak.Add(kv.Key);
            }
            var s = GdFormat.F("%s armour", ArmWord(arm));
            if (strong.Count > 0)
            {
                s += GdFormat.F(" (weak to %s", string.Join("/", strong));
                s += weak.Count > 0 ? GdFormat.F("; resists %s)", string.Join("/", weak)) : ")";
            }
            else if (weak.Count > 0)
                s += GdFormat.F(" (resists %s)", string.Join("/", weak));
            return s;
        }

        /// <summary>An armour's word on the screen (RAT RACE: roaches, not crockery; the id stays).</summary>
        public static string ArmWord(string arm) => arm == "ceramic" ? "shell" : arm;

        /// <summary>line_tower_wars.gd:3403-3419 _dmg_line: what this damage type is strong / weak against.</summary>
        public static string DmgLine(string dt)
        {
            var strong = new List<string>();
            var weak = new List<string>();
            foreach (var kv in Races.Mult[dt])
            {
                double m = kv.Value;
                if (m > 1.05)
                    strong.Add(ArmWord(kv.Key));
                else if (m < 0.95)
                    weak.Add(ArmWord(kv.Key));
            }
            var s = GdFormat.F("%s damage", dt);
            if (strong.Count > 0)
                s += GdFormat.F(": strong vs %s", string.Join("/", strong));
            if (weak.Count > 0)
                s += GdFormat.F(strong.Count > 0 ? "; weak vs %s" : ": weak vs %s", string.Join("/", weak));
            return s;
        }

        /// <summary>line_tower_wars.gd:3121-3122 _cap1: "slow, ceramic" -> "Slow, ceramic" (String.capitalize() would do every word).</summary>
        static string Cap1(string t) => t == "" ? t : t.Substring(0, 1).ToUpperInvariant() + t.Substring(1);
    }
}