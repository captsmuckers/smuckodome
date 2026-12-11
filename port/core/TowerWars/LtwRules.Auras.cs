using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:980-981 busy_of: the gadget on cell c is still a construction / upgrade site.</summary>
        public static bool BusyOf(LtwLane l, int c)
        {
            return l.Towers.Has(c) && (l.Towers[c].Bt ?? 0.0) > 0.0;
        }

        /// <summary>line_tower_wars.gd:1371-1394 _auras: per yard, recompute L.aura (cell -> (damage x, cooldown x)) and
        /// L.tgold (gold per payout from economy gadgets).</summary>
        public static void Auras(LtwLane l)
        {
            var src = new List<(Vector2 At, double Rng, double Aura, double Haste)>();
            long gold = 0;
            foreach (var kv in l.Towers)
            {
                int c = kv.Key;
                if (BusyOf(l, c))
                    continue;
                var s = Stat(kv.Value.K, l.Lvls[c]);
                gold += (long)LtwTables.Num(s.Get("gold", 0L));
                double aura = LtwTables.Num(s.Get("aura", 0.0));
                double haste = LtwTables.Num(s.Get("haste", 0.0));
                if (aura > 0.0 || haste > 0.0)
                    src.Add((LtwGrid.CellCenter(c), LtwTables.Num(s["rng"]), aura, haste));
            }
            l.Tgold = gold;
            var outAura = new GdDict<int, Vector2>();
            if (src.Count > 0)
            {
                foreach (var kv in l.Towers)
                {
                    int c = kv.Key;
                    var at = LtwGrid.CellCenter(c);
                    double a = 0.0;
                    double h = 0.0;
                    foreach (var e in src)
                    {
                        // Godot's Vector2 distance is 32-bit: widen the float result, compare in double.
                        if ((double)GdVec.DistanceTo(at, e.At) <= e.Rng + 0.01 && at != e.At)
                        {
                            a = Math.Max(a, e.Aura);   // (WC3: the same aura doesn't stack; the best one counts)
                            h = Math.Max(h, e.Haste);
                        }
                    }
                    if (a > 0.0 || h > 0.0)
                        outAura[c] = new Vector2((float)(1.0 + a), (float)(1.0 / (1.0 + h)));
                }
            }
            l.Aura = outAura;   // always replace the dictionary (GDScript L.aura = out)
        }
    }
}