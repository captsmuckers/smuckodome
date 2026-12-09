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
        public Vector2 Center() => new Vector2((float)X, (float)(Y + Sim.CenterY));

        /// <summary>sim.gd:48-49 at_rest().</summary>
        public bool AtRest() => !Alive || (Ground && !Walking && !Jet);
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
            foreach (double yy in FitYs)
            {
                foreach (double xx in FitXs)
                {
                    if (t.IsSolid(x + xx, y + yy))
                        return false;
                }
            }
            return true;
        }

        /// <summary>sim.gd:79-80 supported.</summary>
        public static bool Supported(Terrain t, double x, double y)
            => t.IsSolid(x, y - 0.08) || t.IsSolid(x - 0.17, y - 0.08) || t.IsSolid(x + 0.17, y - 0.08);

        /// <summary>sim.gd:84-101 surface_below: scans down at most drop m; NaN = nothing there (or starts inside rock).</summary>
        public static double SurfaceBelow(Terrain t, double x, double fromY, double drop)
        {
            if (t.IsSolid(x, fromY))
                return double.NaN;
            double y = fromY;
            double lo = fromY - drop;
            while (y > lo)
            {
                double ny = y - 0.125;
                if (t.IsSolid(x, ny))
                {
                    double a = ny;
                    double b = y;
                    for (int k = 0; k < 5; k++)
                    {
                        double mid = (a + b) * 0.5;
                        if (t.IsSolid(x, mid))
                            a = mid;
                        else
                            b = mid;
                    }
                    return b;
                }
                y = ny;
            }
            return double.NaN;
        }

        /// <summary>sim.gd:106-123 step_unit: one fixed step. dir -1/0/1 walks; thrust = the jump pack's stick.
        /// Returns the fall damage taken this step.</summary>
        public static int StepUnit(Terrain t, Unit u, int dir, Vector2 thrust, double dt)
        {
            if (!u.Alive)
                return 0;
            u.Walking = false;
            if (u.Jet)
                u.Ground = false;
            if (u.Ground)
            {
                if (!Supported(t, u.X, u.Y))
                {
                    u.Ground = false;
                    u.Vx = 0.0;
                    u.Vy = 0.0;
                }
                else if (dir != 0)
                {
                    u.Facing = dir;
                    WalkStep(t, u, dir, dt);
                }
            }
            if (u.Ground)
            {
                u.RestT += dt;
                return 0;
            }
            u.RestT = 0.0;
            return Fly(t, u, thrust, dt);
        }

        /// <summary>sim.gd:126-145 _walk.</summary>
        static void WalkStep(Terrain t, Unit u, int dir, double dt)
        {
            double nx = u.X + dir * Walk * dt;
            double top = u.Y + StepUp;
            double sy = SurfaceBelow(t, nx, top, StepUp + 0.7);
            if (double.IsNaN(sy))
            {
                if (t.IsSolid(nx, top))
                    return;   // a wall
                if (Fits(t, nx, u.Y))   // a drop: walk off the edge
                {
                    u.X = nx;
                    u.Ground = false;
                    u.Vx = dir * Walk * 0.9;
                    u.Vy = 0.0;
                    u.Walking = true;
                }
                return;
            }
            if (Fits(t, nx, sy))
            {
                u.X = nx;
                u.Y = sy;
                u.Walking = true;
            }
        }

        /// <summary>sim.gd:148-156 jump (the function; JUMP / FLIP are <see cref="Jump"/> / <see cref="Flip"/>).</summary>
        public static void DoJump(Unit u, bool flip)
        {
            if (!u.Ground || !u.Alive)
                return;
            Vector2 v = flip ? Flip : Jump;
            u.Vx = (double)v.X * u.Facing;   // float32 component widened to double
            u.Vy = v.Y;
            u.Ground = false;
            u.Flew = false;
            u.Y += 0.05;
        }

        /// <summary>sim.gd:160-167 knock: a blast; the unit flies and bounces.</summary>
        public static void Knock(Unit u, Vector2 v)
        {
            if (!u.Alive)
                return;
            u.Vx += v.X;
            u.Vy += v.Y;
            u.Ground = false;
            u.Flew = true;
            u.Y += 0.05;
        }

        /// <summary>sim.gd:170-229 _fly.</summary>
        static int Fly(Terrain t, Unit u, Vector2 thrust, double dt)
        {
            double ax = 0.0;
            double ay = G;
            if (u.Jet && u.Fuel > 0.0)
            {
                ax = thrust.X * JetSide;   // float32 component widened to double
                ay += Math.Max(thrust.Y, 0.0) * JetUp;
                u.Fuel = Math.Max(0.0, u.Fuel - dt);
                if (u.Fuel <= 0.0)
                    u.Jet = false;
            }
            u.Vx += ax * dt;
            u.Vy += ay * dt;
            if (u.Jet)
            {
                u.Vx = GdMath.Clamp(u.Vx, -JetMax, JetMax);
                u.Vy = GdMath.Clamp(u.Vy, -JetMax * 1.6, JetMax);
            }
            float sp = Len(u.Vx, u.Vy);
            if (sp > MaxV)
            {
                u.Vx *= MaxV / sp;
                u.Vy *= MaxV / sp;
            }
            int n = Math.Max(1, (int)Math.Ceiling((double)Len(u.Vx, u.Vy) * dt / 0.1));
            double sdt = dt / n;
            int dmg = 0;
            for (int k = 0; k < n; k++)
            {
                bool stuck = !Fits(t, u.X, u.Y);   // (wedged against a steep slope: a move that frees it is allowed)
                // vertical
                double ny = u.Y + u.Vy * sdt;
                if (u.Vy < 0.0 && (t.IsSolid(u.X, ny) || !Fits(t, u.X, ny)))
                {
                    double impact = -u.Vy;
                    double sy = SurfaceBelow(t, u.X, u.Y + 0.45, 1.2);
                    if (!double.IsNaN(sy))
                        u.Y = sy;
                    if (u.Jet && u.Fuel > 0.0)   // (a jump pack touching down: it hovers on, no landing yet)
                    {
                        u.Vy = 0.0;
                        u.Vx *= 0.8;
                        return dmg;
                    }
                    if (u.Flew && impact > 5.0 && Math.Abs(u.Vx) + impact > 7.0)
                    {
                        u.Vy = impact * 0.3;
                        u.Vx *= 0.55;
                        u.Y += 0.03;
                    }
                    else
                    {
                        if (impact > FallSafe && !u.Jet)
                            dmg += Math.Min(FallMax, (int)GdMath.RoundI((impact - FallSafe) * FallDmg));
                        u.Vx = 0.0;
                        u.Vy = 0.0;
                        u.Ground = true;
                        u.Flew = false;
                        u.Jet = false;
                        return dmg;
                    }
                }
                else if (u.Vy > 0.0 && !Fits(t, u.X, ny) && !(stuck && !t.IsSolid(u.X, ny + 1.25)))
                {
                    u.Vy = 0.0;
                }
                else
                {
                    u.Y = ny;
                }
                // horizontal
                double nx = u.X + u.Vx * sdt;
                if (!Fits(t, nx, u.Y))
                {
                    // a small lip: hop onto it when moving slowly (walking off a ledge into a bump)
                    if (Math.Abs(u.Vx) < 4.0 && Fits(t, nx, u.Y + 0.3) && !u.Flew)
                    {
                        u.X = nx;
                        u.Y += 0.3;
                    }
                    else
                    {
                        u.Vx = -u.Vx * 0.35;
                    }
                }
                else
                {
                    u.X = nx;
                }
            }
            return dmg;
        }

        /// <summary>sim.gd:236-282 step_shot: one fixed step of a projectile. Returns "" (still flying), "hit",
        /// "fuse", "sea" or "out". units: launched shots hit them.</summary>
        public static string StepShot(Terrain t, Shot s, double wind, double sea, IReadOnlyList<Unit> units, double dt)
        {
            s.Age += dt;
            if (s.Fuse >= 0.0)
            {
                s.Fuse -= dt;
                if (s.Fuse <= 0.0)
                    return "fuse";
            }
            if (s.Resting)
            {
                if (t.IsSolid(s.X, s.Y - 0.12))
                    return "";
                s.Resting = false;
            }
            s.Vx += wind * s.WindK * dt;
            s.Vy += G * dt;
            double ln = Len(s.Vx, s.Vy) * dt;
            int n = Math.Max(1, (int)Math.Ceiling(ln / 0.12));
            double sdt = dt / n;
            for (int k = 0; k < n; k++)
            {
                double nx = s.X + s.Vx * sdt;
                double ny = s.Y + s.Vy * sdt;
                if (t.IsSolid(nx, ny))
                {
                    if (s.Bounce <= 0.0)
                    {
                        s.X = nx;
                        s.Y = ny;
                        return "hit";
                    }
                    Vector2 nrm = t.Normal(nx, ny);
                    var v = new Vector2((float)s.Vx, (float)s.Vy);
                    double vn = v.Dot(nrm);   // GdVec.Dot: float32 math
                    if (vn < 0.0)
                    {
                        var vt = v - nrm * (float)vn;
                        v = vt * 0.75f - nrm * (float)vn * (float)s.Bounce;
                    }
                    if (v.LengthGd() < 1.2)
                    {
                        v = Vector2.Zero;
                        s.Resting = true;
                    }
                    s.Vx = v.X;
                    s.Vy = v.Y;
                    return "";
                }
                if (s.HitsUnits && s.Age > 0.08)
                {
                    foreach (Unit u in units)
                    {
                        if (u.Alive && Len(nx - u.X, ny - u.Y - CenterY) < HitR && (u.Id != s.Owner || s.Age > 0.6))
                        {
                            s.X = nx;
                            s.Y = ny;
                            return "hit";
                        }
                    }
                }
                s.X = nx;
                s.Y = ny;
            }
            if (s.Y < sea)
                return "sea";
            if (s.X < -60.0 || s.X > t.WidthM() + 60.0 || s.Y > 400.0)
                return "out";
            return "";
        }

        /// <summary>sim.gd:286-305 predict: where a shot from (x, y) with velocity v lands. An empty units list
        /// ignores bodies; max_t caps a lob.</summary>
        public static PredictResult Predict(Terrain t, double x, double y, Vector2 v, double wind, double windK, double bounce, double fuse,
            double sea, IReadOnlyList<Unit>? units = null, int owner = 0, double maxT = 8.0, double step = DT)
        {
            var s = new Shot();
            s.X = x;
            s.Y = y;
            s.Vx = v.X;   // float32 component widened to double
            s.Vy = v.Y;
            s.WindK = windK;
            s.Bounce = bounce;
            s.Fuse = fuse;
            s.Owner = owner;
            s.HitsUnits = units != null && units.Count > 0;
            double tt = 0.0;
            while (tt < maxT)
            {
                string r = StepShot(t, s, wind, sea, units!, step);
                tt += step;
                if (r != "")
                    return new PredictResult(new Vector2((float)s.X, (float)s.Y), tt, r);
            }
            return new PredictResult(new Vector2((float)s.X, (float)s.Y), tt, "time");
        }

        /// <summary>sim.gd:309-320 trace: a straight shot, the first unit (not owner) or terrain along the ray,
        /// in 0.1 m float32 steps.</summary>
        public static TraceResult Trace(Terrain t, Vector2 from, Vector2 dir, double length, IReadOnlyList<Unit> units, int owner)
        {
            var p = from;
            var stepv = dir.Normalized() * 0.1f;   // float32, accumulates as float32
            int n = (int)(length / 0.1);
            for (int k = 0; k < n; k++)
            {
                p += stepv;
                foreach (Unit u in units)
                {
                    if (u.Alive && u.Id != owner && Len(p.X - u.X, p.Y - u.Y - CenterY) < HitR)
                        return new TraceResult(p, u.Id, false);
                }
                if (t.IsSolid(p.X, p.Y))
                    return new TraceResult(p, 0, false);
            }
            return new TraceResult(p, 0, true);
        }

        /// <summary>sim.gd:324-334 blast_on: damage and knockback of a blast at c (radius r, dmg at the centre).
        /// Note Vector2.UP is (0, -1) in Godot (used when the unit sits on the blast centre).</summary>
        public static (int Dmg, Vector2 Knock) BlastOn(Unit u, Vector2 c, double r, int dmg, double knockV)
        {
            Vector2 uc = u.Center();
            float dist = uc.DistanceTo(c);   // float32
            double reach = r + 0.45;
            if (dist >= reach)
                return (0, Vector2.Zero);
            double f = GdMath.Clamp(1.0 - Math.Max((double)dist - 0.35, 0.0) / reach, 0.0, 1.0);
            var dir = uc - c;
            dir = dir.LengthGd() > 0.05 ? dir.Normalized() : new Vector2(0, -1);   // Vector2.UP is (0, -1) in Godot
            dir = (dir + new Vector2(0, 0.6f)).Normalized();
            int dmgOut = (int)GdMath.RoundI(dmg * (0.35 + 0.65 * f));
            var knock = dir * (float)knockV * (float)(0.4 + 0.6 * f);
            return (dmgOut, knock);
        }
    }
}
