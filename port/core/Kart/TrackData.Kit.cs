using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// P4-KART-03: kit.gd's data side (:16-47, :280-283, :368-370, :411-436) and the nine kit tracks' define()
    /// (beach, jungle, factory, harbour, snow, neon, haunted, volcano, space). Every kit track is flat (ground 0);
    /// water / lava is Rect2 holes in the ground; crossers are frozen props sliding across the road and back (their
    /// motion is the server's: Unity), and the box rows keep clear of their paths.
    /// </summary>
    public abstract class KitTrack : KartTrack
    {
        public List<Rect2> Water = new List<Rect2>();
        public bool Lava;
        public double Margin = 70.0;
        public List<KartCrosser> Crossers = new List<KartCrosser>();
        public List<Rect2> NoScenery = new List<Rect2>();

        public override bool IsWater(Vector2 p)
        {
            throw new System.NotImplementedException();
        }

        public override bool NoGrass(Vector2 p) => throw new System.NotImplementedException();

        /// <summary>kit.gd:37-45 extent: the course's bounding rect (waypoints and shortcuts).</summary>
        public Rect2 Extent()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>kit.gd:280-283 pad_at: a pad t of the way along segment i.</summary>
        protected KartPad PadAt(int i, double t)
        {
            throw new System.NotImplementedException();
        }

        static readonly Rgba Grey = new Rgba(0.6f, 0.6f, 0.6f);

        /// <summary>kit.gd:368-370 add_crosser.</summary>
        protected void AddCrosser(string model, Vector3 size, Vector2 a, Vector2 b, double yaw, double wait = 3.0, double move = 2.0,
            string snd = "", double t0 = 0.0, Rgba? color = null)
            => Crossers.Add(new KartCrosser { A = a, B = b, Yaw = yaw, Wait = wait, Move = move, T = t0, Size = size, Model = model, Snd = snd, Color = color ?? Grey });

        /// <summary>kit.gd:411-416 crosser_keep: box rows stay clear of the crossers' paths.</summary>
        protected List<(Vector2 A, Vector2 B)> CrosserKeep()
        {
            throw new System.NotImplementedException();
        }

        public override List<(Vector2 A, Vector2 B)> KeepAway() => throw new System.NotImplementedException();

        protected static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        protected static Rgba Col(double r, double g, double b) => new Rgba((float)r, (float)g, (float)b);
        protected static Rect2 Rc(Vector2 pos, Vector2 size) => new Rect2(pos, size);
    }

    /// <summary>beach.gd: SUNNY BOARDWALK.</summary>
    public sealed class BeachTrack : KitTrack
    {
        public static readonly Rect2 Lagoon = new Rect2(V(96, -70), V(22, 18));
        public const double SeaX = 196.0;

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>jungle.gd: JUNGLE RUINS.</summary>
    public sealed class JungleTrack : KitTrack
    {
        public static readonly Vector2 Pyramid = V(74, -60);
        public static readonly Rect2 Court = new Rect2(V(38, -16), V(26, 30));
        static readonly Rgba Ruin = Col(0.58, 0.56, 0.5);

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>factory.gd: GIZMO WORKS.</summary>
    public sealed class FactoryTrack : KitTrack
    {
        static readonly Rgba Hazard = Col(0.95, 0.75, 0.1);

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>harbour.gd: PIRATE COVE.</summary>
    public sealed class HarbourTrack : KitTrack
    {
        public static readonly Rect2 Bay = new Rect2(V(22, -112), V(78, 92)), Channel = new Rect2(V(62, -20), V(12, 90));

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>snow.gd: FROSTBITE PASS.</summary>
    public sealed class SnowTrack : KitTrack
    {
        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>neon.gd: NEON CITY.</summary>
    public sealed class NeonTrack : KitTrack
    {
        public static readonly Vector2 RingC = V(84, -110);
        public const double RingR = 16.0;

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>haunted.gd: GHOUL MANOR.</summary>
    public sealed class HauntedTrack : KitTrack
    {
        public static readonly Vector2 Mansion = V(-48, -88);
        public static readonly Rect2 Graves = new Rect2(V(-30, -40), V(26, 30));

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>volcano.gd: MOUNT KABOOM (laid out small, scaled up by S).</summary>
    public sealed class VolcanoTrack : KitTrack
    {
        public const double S = 1.15, Channel = 3.4;
        public static readonly Vector2 RampZ = V(-8.0, 1.0);
        static readonly Rgba Rock = Col(0.2, 0.18, 0.18);

        protected override void Define()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>volcano.gd:46-48: the boulder's path, and the ramp, the channel and its landing.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            throw new System.NotImplementedException();
        }
    }

    /// <summary>space.gd: STAR STATION.</summary>
    public sealed class SpaceTrack : KitTrack
    {
        protected override void Define()
        {
            throw new System.NotImplementedException();
        }
    }
}
