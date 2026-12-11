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
            throw new System.NotImplementedException();
        }

        /// <summary>court.gd:42-44: the hedge jump (ramp, lip, hedge) and Dad's van's path across Elm St.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
            => new List<(Vector2, Vector2)> { (V(RampX.X, -100), V(HedgeX + 1.0, -100)), (V(2, -44), V(15, -44)) };

        static bool InCreek(Vector2 p) => throw new System.NotImplementedException();
        public override bool IsWater(Vector2 p) => throw new System.NotImplementedException();
        public override bool NoGrass(Vector2 p) => throw new System.NotImplementedException();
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
            throw new System.NotImplementedException();
        }

        static bool InPool(Vector2 p) => throw new System.NotImplementedException();
        public override bool IsWater(Vector2 p) => throw new System.NotImplementedException();
        public override bool NoGrass(Vector2 p) => throw new System.NotImplementedException();

        /// <summary>alley.gd:289-299: CPUs wait at the garage while its doors are down (or about to come down).</summary>
        public override bool BotHold(Vector2 p)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>alley.gd:302-304: the garbage truck, the bins down Garbage Day Alley, the garage doors.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway() => throw new System.NotImplementedException();

        public override List<(Vector2 C, double R)> Obstacles() => throw new System.NotImplementedException();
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
            throw new System.NotImplementedException();
        }

        /// <summary>park.gd:63-78 nat: the hill, the whoops on Sledding Hill and the pond, before the road is pressed in.</summary>
        public static double Nat(double x, double z)
        {
            throw new System.NotImplementedException();
        }

        static int Idx(int ix, int iz) => throw new System.NotImplementedException();

        /// <summary>park.gd:85-139 _make_ground.</summary>
        void MakeGround()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>park.gd:143-156 _roller: BMX rollers, humps across the trail.</summary>
        double Roller(Vector2 p)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>park.gd:160-165 prof_at: the road height s metres along the lap.</summary>
        public double ProfAt(double s)
        {
            throw new System.NotImplementedException();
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
            throw new System.NotImplementedException();
        }

        /// <summary>park.gd:195-204 ground_h: bilinear over the heightmap.</summary>
        public override double GroundH(Vector2 p)
        {
            throw new System.NotImplementedException();
        }

        public override bool IsWater(Vector2 p) => throw new System.NotImplementedException();

        /// <summary>park.gd:498-499: the duck pond jump ramp and the mower's run.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
            => new List<(Vector2, Vector2)> { (RampTop - JumpDir * 6.0f, RampTop), (MowerA, MowerB) };
    }
}
