using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// P4-KART-07 (items half): the item names and how-tos (kart_race.gd:55-62), the yard-sale roll by place (:2047-2066,
    /// rubber banding: leaders get defensive junk, the back of the pack the good stuff; it draws the GLOBAL random),
    /// a floatie popping instead of a hit (:2354-2367) and spinning someone out (:2371-2387). The items' props and
    /// their flight are Unity's (KartRaceMode.Items).
    /// </summary>
    public partial class KartRace
    {
        public static readonly GdDict<string, string> ItemNames = new GdDict<string, string>
        {
            ["pie"] = "FLYING PIE", ["sprinkler"] = "LAWN SPRINKLER", ["gnome"] = "GARDEN GNOME", ["coupon"] = "COUPON",
            ["blower"] = "LEAF BLOWER", ["jet"] = "BLOWER JETPACK", ["cart"] = "RUNAWAY CART", ["lemonade"] = "LEMONADE SPILL",
            ["floatie"] = "POOL FLOATIE", ["horn"] = "AIR HORN", ["hoa"] = "HOA LETTER", ["decoy"] = "FAKE YARD SALE",
        };

        public static readonly GdDict<string, string> ItemHow = new GdDict<string, string>
        {
            ["pie"] = "throw ahead", ["sprinkler"] = "drop a trap", ["gnome"] = "drop a roadblock",
            ["coupon"] = "speed boost", ["blower"] = "blast karts ahead", ["jet"] = "rocket boost", ["cart"] = "bowl it ahead",
            ["lemonade"] = "slippery puddle behind", ["floatie"] = "blocks one hit", ["horn"] = "blast everyone near you",
            ["hoa"] = "fine everyone ahead", ["decoy"] = "drop a fake item box",
        };

        static GdDict<string, long> Table(params (string K, long W)[] e)
        {
            var d = new GdDict<string, long>();
            foreach (var (k, w) in e) d[k] = w;
            return d;
        }

        /// <summary>:2047-2066 _roll_item: the odds by the racer's third of the field.</summary>
        public string RollItem(KartRacer r, GodotGlobalRandom g)
        {
            int n = Racers.Count;
            double f = n > 1 ? (double)r.Rank / System.Math.Max(1, n - 1) : 0.5;
            GdDict<string, long> table;
            if (f < 0.34)
                table = Table(("sprinkler", 3), ("gnome", 2), ("lemonade", 2), ("decoy", 2), ("pie", 2), ("floatie", 2), ("coupon", 1), ("horn", 1));
            else if (f < 0.67)
                table = Table(("pie", 3), ("cart", 2), ("coupon", 3), ("blower", 2), ("horn", 2), ("lemonade", 1), ("sprinkler", 1), ("floatie", 1));
            else
                table = Table(("coupon", 2), ("cart", 2), ("blower", 2), ("jet", 3), ("hoa", 2), ("horn", 1), ("pie", 1));
            long total = 0;
            foreach (var kv in table)
                total += kv.Value;
            long roll = g.Randi() % total;
            foreach (var kv in table)
            {
                roll -= kv.Value;
                if (roll < 0)
                    return kv.Key;
            }
            return "coupon";
        }

        /// <summary>:2354-2367 _shield_pop: a pool floatie takes the hit instead (and pops). True if it did.</summary>
        public bool ShieldPop(KartRacer o)
        {
            if (o.ShieldT <= 0.0)
                return false;
            o.ShieldT = 0.0;
            if (o.Kart != null)
            {
                H.Fx("poof", o.Kart.Position + Vector3.UnitY * 0.4f, 1.4);
                H.Snd("kart_pop", o.Kart.Position, 1.2, 1.0);
            }
            Count("shield_pops");
            return true;
        }

        /// <summary>:2371-2387 _spin: spin someone out (half their speed, no boost, no jetpack). False if they were already
        /// spinning, have finished, or their floatie took it. `by` (the one who did it) gets the hit.</summary>
        public bool Spin(KartRacer o, double t, KartRacer? by, string how)
        {
            if (o.SpinT > 0.0 || o.Fin)
                return false;   // (finished karts are out of it)
            if (ShieldPop(o))
                return false;
            o.SpinT = t;
            o.Spun++;
            if (o.Kart != null)
                o.Kart.Velocity *= 0.5f;
            o.C.BoostT = 0.0;
            o.JetT = 0.0;
            Count("spinouts");
            var at = o.Kart != null ? o.Kart.Position : Vector3.Zero;
            H.Snd("kart_spin", at, 1.0, 1.0);
            H.Snd("kart_hit", at, 1.0, 1.0);
            if (by != null && by.Pid != o.Pid)
                by.PiesHit++;
            return true;
        }
    }
}
