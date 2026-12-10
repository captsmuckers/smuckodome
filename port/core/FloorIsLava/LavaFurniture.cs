// games/floor_is_lava/game.gd 164-219 (KINDS, RAFT_LOOK, RAFT_MODEL, FURN), 1599-1680 (which piece where, the spawn),
// 1979-2089 (the pieces in the lava: float / sink / burn maths, as forces through Force / CentralForce), 2682-2689
// (lava_amb_db) (card P4-FIL-12). See LavaRules.cs.
// Float maths: Godot's Vector3 is float32 and a Vector3 * scalar casts the scalar to float first, so each
// `v * a * b` is two float multiplies; scalars pulled out of a Vector3 are doubles in GDScript.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.gd:164-187 KINDS (in order; port the table: name, size, mass, lift, burn, sink, tall, grab, model, color).</summary>
        public static readonly SmuckoDome.Core.Gd.GdDict<string, LavaKind> Kinds = new SmuckoDome.Core.Gd.GdDict<string, LavaKind>();

        /// <summary>game.gd:197-219 FURN: per theme, [kind, x, z, yaw (deg), lift] most important first.</summary>
        public static readonly object[][][] Furn =
        {
            new[] { F("sofa", 1.5, 3.5, 0.0, 0.0), F("tyre", 4.0, 2.0, 0.0, 0.0), F("box", -2.0, 0.8, 20.0, 0.0), F("armchair", -8.5, 1.5, 90.0, 0.0),
                F("trash", 0.0, -5.0, 0.0, 0.0), F("crate", 7.5, 0.5, 0.0, 0.0), F("cushion", -4.5, 4.5, 0.0, 0.0), F("box", 8.5, -3.0, 0.0, 0.0),
                F("side", -9.0, -2.5, 0.0, 0.0), F("tyre", 5.5, -5.0, 0.0, 0.0) },
            new[] { F("rtable", -5.0, 1.0, 0.0, 0.0), F("chair", -5.0, 2.4, 180.0, 0.0), F("trash", 8.5, 0.5, 0.0, 0.0), F("chair", 1.0, -1.5, 0.0, 0.0),
                F("box", 9.0, -3.5, 0.0, 0.0), F("chair", -6.4, 1.0, 90.0, 0.0), F("cushion", -2.0, 6.0, 0.0, 0.0), F("chair", 3.0, 1.5, 0.0, 0.0),
                F("box", -8.0, -3.5, 0.0, 0.0), F("micro", 2.5, 5.0, 0.0, 1.05) },
            new[] { F("bed", -1.0, 0.5, 90.0, 0.0), F("cushion", 5.5, 1.5, 0.0, 0.0), F("box", 8.0, 4.0, 0.0, 0.0), F("armchair", -9.0, 0.0, 0.0, 0.0),
                F("cushion", -3.0, -2.5, 0.0, 0.0), F("chair", 5.0, -1.0, 0.0, 0.0), F("basket", 0.5, 3.0, 0.0, 0.0), F("box", -9.5, -5.5, 0.0, 0.0),
                F("box", 6.5, 3.0, 0.0, 0.0), F("cushion", -2.5, 3.5, 0.0, 0.0) },
            new[] { F("tub", -1.5, 1.5, 0.0, 0.0), F("basket", 1.5, -1.0, 0.0, 0.0), F("towels", 4.5, 0.0, 0.0, 0.0), F("chair", -4.0, -2.0, 0.0, 0.0),
                F("basket", 6.0, -3.5, 0.0, 0.0), F("box", -8.0, -3.0, 0.0, 0.0), F("towels", -3.0, 4.5, 0.0, 0.0), F("chair", 0.0, 4.5, 0.0, 0.0),
                F("box", 3.0, 2.0, 0.0, 0.0), F("basket", -6.0, 0.0, 0.0, 0.0) },
            new[] { F("sofa", 0.0, 2.0, 0.0, 0.0), F("armchair", 4.0, 0.0, 20.0, 0.0), F("ctable", 0.0, -0.5, 0.0, 0.0), F("loveseat", 6.5, -2.5, 0.0, 0.0),
                F("bookcase", -1.0, -6.8, 0.0, 0.0), F("side", 7.5, 1.5, 0.0, 0.0), F("lamp", -10.5, -4.0, 0.0, 0.0), F("armchair", -2.5, 4.0, 180.0, 0.0),
                F("cushion", 2.5, -3.0, 0.0, 0.0), F("tvcab", 8.0, -6.8, 0.0, 0.0) },
            new[] { F("rtable", -6.0, 2.5, 0.0, 0.0), F("chair", -6.0, 3.9, 180.0, 0.0), F("box", 3.0, 3.0, 0.0, 0.0), F("armchair", 9.0, 2.0, 180.0, 0.0),
                F("chair", -4.0, -4.5, 0.0, 0.0), F("box", 9.0, 5.5, 0.0, 0.0), F("cushion", 0.0, 3.5, 0.0, 0.0), F("lamp", 5.0, 5.5, 0.0, 0.0),
                F("box", -9.0, 5.5, 0.0, 0.0), F("side", 2.5, -4.5, 0.0, 0.0) },
            new[] { F("crate", -2.0, 0.5, 0.0, 0.0), F("box", 2.0, -3.0, 0.0, 0.0), F("armchair", 3.5, 1.0, 0.0, 0.0), F("crate", -9.0, 0.5, 0.0, 0.0),
                F("box", 6.0, 6.5, 0.0, 0.0), F("cushion", -5.0, 3.5, 0.0, 0.0), F("lamp", 2.0, 5.5, 0.0, 0.0), F("box", 9.5, 1.0, 0.0, 0.0),
                F("crate", -3.0, -5.0, 0.0, 0.0), F("box", -8.0, -2.0, 0.0, 0.0) },
        };

        static object[] F(string kind, double x, double z, double yaw, double lift) => new object[] { kind, x, z, yaw, lift };

        static Rgba Col(double r, double g, double b) => new Rgba((float)r, (float)g, (float)b);

        static void K(string key, string name, Vector3 size, double mass, double lift = 0.0, double? burn = null, bool sink = false,
            bool tall = false, bool grab = false, string? model = null, Rgba? color = null) =>
            Kinds[key] = new LavaKind(name, size, mass, lift, burn, sink, tall, grab, model, color);

        static LavaRules()
        {
            K("sofa", "Sofa", new Vector3(2.2f, 0.5f, 0.95f), 35.0, lift: 450.0, model: "furniture/loungeSofaLong", color: Col(0.35, 0.5, 0.78));
            K("loveseat", "Loveseat", new Vector3(1.5f, 0.5f, 0.9f), 25.0, lift: 330.0, model: "furniture/loungeSofa", color: Col(0.75, 0.4, 0.35));
            K("armchair", "Armchair", new Vector3(0.95f, 0.5f, 0.9f), 14.0, lift: 200.0, burn: 12.0, grab: true, model: "furniture/loungeChair", color: Col(0.6, 0.55, 0.4));
            K("ctable", "Coffee table", new Vector3(1.3f, 0.45f, 0.75f), 10.0, lift: 150.0, burn: 8.0, model: "furniture/table", color: LavaBuild.Wood);
            K("tvcab", "TV cabinet", new Vector3(1.6f, 0.55f, 0.5f), 50.0, sink: true, model: "furniture/cabinetTelevision", color: LavaBuild.DarkWood);
            K("bookcase", "Bookcase", new Vector3(1.2f, 1.9f, 0.4f), 40.0, lift: 250.0, burn: 22.0, tall: true, model: "furniture/bookcaseOpen", color: LavaBuild.Wood);
            K("lamp", "Floor lamp", new Vector3(0.35f, 1.6f, 0.35f), 5.0, lift: 40.0, tall: true, grab: true, model: "furniture/lampRoundFloor", color: LavaBuild.White);
            K("side", "Side table", new Vector3(0.55f, 0.5f, 0.55f), 6.0, lift: 90.0, burn: 9.0, grab: true, model: "furniture/sideTable", color: LavaBuild.Wood);
            K("chair", "Chair", new Vector3(0.5f, 0.85f, 0.5f), 6.0, lift: 90.0, burn: 10.0, grab: true, model: "furniture/chair", color: LavaBuild.Wood);
            K("cushion", "Beanbag", new Vector3(0.7f, 0.3f, 0.7f), 3.0, lift: 90.0, grab: true, color: Col(0.9, 0.6, 0.3));
            K("fridge", "Fridge", new Vector3(0.8f, 1.8f, 0.75f), 100.0, sink: true, model: "furniture/kitchenFridge", color: LavaBuild.White);
            K("rtable", "Kitchen table", new Vector3(1.2f, 0.75f, 1.2f), 15.0, lift: 220.0, burn: 14.0, model: "furniture/tableRound", color: LavaBuild.Wood);
            K("micro", "Microwave", new Vector3(0.5f, 0.3f, 0.38f), 4.0, lift: 25.0, grab: true, model: "furniture/kitchenMicrowave", color: LavaBuild.White);
            K("trash", "Trash can", new Vector3(0.45f, 0.7f, 0.45f), 4.0, lift: 50.0, grab: true, model: "furniture/trashcan", color: Col(0.5, 0.55, 0.5));
            K("box", "Box", new Vector3(0.6f, 0.5f, 0.6f), 3.0, lift: 60.0, burn: 7.0, grab: true, model: "furniture/cardboardBoxClosed", color: Col(0.75, 0.6, 0.4));
            K("tub", "Bathtub", new Vector3(1.8f, 0.6f, 0.85f), 60.0, lift: 600.0, model: "furniture/bathtub", color: LavaBuild.White);
            K("washer", "Washer", new Vector3(0.75f, 0.9f, 0.7f), 80.0, sink: true, model: "furniture/washer", color: LavaBuild.White);
            K("bed", "Bed", new Vector3(1.0f, 0.5f, 2.0f), 40.0, lift: 450.0, model: "furniture/bedSingle", color: Col(0.5, 0.6, 0.85));
            K("basket", "Laundry basket", new Vector3(0.6f, 0.45f, 0.45f), 3.0, lift: 60.0, grab: true, model: "furniture/cardboardBoxOpen", color: Col(0.85, 0.85, 0.9));
            K("towels", "Towels", new Vector3(0.5f, 0.35f, 0.4f), 3.0, lift: 50.0, grab: true, color: Col(0.4, 0.75, 0.85));
            K("tyre", "Tyre", new Vector3(0.75f, 0.3f, 0.75f), 8.0, lift: 120.0, grab: true, color: Col(0.12, 0.12, 0.13));
            K("crate", "Crate", new Vector3(0.8f, 0.6f, 0.8f), 9.0, lift: 140.0, burn: 11.0, color: Col(0.62, 0.46, 0.28));
        }

        /// <summary>game.gd:1599-1610 _spawn_floor</summary>
        public void SpawnFloor(int k)
        {
            if (k >= LavaBuild.NF || FurnDone.Has(k))
                return;
            FurnDone[k] = true;
            int want = new[] { 4, 6, 8, 10 }[Tier(Headcount())];
            var lay = Furn[Tower.Order[k]];
            int n = Math.Min(want, lay.Length);
            for (int i = 0; i < n; i++)
            {
                var l = lay[i];
                if (FurnBlocked(k, l))
                    continue;
                SpawnPiece((string)l[0], new Vector3((float)(double)l[1], (float)(LavaBuild.B(k) + (double)l[4]), (float)(double)l[2]), (double)l[3], k);
            }
        }

        /// <summary>game.gd:1613-1635 _furn_blocked (L = a FURN row)</summary>
        public bool FurnBlocked(int k, object[] l)
        {
            Vector3 s = Kinds[(string)l[0]].Size;
            double lx = (double)l[1], lz = (double)l[2], lift = (double)l[4];
            double r = Math.Max(s.X, s.Z) * 0.5 + 0.1;
            var at = new Rect2((float)(lx - r), (float)(lz - r), (float)(r * 2.0), (float)(r * 2.0));
            foreach (var f in Tower.Fixtures)
            {
                if (f.K != k)
                    continue;
                Vector3 fs = f.S, fp = f.P;
                if ((double)fp.Y - fs.Y > LavaBuild.B(k) + lift + s.Y + 0.3)
                    continue;   // high up: it goes under it
                if (at.Intersects(new Rect2((float)(fp.X - fs.X * 0.5), (float)(fp.Z - fs.Z * 0.5), fs.X, fs.Z)))
                    return true;
            }
            if (k > 0)
                foreach (var h in Tower.Holes[k - 1])
                    if (at.Intersects(new Rect2((float)(h[0] - h[2] * 0.5 - 0.3), (float)(h[1] - h[3] * 0.5 - 0.3), (float)(h[2] + 0.6), (float)(h[3] + 0.6))))
                        return true;
            if (Tower.TowerSeed != 0)
            {
                foreach (var c in Tower.Climbs)
                {
                    Aabb cb = c.Box;
                    if (c.K == k && cb.Position.Y < LavaBuild.B(k) + lift + s.Y + 1.0
                        && at.Intersects(new Rect2((float)(cb.Position.X - 0.3), (float)(cb.Position.Z - 0.3), (float)(cb.Size.X + 0.6), (float)(cb.Size.Z + 0.6))))
                        return true;
                }
            }
            return false;
        }

        /// <summary>game.gd:1638-1642 _clear_pieces</summary>
        public void ClearPieces()
        {
            foreach (var pc in Pieces)
                if (!pc.E.Dead)
                    Despawn(pc.E.Eid);
            Pieces.Clear();
        }

        /// <summary>game.gd:1645-1680 _spawn_piece: mode.gd furniture() = Spawn(d.name, pos, d.mass, ZERO,
        /// yaw: get_euler().y of Basis(UP, deg_to_rad(yaw)), bx/bz of that basis); layer 1 | FURN_LAYER; a sinker frozen.</summary>
        public LavaPiece SpawnPiece(string kind, Vector3 lp, double yaw, int k = 0)
        {
            var d = Kinds[kind];
            Vector3 s = d.Size;
            var pos = new Vector3(lp.X, (float)(s.Y * 0.5 + 0.02 + lp.Y), lp.Z);
            // (the look: data / model / nograb / fx are engine side)
            // Basis(Vector3.UP, angle): Godot takes the angle as real_t and uses cosf / sinf.
            float a = (float)GdMath.DegToRad(yaw);
            float sn = MathF.Sin(a), cs = MathF.Cos(a);
            var bx = new Vector3(cs, 0f, -sn);
            var bz = new Vector3(sn, 0f, cs);
            double ey = (sn == 0f && cs == 1f) ? 0.0 : MathF.Atan2(sn, cs);
            var e = Spawn(d.Name, pos, d.Mass, Vector3.Zero, ey, bx, bz);
            e.CollisionLayer = 1 | FurnLayer;
            bool sink = d.Sink;
            if (sink)
                e.Frozen = true;
            else
                e.CanSleep = false;
            if (d.Burn.HasValue)
                e.Health = 0.0;
            var pc = new LavaPiece
            {
                E = e, K = kind, S = s, Lift = d.Lift, Sink = sink, B = 0.0, Burn = d.Burn ?? 0.0,
                Wet = false, Tipped = false, WetT = -1.0, F = k,
            };
            Pieces.Add(pc);
            PeakPieces = Math.Max(PeakPieces, Pieces.Count);
            return pc;
        }

        /// <summary>game.gd:1979-2003 _pieces_tick</summary>
        public void PiecesTick(double dt)
        {
            for (int i = Pieces.Count - 1; i >= 0; i--)
            {
                var pc = Pieces[i];
                var e = pc.E;
                if (e.Dead)
                {
                    Pieces.RemoveAt(i);
                    continue;
                }
                if (pc.Sink)
                    SinkTick(pc, dt);
                else
                {
                    FloatTick(pc, dt);
                    // rising into the ceiling: nobody fits on it any more, it goes
                    if (pc.Wet)
                    {
                        double top = TopOfPiece(pc);
                        int f = LavaBuild.FloorOf(e.Pos.Y - 0.5);
                        if (top > f * LavaBuild.FH + Squeeze && LavaY > f * LavaBuild.FH + 1.0 && f < LavaBuild.NF)
                        {
                            Fx("steam", e.Pos, 1.0);
                            Despawn(e.Eid);
                            Pieces.RemoveAt(i);
                            continue;
                        }
                    }
                }
                if (pc.Burn > 0.0)
                    BurnTick(pc, dt);
                if (e.Pos.Y < LavaY - 3.0 || e.Pos.Y < -8.0)
                {
                    Despawn(e.Eid);
                    Pieces.RemoveAt(i);
                }
            }
        }

        /// <summary>Transform3D * v: basis rows dotted with v (float), plus the origin.</summary>
        static Vector3 Xform(LavaBody e, Vector3 v) => new Vector3(
            e.BX.X * v.X + e.BY.X * v.Y + e.BZ.X * v.Z + e.Pos.X,
            e.BX.Y * v.X + e.BY.Y * v.Y + e.BZ.Y * v.Z + e.Pos.Y,
            e.BX.Z * v.X + e.BY.Z * v.Y + e.BZ.Z * v.Z + e.Pos.Z);

        /// <summary>game.gd:2006-2044 _float_tick (a tall kind's first push: two G.RandfRange draws)</summary>
        public void FloatTick(LavaPiece pc, double dt)
        {
            var e = pc.E;
            Vector3 s = pc.S;
            Vector3 com = e.Pos;
            double per = pc.Lift * 9.8 / 9.0;
            double tot = 0.0;
            for (int i = 0; i < 9; i++)
            {
                Vector3 lp = Vector3.Zero;
                if (i < 8)
                    lp = new Vector3(((i & 1) != 0 ? 1f : -1f) * s.X, ((i & 2) != 0 ? 1f : -1f) * s.Y, ((i & 4) != 0 ? 1f : -1f) * s.Z) * 0.45f;
                Vector3 wp = Xform(e, lp);
                double sub = GdMath.Clamp((LavaY - wp.Y) / Ramp, 0.0, 1.0);
                if (sub <= 0.0)
                    continue;
                tot += sub;
                Vector3 r = wp - com;
                Vector3 vp = e.LinearVelocity + e.AngularVelocity.Cross(r);
                Force(e, GdVec.Up * (float)(per * sub - vp.Y * e.Mass * 0.7 * sub), r);
            }
            double frac = tot / 9.0;
            bool wet = frac > 0.01;
            double k = Math.Min(frac * 3.0, 1.0);
            e.LinearDamp = GdMath.Lerp(0.1, 2.5, k);
            e.AngularDamp = GdMath.Lerp(0.6, 2.2, k);
            if (wet)
            {
                if (!pc.Wet)
                    pc.WetT = Clock;
                if (frac > 0.08 && !pc.Pushed)
                {
                    pc.Pushed = true;
                    if (Kinds[pc.K].Tall)
                    {
                        double x = G.RandfRange(-1, 1);
                        double z = G.RandfRange(-1, 1);
                        Vector3 side = new Vector3((float)x, 0f, (float)z).Normalized();
                        TorqueImpulse(e, side * (float)e.Mass * 1.2f);
                    }
                }
                var off = new Vector3(com.X, 0f, com.Z);
                Vector3 cur = off.LengthGd() > 0.5 ? GdVec.Up.Cross(off).Normalized() * (float)Current : Vector3.Zero;
                var hv = new Vector3(e.LinearVelocity.X, 0f, e.LinearVelocity.Z);
                CentralForce(e, (cur - hv) * (float)e.Mass * 1.2f * (float)k);
            }
            pc.Wet = wet;
            if (!pc.Tipped && e.BY.Dot(GdVec.Up) < 0.5)
                pc.Tipped = true;
        }

        /// <summary>game.gd:2047-2061 _sink_tick</summary>
        public void SinkTick(LavaPiece pc, double dt)
        {
            var e = pc.E;
            Vector3 s = pc.S;
            double bas = e.Pos.Y - s.Y * 0.5;
            double depth = LavaY - bas;
            if (depth <= 0.0)
            {
                pc.Wet = false;
                return;
            }
            if (!pc.Wet)
            {
                pc.Wet = true;
                pc.WetT = Clock;
            }
            double y = e.Pos.Y - SinkK * GdMath.Clamp(depth / s.Y, 0.08, 1.0) * dt;
            e.Pos = new Vector3(e.Pos.X, (float)y, e.Pos.Z);
            if (e.Pos.Y + s.Y * 0.5 < LavaY - 0.2)
            {
                Fx("steam", new Vector3(e.Pos.X, (float)(LavaY + 0.1), e.Pos.Z), 1.2);
                Despawn(e.Eid);
            }
        }

        /// <summary>game.gd:2064-2074 _burn_tick</summary>
        public void BurnTick(LavaPiece pc, double dt)
        {
            var e = pc.E;
            if (pc.Wet && (Clock >= Grace || Lab == "lava_float"))
            {
                double f = (LavaY - LavaBuild.FloorOf(LavaY) * LavaBuild.FH < 0.2 && Lab == "lava_float" && LavaY < 0.2) ? 0.25 : 1.0;
                pc.B = Math.Min(1.0, pc.B + dt / pc.Burn * f);
            }
            if (pc.B <= 0.0)
                return;
            e.Health = GdMath.Clamp(0.2 + pc.B * 0.8, 0.0, 1.0);
            e.State = pc.B < 0.6 ? 1 : 2;
            if (pc.B >= 1.0)
            {
                Fx("fire", e.Pos, 1.0);
                Shatter(e);
            }
        }

        /// <summary>game.gd:2077-2081 _piece_of</summary>
        public LavaPiece? PieceOf(object? e)
        {
            foreach (var pc in Pieces)
                if (ReferenceEquals(pc.E, e))
                    return pc;
            return null;
        }

        /// <summary>game.gd:2084-2088 top_of_piece</summary>
        public static double TopOfPiece(LavaPiece pc)
        {
            var e = pc.E;
            Vector3 h = pc.S * 0.5f;
            return (double)e.Pos.Y + Math.Abs(e.BX.Y) * (double)h.X + Math.Abs(e.BY.Y) * (double)h.Y + Math.Abs(e.BZ.Y) * (double)h.Z;
        }

        /// <summary>game.gd:2682-2689 lava_amb_db: the ambience level at d metres over the lava.</summary>
        public static double LavaAmbDb(double d)
        {
            if (d <= 0.0)
                return -4.0;
            if (d <= 12.0)
                return -4.0 - 30.0 * Math.Pow(d / 12.0, 0.7);
            return Math.Max(-80.0, -34.0 - (d - 12.0) * 3.0);
        }
    }
}
