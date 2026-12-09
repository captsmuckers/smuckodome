using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Sentai
{
    /// <summary>
    /// games/sentai/procgen.gd, part B (card L1-21b): generate(), the validator check() and its walk check
    /// (unreachable :302-328, walk_grid :332-340). Uses port/core/Procgen/Walk.cs (scripts/procgen/walk.gd, card L1-17).
    /// Godot 4 float rules (checked on godot 4.7.2): every GDScript float operation is 64-bit (absf / maxf / + - * /
    /// widen the 32-bit vector components first), Vector2 / Vector3 / Rect2 store 32-bit (their constructors and
    /// length() / distance_to() are float32).
    /// </summary>
    public static partial class SentaiProcgen
    {
        /// <summary>procgen.gd:60-77 generate: s &lt;= 0 = Classic() itself; else up to ATTEMPTS Gen + Check; all failing =
        /// a deep copy of the classic city with seed, attempt = ATTEMPTS, fallback = true, fails (hash NOT recomputed).</summary>
        public static SentaiLayout Generate(long s)
        {
            if (s <= 0)
                return Classic();
            var fails = new GdDict<string, int>();
            for (int a = 0; a < Attempts; a++)
            {
                var L = Gen(s, a);
                var why = Check(L);
                if (why.Count == 0)
                {
                    L.Fails = fails;
                    return L;
                }
                string w = why[0];
                fails[w] = fails.Get(w, 0) + 1;
            }
            var C = DeepCopy(Classic());
            C.Seed = s;
            C.Attempt = Attempts;
            C.Fallback = true;
            C.Fails = fails;
            return C;
        }

        /// <summary>procgen.gd:252-298 check: [] = fine, else the reasons in order ("alley", "spacing", "total", "hits",
        /// "near", "spawn", "reach").</summary>
        public static List<string> Check(SentaiLayout L)
        {
            var why = new List<string>();
            SentaiLayout C = Classic();
            var bld = L.Bld;
            for (int i = 0; i < bld.Count; i++)
            {
                SentaiBuilding e = bld[i];
                Vector3 c = BlockCenter(L.Blocks[e.Blk].B);
                Vector3 at = e.At;
                Vector3 sz = e.S;
                if (Math.Abs((double)at.X - c.X) + (double)sz.X * 0.5 > WalkHalf + 0.001
                    || Math.Abs((double)at.Z - c.Z) + (double)sz.Z * 0.5 > WalkHalf + 0.001)
                {
                    why.Add("alley");
                    break;
                }
                bool bad = false;
                for (int j = i + 1; j < bld.Count; j++)
                {
                    SentaiBuilding o = bld[j];
                    if (o.At.DistanceTo(at) < Block + 2.0 && Gap(at, sz, o.At, o.S) < Alley - 0.001)
                    {
                        bad = true;
                        break;
                    }
                }
                if (bad)
                {
                    why.Add("alley");
                    break;
                }
            }
            var special = new List<Vector2I>();
            foreach (var b in L.Blocks)
                if (b.T == "tower" || b.T == "park")
                    special.Add(b.B);
            for (int i = 0; i < special.Count; i++)
                for (int j = i + 1; j < special.Count; j++)
                    if (Cheb(special[i], special[j]) < Spacing && !why.Contains("spacing"))
                        why.Add("spacing");
            if (Math.Abs(L.Total / C.Total - 1.0) > TotalTol)
                why.Add("total");
            if (Math.Abs((double)L.Hits / C.Hits - 1.0) > HitsTol)
                why.Add("hits");
            if (L.Near > C.Near * NearCap)
                why.Add("near");
            var spots = SpawnSpots(L);
            foreach (var p in spots)
                foreach (var e in bld)
                    if (Fdist(e.At, e.S, p) < SpawnClear)
                    {
                        if (!why.Contains("spawn"))
                            why.Add("spawn");
                    }
            if (why.Count == 0)
            {
                var un = Unreachable(L);
                if (un.Count > 0)
                    why.Add("reach");
            }
            return why;
        }

        /// <summary>procgen.gd:302-328 unreachable: labels of the points the plaza can't walk to (exact GDScript text,
        /// e.g. "street x-30 z5", "building 12 face (1.0, 0.0)").</summary>
        public static List<string> Unreachable(SentaiLayout L)
        {
            Walk w = WalkGrid(L);
            var pts = new List<Vector2> { Vector2.Zero };
            var names = new List<string> { "plaza" };
            foreach (double x in Streets)
            {
                for (int k = 0; k < 61; k++)
                {
                    double z = -30.0 + k;
                    pts.Add(new Vector2((float)x, (float)z));
                    names.Add(GdFormat.F("street x%d z%d", (long)x, (long)z));
                    pts.Add(new Vector2((float)z, (float)x));
                    names.Add(GdFormat.F("street z%d x%d", (long)x, (long)z));
                }
            }
            foreach (Vector3 p in SpawnSpots(L))
            {
                pts.Add(new Vector2(p.X, p.Z));
                names.Add(GdFormat.F("kaiju spawn %d,%d", (long)p.X, (long)p.Z));
            }
            for (int i = 0; i < L.Bld.Count; i++)
            {
                SentaiBuilding e = L.Bld[i];
                Vector3 at = e.At;
                Vector3 sz = e.S;
                double ox = (double)sz.X * 0.5 + BodyR + 0.14;
                double oz = (double)sz.Z * 0.5 + BodyR + 0.14;
                foreach (Vector2 d in new[]
                {
                    new Vector2((float)ox, 0f), new Vector2((float)(-ox), 0f),
                    new Vector2(0f, (float)oz), new Vector2(0f, (float)(-oz)),
                })
                {
                    pts.Add(new Vector2(at.X, at.Z) + d);
                    names.Add(GdFormat.F("building %d face %s", (long)i,
                        GdFormat.Str(new Vector2((float)GdMath.Sign(d.X), (float)GdMath.Sign(d.Y)))));
                }
            }
            var outList = new List<string>();
            foreach (int k in w.Unreachable(pts))
                outList.Add(names[k]);
            return outList;
        }

        /// <summary>procgen.gd:332-340 walk_grid: the layout's walk grid (scripts/procgen/walk.gd): the buildings, the
        /// board's edge. snap 0.3: a face point in a shut alley must not snap out to the street.</summary>
        static Walk WalkGrid(SentaiLayout L)
        {
            var w = new Walk(Grid, Cell, BodyR);
            w.Snap = 0.3;
            w.BlockBorder();
            foreach (var e in L.Bld)
            {
                Vector3 at = e.At;
                Vector3 sz = e.S;
                // (at.x - sz.x * 0.5: the components widen to double, the Rect2 constructor stores float32)
                w.BlockRect(new Rect2((float)(at.X - sz.X * 0.5), (float)(at.Z - sz.Z * 0.5), sz.X, sz.Z));
            }
            return w;
        }

        /// <summary>GDScript <c>classic().duplicate(true)</c> (procgen.gd:72): a deep copy of the layout - new block
        /// and building objects, the classic hash kept (generate does not call _finish on the fallback), trim as is.</summary>
        static SentaiLayout DeepCopy(SentaiLayout src)
        {
            var blocks = new List<SentaiBlock>(src.Blocks.Count);
            foreach (var b in src.Blocks)
                blocks.Add(new SentaiBlock { B = b.B, T = b.T, Lot = b.Lot });
            var bld = new List<SentaiBuilding>(src.Bld.Count);
            foreach (var e in src.Bld)
                bld.Add(e.Clone());
            var fails = new GdDict<string, int>();
            foreach (var kv in src.Fails)
                fails[kv.Key] = kv.Value;
            return new SentaiLayout
            {
                Seed = src.Seed,
                Attempt = src.Attempt,
                Fallback = src.Fallback,
                Rot = src.Rot,
                Spawn = src.Spawn,
                Spread = src.Spread,
                Blocks = blocks,
                Bld = bld,
                Total = src.Total,
                Near = src.Near,
                Hits = src.Hits,
                Fails = fails,
                Trim = src.Trim,
                Hash = src.Hash,
            };
        }
    }
}