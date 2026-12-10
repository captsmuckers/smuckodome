// games/floor_is_lava/game.gd 727-733, 788-853, 1367-1390: the slabs with their hatches, the hatch lids, the roof
// (card P4-FIL-06). _room / _room_lights are looks (PC FIL-15): LavaBuild.Room records one op. See LavaBuild.cs.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaBuild
    {
        /// <summary>game.gd:727-731 _hits_hatch: does r (local x, z) touch one of floor k's hatches (grown 0.1)?</summary>
        public bool HitsHatch(int k, Rect2 r)
        {
            foreach (var h in Holes[k])
                if (LavaProcgen.HoleRect(h).Grow(0.1f).Intersects(r))
                    return true;
            return false;
        }

        /// <summary>game.gd:788-813 _slab: a slab (top yTop) with rectangular holes, cut into strips round them; its
        /// boxes go on the mode node ("root").</summary>
        public void SlabBoxes(int k, double yTop, List<List<double>> holes, Rgba col)
        {
            var xs = new List<double> { -HX, HX };
            foreach (var h in holes)
            {
                xs.Add(h[0] - h[2] * 0.5);
                xs.Add(h[0] + h[2] * 0.5);
            }
            GdSort.Natural(xs);
            for (int i = 0; i < xs.Count - 1; i++)
            {
                double x0 = xs[i];
                double x1 = xs[i + 1];
                if (x1 - x0 < 0.01)
                    continue;
                double xm = (x0 + x1) * 0.5;
                var cuts = new List<List<double>>();
                foreach (var h in holes)
                    if (Math.Abs(xm - h[0]) < h[2] * 0.5)
                        cuts.Add(new List<double> { h[1] - h[3] * 0.5, h[1] + h[3] * 0.5 });
                GdSort.Custom(cuts, (a, b) => a[0] < b[0]);
                double z = -HZ;
                foreach (var c in cuts)
                {
                    if (c[0] > z + 0.01)
                        BuildBox("root", new Vector3((float)(x1 - x0), (float)Slab, (float)(c[0] - z)),
                            new Vector3((float)xm, (float)(yTop - Slab * 0.5), (float)((z + c[0]) * 0.5)), col);
                    z = Math.Max(z, c[1]);
                }
                if (z < HZ - 0.01)
                    BuildBox("root", new Vector3((float)(x1 - x0), (float)Slab, (float)(HZ - z)),
                        new Vector3((float)xm, (float)(yTop - Slab * 0.5), (float)((z + HZ) * 0.5)), col);
            }
        }

        /// <summary>game.gd:817-852 _lids: floor k's hatch lids: a "lid" op each (then, on a client, the lid board and its
        /// latch on the hinge: par "lid"), and the Lids record for the floor (appended).</summary>
        public void LidsOf(int k)
        {
            var outl = new List<LavaLid>();
            double y = B(k) + FH;
            foreach (var h in Holes[k])
            {
                var c = new Vector3((float)h[0], (float)y, (float)h[1]);
                double w = h[2];
                double d = h[3];
                Ops.Add(LavaOp.Lid(k, c, w, d));
                if (!Dedicated)
                {
                    BuildBox("lid", new Vector3((float)(w - 0.04), 0.1f, (float)(d - 0.04)),
                        new Vector3(0f, -0.05f, (float)(d * 0.5)), new Rgba(0.55f, 0.4f, 0.25f), Vector3.Zero, false);
                    BuildBox("lid", new Vector3(0.12f, 0.06f, 0.3f),
                        new Vector3(0f, -0.12f, (float)(d * 0.75)), new Rgba(0.35f, 0.33f, 0.3f), Vector3.Zero, false);   // latch
                }
                outl.Add(new LavaLid { C = c, Size = new Vector3((float)w, 0.12f, (float)d) });
            }
            Lids.Add(outl);
        }

        /// <summary>game.gd:1367-1390 _f_roof: parapets, the water tower and its ladder (a route), AC units, the chimney.</summary>
        public void FRoof(int k)
        {
            double b = B(k);
            // parapets
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Deco(k, new Vector3(0.3f, 1.0f, (float)(HZ * 2 + 0.6)),
                    new Vector3((float)(s * (HX + 0.15)), 0.2f, 0f), new Rgba(0.6f, 0.6f, 0.62f));
                Deco(k, new Vector3((float)(HX * 2 + 0.6), 1.0f, 0.3f),
                    new Vector3(0f, 0.2f, (float)(s * (HZ + 0.15))), new Rgba(0.6f, 0.6f, 0.62f));
            }
            // the water tower: four legs, the tank (top TANK_TOP), a ladder up its front
            var tc = new Vector3(-1f, 0f, 1f);
            foreach (double lx in new[] { -1.15, 1.15 })
                foreach (double lz in new[] { -1.15, 1.15 })
                    BuildBox(Par, new Vector3(0.2f, 2.8f, 0.2f),
                        new Vector3((float)((double)tc.X + lx), (float)(b + 1.4), (float)((double)tc.Z + lz)),
                        new Rgba(0.35f, 0.25f, 0.2f));
            Blk(k, tc.X, tc.Z, 2.6, 2.6, TankTop - b, new Rgba(0.62f, 0.42f, 0.28f), 2.8);
            Deco(k, new Vector3(2.8f, 0.15f, 2.8f), new Vector3(tc.X, 2.85f, tc.Z), new Rgba(0.3f, 0.3f, 0.32f));
            Ladder(k, new Vector3(tc.X, 0f, (float)((double)tc.Z + 1.32)), new Vector3(0f, 0f, 1f), 0.0,
                new Rgba(0.7f, 0.7f, 0.72f), TankTop - b + 0.3);
            Route(k, new List<Waypoint>
            {
                Go(k, (double)tc.X + 1.4, 0.0, (double)tc.Z + 2.2),
                Clmb(k, tc.X, 0.0, (double)tc.Z + 1.32, new Vector3(0f, 0f, 1f), 0.0, TankTop - b + 0.3,
                    new Vector3(tc.X, (float)TankTop, tc.Z)),
            });
            // AC units and the chimney
            Blk(k, 4.0, 3.0, 1.4, 1.0, 1.2, new Rgba(0.75f, 0.78f, 0.8f));
            Blk(k, 5.8, -2.5, 1.2, 1.2, 1.2, new Rgba(0.75f, 0.78f, 0.8f));
            Blk(k, 11.6, 4.8, 1.2, 2.4, 3.0, new Rgba(0.62f, 0.32f, 0.25f));
            Blk(k, -9.0, 4.2, 1.0, 1.0, 1.1, new Rgba(0.75f, 0.78f, 0.8f));
        }
    }
}