using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>A unit (sim.gd:25-50 class Unit). Position = its feet (x, y).</summary>
    public sealed class Unit
    {
        public int Id;
        public int Squad;
        /// <summary>Index in its squad.</summary>
        public int Slot;
        public string Name = "";
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public bool Ground = true;
        public int Facing = 1;
        public int Hp = 100;
        public bool Alive = true;
        public bool Walking;
        public bool Jet;
        public double Fuel;
        /// <summary>Knocked by a blast this flight (bounces on landing).</summary>
        public bool Flew;
        /// <summary>Seconds standing still on the ground.</summary>
        public double RestT;
        /// <summary>Damage taken this turn.</summary>
        public int DmgTurn;
        public bool Drowned;

        /// <summary>sim.gd:45-46 center(): Vector2(x, y + CENTER_Y) (float32).</summary>
        public Vector2 Center() => throw new System.NotImplementedException();

        /// <summary>sim.gd:48-49 at_rest().</summary>
        public bool AtRest() => throw new System.NotImplementedException();
    }

    /// <summary>A projectile (sim.gd:52-66 class Shot).</summary>
    public sealed class Shot
    {
        public int Id;
        /// <summary>Weapon index (weapons.gd).</summary>
        public int W;
        /// <summary>Unit id.</summary>
        public int Owner;
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        /// <summary>Seconds left; &lt; 0 = explodes on contact.</summary>
        public double Fuse = -1.0;
        /// <summary>0 = no bounce (explodes on contact).</summary>
        public double Bounce = 0.0;
        public double WindK = 1.0;
        public double Age = 0.0;
        public bool HitsUnits = true;
        public bool Resting;
        public double Radius = 2.5;
    }

    /// <summary>predict() result (sim.gd:239 {"p", "t", "how"}).</summary>
    public readonly struct PredictResult
    {
        public readonly Vector2 P;
        public readonly double T;
        /// <summary>"hit", "fuse", "sea", "out" or "time".</summary>
        public readonly string How;
        public PredictResult(Vector2 p, double t, string how) { P = p; T = t; How = how; }
    }

    /// <summary>trace() result (sim.gd:244-256 {"p", "unit", "miss"?}).</summary>
    public readonly struct TraceResult
    {
        public readonly Vector2 P;
        /// <summary>The unit id hit, or 0.</summary>
        public readonly int Unit;
        /// <summary>True when the ray ran its whole length (the "miss" key was present).</summary>
        public readonly bool Miss;
        public TraceResult(Vector2 p, int unit, bool miss) { P = p; Unit = unit; Miss = miss; }
    }

    /// <summary>
    /// games/artillery/sim.gd: the small 2D physics. Units and projectiles read the density grid (<see cref="Terrain"/>)
    /// directly. Fixed steps, plain doubles; every GDScript Vector2 here is float32 (System.Numerics.Vector2).
    /// </summary>
    public static class Sim
    {
        public const double G = -12.0;            // sim.gd:7 gravity (m/s^2)
        public const double Walk = 1.9;           // :8
        public const double StepUp = 0.55;        // :9
        /// <summary>sim.gd:10 JUMP: forward jump (x along facing).</summary>
        public static readonly Vector2 Jump = new Vector2(3.4f, 5.2f);
        /// <summary>sim.gd:11 FLIP: backflip (x against facing).</summary>
        public static readonly Vector2 Flip = new Vector2(-1.4f, 7.6f);
        public const double BodyH = 1.2;          // :12
        public const double CenterY = 0.6;        // :13
        public const double HitR = 0.55;          // :14
        public const double FallSafe = 10.5;      // :15
        public const double FallDmg = 5.0;        // :16
        public const int FallMax = 45;            // :17
        public const double MaxV = 32.0;          // :18
        public const double JetUp = 21.0;         // :19
        public const double JetSide = 9.0;        // :20
        public const double JetMax = 7.0;         // :21
        public const double DT = 1.0 / 60.0;      // :22

        static readonly double[] FitYs = { 0.45, 0.85, 1.2 };
        static readonly double[] FitXs = { -0.2, 0.0, 0.2 };

        static float Len(double x, double y) => new Vector2((float)x, (float)y).LengthGd();

        /// <summary>sim.gd:71-76 fits: the body's 9 probe points are all air.</summary>
        public static bool Fits(Terrain t, double x, double y)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:79-80 supported.</summary>
        public static bool Supported(Terrain t, double x, double y) => throw new System.NotImplementedException();

        /// <summary>sim.gd:84-101 surface_below: scans down at most drop m; NaN = nothing there (or starts inside rock).</summary>
        public static double SurfaceBelow(Terrain t, double x, double fromY, double drop)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:106-123 step_unit: one fixed step. dir -1/0/1 walks; thrust = the jump pack's stick.
        /// Returns the fall damage taken this step.</summary>
        public static int StepUnit(Terrain t, Unit u, int dir, Vector2 thrust, double dt)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:126-145 _walk.</summary>
        static void WalkStep(Terrain t, Unit u, int dir, double dt)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:148-156 jump (the function; JUMP / FLIP are <see cref="Jump"/> / <see cref="Flip"/>).</summary>
        public static void DoJump(Unit u, bool flip)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:160-167 knock: a blast; the unit flies and bounces.</summary>
        public static void Knock(Unit u, Vector2 v)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:170-229 _fly.</summary>
        static int Fly(Terrain t, Unit u, Vector2 thrust, double dt)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:236-282 step_shot: one fixed step of a projectile. Returns "" (still flying), "hit",
        /// "fuse", "sea" or "out". units: launched shots hit them.</summary>
        public static string StepShot(Terrain t, Shot s, double wind, double sea, IReadOnlyList<Unit> units, double dt)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:286-305 predict: where a shot from (x, y) with velocity v lands. An empty units list
        /// ignores bodies; max_t caps a lob.</summary>
        public static PredictResult Predict(Terrain t, double x, double y, Vector2 v, double wind, double windK, double bounce, double fuse,
            double sea, IReadOnlyList<Unit>? units = null, int owner = 0, double maxT = 8.0, double step = DT)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:309-320 trace: a straight shot, the first unit (not owner) or terrain along the ray,
        /// in 0.1 m float32 steps.</summary>
        public static TraceResult Trace(Terrain t, Vector2 from, Vector2 dir, double length, IReadOnlyList<Unit> units, int owner)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>sim.gd:324-334 blast_on: damage and knockback of a blast at c (radius r, dmg at the centre).
        /// Note Vector2.UP is (0, -1) in Godot (used when the unit sits on the blast centre).</summary>
        public static (int Dmg, Vector2 Knock) BlastOn(Unit u, Vector2 c, double r, int dmg, double knockV)
        {
            throw new System.NotImplementedException();
        }
    }
}
