using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>P4-KART-04: the three original tracks' data and ground (court.gd, alley.gd, park.gd define() and
    /// queries). Their moving hazards (Dad's van, the garage doors, the mower) are the server's: Unity.</summary>
    public static partial class KartTracks
    {
        public static readonly string[] Ids = { "court", "park", "alley", "beach", "jungle", "factory", "harbour", "snow", "neon", "haunted", "volcano", "space" };

        /// <summary>A new track of this id, set up (define, cum, lap_len, auto pads); null for an unknown id.</summary>
        public static KartTrack? Make(string id)
        {
            KartTrack? t = id switch
            {
                "court" => new CourtTrack(), "park" => new ParkTrack(), "alley" => new AlleyTrack(),
                "beach" => new BeachTrack(), "jungle" => new JungleTrack(), "factory" => new FactoryTrack(),
                "harbour" => new HarbourTrack(), "snow" => new SnowTrack(), "neon" => new NeonTrack(),
                "haunted" => new HauntedTrack(), "volcano" => new VolcanoTrack(), "space" => new SpaceTrack(),
                _ => null,
            };
            t?.Setup();
            return t;
        }
    }

    /// <summary>court.gd: MAPLE COURT.</summary>
    public sealed class CourtTrack : KartTrack
    {
        public static readonly Vector2 CreekZ = V(30.0, 38.0), RingC = V(8, -108), Trampoline = V(113, 8), RampX = V(84, 92);
        public const double RingR = 16.0, HedgeX = 95.5;

        protected override void Define()
        {
            Id = "court";
            Title = "MAPLE COURT";
            Blurb = "Maple Court: round the cul-de-sac, over the Hendersons' hedge. Shortcut through the backyard.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -30), V(0, -62) };
            Ring(Wp, RingC, RingR, 250.0, 220.0, 190.0, 160.0, 130.0, 100.0, 70.0, 40.0, 10.0);
            Wp.AddRange(new[] { V(44, -100), V(70, -100), V(110, -100), V(128, -88), V(132, -60),
                V(132, -30), V(132, 0), V(132, 26), V(132, 46), V(120, 60), V(82, 62),
                V(40, 62), V(10, 58), V(0, 42), V(0, 20) });
            Cps = new List<int> { 0, 2, 7, 13, 16, 23, 25 };
            BoxRows = new List<BoxRow> { R(0, 1, 0.75), R(12, 13, 0.6), R(16, 17, 0.5), R(22, 23, 0.55) };
            Shortcuts = new List<KartShortcut> { Sc("backyard", 6.0, 17, 23, 1.0, 0.35, 3,
                V(132, -6), V(122, 2), V(104, 14), V(96, 22), V(96, 46), V(88, 56), V(80, 62)) };
            RowCands = new List<RowCand> { C(0, 1, 0.75, 0), C(12, 13, 0.6, 0), C(16, 17, 0.5, 0), C(22, 23, 0.55, 0), C(17, 18, 0.55, 1), C(19, 20, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(1, 0.55, -1.0), P(13, 0.2, 1.0), P(17, 0.4, -1.0), P(18, 0.6, 1.0), P(22, 0.3, -1.0), P(23, 0.7, 1.0) };
            FallY = -1.6;
        }

        /// <summary>court.gd:42-44: the hedge jump (ramp, lip, hedge) and Dad's van's path across Elm St.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
            => new List<(Vector2, Vector2)> { (V(RampX.X, -100), V(HedgeX + 1.0, -100)), (V(2, -44), V(15, -44)) };

        static bool InCreek(Vector2 p) => p.Y > CreekZ.X && p.Y < CreekZ.Y;
        public override bool IsWater(Vector2 p) => InCreek(p);
        public override bool NoGrass(Vector2 p) => InCreek(p);
    }

    /// <summary>alley.gd: BACK ALLEY 500.</summary>
    public sealed class AlleyTrack : KartTrack
    {
        public static readonly Vector2 PoolLo = V(95.2, -40.0), PoolHi = V(102.0, -12.0), GarageC = V(34, -94),
            GarageDir = V(0.5547, -0.8321), Truck = V(93.6, -86.0);
        /// <summary>The garage doors' clock and how far up they are (alley.gd _door_t / _door_up: the server's).</summary>
        public double DoorT, DoorUp = 1.0;

        protected override void Define()
        {
            Id = "alley";
            Title = "BACK ALLEY 500";
            Blurb = "Back Alley 500: tight corners behind the houses. Time the garage doors; mind the pool.";
            W = 8.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -40), V(0, -76), V(46, -76), V(46, -112), V(96, -112),
                V(96, -52), V(82, -40), V(82, -14), V(96, -2), V(96, 34), V(64, 34),
                V(64, 60), V(28, 60), V(28, 34), V(0, 34) };
            Cps = new List<int> { 0, 2, 4, 6, 9, 11, 13 };
            BoxRows = new List<BoxRow> { R(0, 1, 0.6), R(4, 5, 0.45), R(9, 10, 0.5), R(12, 13, 0.5) };
            BoxN = 3;
            Shortcuts = new List<KartShortcut>
            {
                Sc("garage", 4.6, 2, 4, 1.0, 0.3, 0, V(26, -76), V(30, -88), V(38, -100), V(44, -106)),
                Sc("pool", 4.0, 6, 9, 1.0, 0.3, 0, V(95.5, -47), V(92.6, -38), V(92.6, -14), V(95.5, -6)),
            };
            RowCands = new List<RowCand> { C(0, 1, 0.6, 0), C(4, 5, 0.45, 0), C(9, 10, 0.5, 0), C(12, 13, 0.5, 0), C(2, 3, 0.3, -1), C(1, 2, 0.5, 0), C(10, 11, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.25, 1.0), P(1, 0.7, -1.0), P(3, 0.5, 1.0), P(5, 0.2, -1.0), P(5, 0.6, 1.0), P(8, 0.5, -1.0),
                P(10, 0.3, 1.0), P(10, 0.8, -1.0), P(11, 0.6, 1.0), P(13, 0.4, -1.0), P(15, 0.5, 1.0) };
            FallY = -1.1;
            Offroad = 0.55;
        }

        static bool InPool(Vector2 p) => p.X > PoolLo.X && p.X < PoolHi.X && p.Y > PoolLo.Y && p.Y < PoolHi.Y;
        public override bool IsWater(Vector2 p) => InPool(p);
        public override bool NoGrass(Vector2 p) => InPool(p);

        /// <summary>alley.gd:289-299: CPUs wait at the garage while its doors are down (or about to come down).</summary>
        public override bool BotHold(Vector2 p)
        {
            double cyc = GdMath.FPosMod(DoorT, 6.5);
            if (DoorUp > 0.95 && cyc < 3.4)
                return false;
            var rel = p - GarageC;
            double along = rel.Dot(GarageDir);
            double lat = Math.Abs(rel.Dot(new Vector2(-GarageDir.Y, GarageDir.X)));
            if (lat > 4.0)
                return false;
            return (along < -4.6 && along > -11.0) || (along > -4.0 && along < 3.6 && DoorUp < 0.95);
        }

        /// <summary>alley.gd:302-304: the garbage truck, the bins down Garbage Day Alley, the garage doors.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway() => new List<(Vector2, Vector2)>
        {
            (Truck, Truck), (Wp[5].Lerp(Wp[6], 0.5), Wp[5].Lerp(Wp[6], 0.8)), (GarageC - GarageDir * 4.3f, GarageC + GarageDir * 4.3f),
        };

        public override List<(Vector2 C, double R)> Obstacles() => new List<(Vector2, double)> { (Truck, 3.4) };
    }

    /// <summary>park.gd: PINECONE PARK, on a heightmap (the hill, Sledding Hill's whoops, the duck pond) with the road
    /// and the BMX trail pressed in.</summary>
    public sealed class ParkTrack : KartTrack
    {
        public const double Cell = 3.0, PondR = 8.5, WaterY = -0.7;
        public static readonly Vector2 Origin = V(-114.0, -186.0), Hill = V(-20, -112), Pond = V(79, 5),
            RampTop = V(80.6, -3.5), JumpDir = V(-0.22, 0.975), MowerA = V(60, -70), MowerB = V(96, -66);
        public const int NX = 86, NZ = 96;

        /// <summary>The heightmap, x fastest (PackedFloat32Array).</summary>
        public float[] H = new float[0];
        /// <summary>Road height every 2 m along the lap.</summary>
        public List<double> ProfTab = new List<double>();
        List<double> _cum = new List<double>();

        protected override void Define()
        {
            Id = "park";
            Title = "PINECONE PARK";
            Blurb = "Pinecone Park: hairpins up the hill, whoops down it. Boost the duck pond jump or swim.";
            W = 10.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -36), V(-6, -62), V(-28, -74), V(-58, -76),
                V(-73, -82), V(-77, -92), V(-70, -102), V(-48, -107), V(-16, -108),
                V(4, -118), V(14, -136), V(38, -144), V(62, -132), V(74, -110),
                V(70, -86), V(80, -62), V(78, -40), V(86, -20), V(97, 0), V(93, 22),
                V(72, 36), V(46, 38), V(30, 52), V(18, 60), V(6, 52), V(0, 30) };
            Cps = new List<int> { 0, 2, 8, 11, 14, 18, 22, 25 };
            BoxRows = new List<BoxRow> { R(0, 1, 0.7), R(9, 10, 0.3), R(16, 17, 0.5), R(22, 23, 0.2) };
            var bmx = Sc("bmx", 5.0, 3, 8, 0.8, 0.4, 0, V(-50, -76), V(-54, -84), V(-56, -94), V(-52, -106));
            bmx.Flat = true;
            var jump = Sc("jump", 6.0, 18, 21, 1.0, 0.0, -1, V(83, -16), RampTop, Pond + JumpDir * 13.0f, V(72, 32));
            jump.Flat = false;
            Shortcuts = new List<KartShortcut> { bmx, jump };
            RowCands = new List<RowCand> { C(0, 1, 0.7, 0), C(9, 10, 0.3, 0), C(16, 17, 0.5, 0), C(22, 23, 0.2, 0), C(2, 3, 0.5, 1), C(17, 18, 0.3, 1), C(12, 13, 0.5, 0), C(22, 23, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.4, 1.0), P(9, 0.5, -1.0), P(17, 0.4, 1.0), P(21, 0.5, -1.0), P(22, 0.6, 1.0) };
            FallY = WaterY - 0.4;
            Offroad = 0.6;
            MakeGround();
        }

        /// <summary>park.gd:63-78 nat: the hill, the whoops on Sledding Hill and the pond, before the road is pressed in.</summary>
        public static double Nat(double x, double z)
        {
            double dx = x - Hill.X;
            double dz = z - Hill.Y;
            double y = 11.0 * Math.Exp(-(dx * dx / (2.0 * 55.0 * 55.0) + dz * dz / (2.0 * 30.0 * 30.0)));
            double ex = x - 30.0;
            double ez = z + 140.0;
            y += 3.5 * Math.Exp(-(ex * ex + ez * ez) / (2.0 * 22.0 * 22.0));
            foreach (double wz in new[] { -120.0, -97.0, -74.0, -51.0 })
            {
                double d = z - wz;
                y += 0.9 * Math.Exp(-d * d / (2.0 * 4.0 * 4.0)) * GdMath.Clamp(1.0 - Math.Abs(x - 76.0) / 25.0, 0.0, 1.0);
            }
            double pd = new Vector2((float)x, (float)z).DistanceTo(Pond);
            if (pd < PondR + 6.0)
                y -= 2.6 * (1.0 - GdMath.SmoothStep(PondR - 3.0, PondR + 6.0, pd));
            y += 0.35 * Math.Sin(x * 0.07 + 1.3) * Math.Sin(z * 0.06);
            return y;
        }

        static int Idx(int ix, int iz) => iz * NX + ix;

        /// <summary>park.gd:85-139 _make_ground.</summary>
        void MakeGround()
        {
            H = new float[NX * NZ];
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                    H[Idx(ix, iz)] = (float)Nat(Origin.X + ix * Cell, Origin.Y + iz * Cell);
            int n = Wp.Count;
            _cum = new List<double> { 0.0 };
            for (int i = 0; i < n; i++)
                _cum.Add(_cum[i] + Wp[i].DistanceTo(Wp[(i + 1) % n]));
            double L = _cum[n];
            var raw = new List<double>();
            int k = 0;
            while (k * 2.0 < L)
            {
                var p = AtS(k * 2.0);
                raw.Add(Nat(p.X, p.Y));
                k++;
            }
            ProfTab = new List<double>(new double[raw.Count]);
            for (int j = 0; j < raw.Count; j++)
            {
                double acc = 0.0;
                for (int o = -4; o < 5; o++)
                    acc += raw[(int)GdMath.PosMod(j + o, raw.Count)];
                ProfTab[j] = Math.Max(acc / 9.0, 0.2);
            }
            for (int j = -14; j < 14; j++)
                ProfTab[(int)GdMath.PosMod(j, raw.Count)] = ProfTab[0];
            var best = new float[NX * NZ];
            for (int i = 0; i < best.Length; i++) best[i] = 1e9f;
            var want = new float[NX * NZ];
            var segs = new List<(Vector2 A, Vector2 B, double S0, double S1, double Hw, bool Road)>();
            for (int i = 0; i < n; i++)
                segs.Add((Wp[i], Wp[(i + 1) % n], _cum[i], _cum[i + 1], W * 0.5, true));
            foreach (var sc in Shortcuts)
            {
                if (sc.Flat != true)
                    continue;
                var pts = sc.Pts;
                var hs = new List<double>();
                foreach (var q in pts)
                    hs.Add(RoadHNear(q));
                for (int i = 0; i < pts.Count - 1; i++)
                    segs.Add((pts[i], pts[i + 1], hs[i], hs[i + 1], sc.W * 0.5, false));
            }
            foreach (var s in segs)
            {
                var a = s.A;
                var b = s.B;
                double reach = s.Hw + 12.0;
                int x0 = Math.Max(0, (int)Math.Floor((Math.Min(a.X, b.X) - reach - Origin.X) / Cell));
                int x1 = Math.Min(NX - 1, (int)Math.Ceiling((Math.Max(a.X, b.X) + reach - Origin.X) / Cell));
                int z0 = Math.Max(0, (int)Math.Floor((Math.Min(a.Y, b.Y) - reach - Origin.Y) / Cell));
                int z1 = Math.Min(NZ - 1, (int)Math.Ceiling((Math.Max(a.Y, b.Y) + reach - Origin.Y) / Cell));
                for (int iz = z0; iz <= z1; iz++)
                    for (int ix = x0; ix <= x1; ix++)
                    {
                        var p = new Vector2((float)(Origin.X + ix * Cell), (float)(Origin.Y + iz * Cell));
                        var r = Seg(p, a, b);
                        int kk = Idx(ix, iz);
                        double d = r.D - s.Hw;
                        if (d < best[kk])
                        {
                            best[kk] = (float)d;
                            want[kk] = (float)(s.Road ? ProfAt(GdMath.Lerp(s.S0, s.S1, r.T)) : GdMath.Lerp(s.S0, s.S1, r.T) + Roller(p));
                        }
                    }
            }
            for (int kk = 0; kk < NX * NZ; kk++)
                if (best[kk] < 12.0)
                    H[kk] = (float)GdMath.Lerp(want[kk], H[kk], GdMath.SmoothStep(3.2, 12.0, best[kk]));
        }

        /// <summary>park.gd:143-156 _roller: BMX rollers, humps across the trail.</summary>
        double Roller(Vector2 p)
        {
            var pts = Shortcuts[0].Pts;
            double y = 0.0;
            foreach (var (i0, t) in new[] { (1, 0.3), (1, 0.9), (2, 0.55) })
            {
                Vector2 a = pts[i0], b = pts[i0 + 1];
                var c = a.Lerp(b, t);
                var d = (b - a).Normalized();
                double along = (p - c).Dot(d);
                double lat = Math.Abs((p - c).Dot(new Vector2(-d.Y, d.X)));
                if (lat < Shortcuts[0].W * 0.5 + 2.0)
                    y += 0.7 * Math.Exp(-along * along / (2.0 * 2.2 * 2.2));
            }
            return y;
        }

        /// <summary>park.gd:160-165 prof_at: the road height s metres along the lap.</summary>
        public double ProfAt(double s)
        {
            int n = ProfTab.Count;
            double f = GdMath.FPosMod(s, _cum[Wp.Count]) / 2.0;
            int j = (int)Math.Floor(f);
            return GdMath.Lerp(ProfTab[j % n], ProfTab[(j + 1) % n], f - j);
        }

        /// <summary>park.gd:169-176 _at_s: the point s metres along the lap.</summary>
        Vector2 AtS(double s)
        {
            int n = Wp.Count;
            int j = 0;
            while (j < n - 1 && _cum[j + 1] <= s)
                j++;
            Vector2 a = Wp[j], b = Wp[(j + 1) % n];
            return a.Lerp(b, GdMath.Clamp((s - _cum[j]) / Math.Max(a.DistanceTo(b), 0.001), 0.0, 1.0));
        }

        double RoadHNear(Vector2 p)
        {
            var rd = RoadDist(p);
            int i = rd.I;
            double t = Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T;
            double rh = ProfAt(GdMath.Lerp(_cum[i], _cum[i + 1], t));
            return GdMath.Lerp(rh, Math.Max(Nat(p.X, p.Y), 0.2), GdMath.SmoothStep(W * 0.5, W * 0.5 + 8.0, rd.D));
        }

        /// <summary>park.gd:195-204 ground_h: bilinear over the heightmap.</summary>
        public override double GroundH(Vector2 p)
        {
            double fx = ((double)p.X - Origin.X) / Cell;   // (GDScript: double; float - float would stay 32-bit here)
            double fz = ((double)p.Y - Origin.Y) / Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, NX - 2);
            int iz = Math.Clamp((int)Math.Floor(fz), 0, NZ - 2);
            double tx = GdMath.Clamp(fx - ix, 0.0, 1.0);
            double tz = GdMath.Clamp(fz - iz, 0.0, 1.0);
            double a = GdMath.Lerp(H[Idx(ix, iz)], H[Idx(ix + 1, iz)], tx);
            double b = GdMath.Lerp(H[Idx(ix, iz + 1)], H[Idx(ix + 1, iz + 1)], tx);
            return GdMath.Lerp(a, b, tz);
        }

        public override bool IsWater(Vector2 p) => p.DistanceTo(Pond) < PondR;

        /// <summary>park.gd:498-499: the duck pond jump ramp and the mower's run.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
            => new List<(Vector2, Vector2)> { (RampTop - JumpDir * 6.0f, RampTop), (MowerA, MowerB) };
    }
}
