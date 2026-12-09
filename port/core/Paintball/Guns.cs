using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>guns.gd:17-27 one WEAPONS row. dmg per ball (x Head for headshots), Cd = seconds between shots, Mag / Reserve
    /// = paint, Reload seconds, Hip / Ads = base spread (degrees, cone half-angle), Move = extra spread at full walking speed,
    /// Bloom = added per shot, Range + falloff (full damage to Fall0, down to FallK x at Fall1), Recoil = camera kick
    /// (degrees, bots' / labs' reference), Zoom = ADS FOV multiplier, Push = shove per hit, Speed = tracer speed.</summary>
    public sealed record GunStats
    {
        public string Name { get; init; } = "";
        public int Dmg { get; init; }
        public double Head { get; init; }
        public int Pellets { get; init; }
        public double Cd { get; init; }
        public int Mag { get; init; }
        public int Reserve { get; init; }
        public double Reload { get; init; }
        public double Hip { get; init; }
        public double Ads { get; init; }
        public double Move { get; init; }
        public double Bloom { get; init; }
        public double BloomMax { get; init; }
        public double Range { get; init; }
        public double Fall0 { get; init; }
        public double Fall1 { get; init; }
        public double FallK { get; init; }
        public double Recoil { get; init; }
        public double Zoom { get; init; }
        public double Push { get; init; }
        public double Speed { get; init; }
    }

    /// <summary>One history sample guns.gd:127 pushes: [t, pos, up, crouch] (Godot-space vectors).</summary>
    public sealed record HistSample(double T, Vector3 Pos, Vector3 Up, bool Crouch);

    /// <summary>What guns.gd:133-146 hist_at returns: [pos, up, crouch].</summary>
    public sealed record HistPose(Vector3 Pos, Vector3 Up, bool Crouch);

    /// <summary>
    /// scripts/modes/paintball/guns.gd: the weapon table, spread (bloom), the cone draw, damage falloff, the position
    /// history the server rewinds for lag compensation. The table and constants are written out below (data); the
    /// functions port guns.gd:53-152. NOT here: capsule_hit (guns.gd:97-123, uses Geometry3D; ported with the
    /// engine-side paintball code).
    /// </summary>
    public static class Guns
    {
        /// <summary>guns.gd:17-27 WEAPONS.</summary>
        public static readonly IReadOnlyDictionary<string, GunStats> Weapons = new Dictionary<string, GunStats>
        {
            ["marker"] = new GunStats { Name = "MARKER", Dmg = 20, Head = 1.6, Pellets = 1, Cd = 0.12, Mag = 20, Reserve = 60, Reload = 1.5,
                Hip = 2.0, Ads = 0.4, Move = 1.6, Bloom = 0.2, BloomMax = 1.2, Range = 60.0, Fall0 = 24.0, Fall1 = 48.0,
                FallK = 0.7, Recoil = 0.55, Zoom = 0.7, Push = 1.6, Speed = 70.0 },
            ["slugger"] = new GunStats { Name = "SLUGGER", Dmg = 55, Head = 1.65, Pellets = 1, Cd = 0.75, Mag = 5, Reserve = 15, Reload = 2.1,
                Hip = 3.2, Ads = 0.12, Move = 3.0, Bloom = 1.0, BloomMax = 2.0, Range = 80.0, Fall0 = 40.0, Fall1 = 80.0,
                FallK = 0.8, Recoil = 3.0, Zoom = 0.5, Push = 5.0, Speed = 85.0 },
            ["splatter"] = new GunStats { Name = "SPLATTER", Dmg = 13, Head = 1.25, Pellets = 8, Cd = 0.8, Mag = 6, Reserve = 18, Reload = 1.9,
                Hip = 5.5, Ads = 4.2, Move = 0.8, Bloom = 0.4, BloomMax = 0.8, Range = 22.0, Fall0 = 6.0, Fall1 = 18.0,
                FallK = 0.3, Recoil = 2.4, Zoom = 0.85, Push = 0.9, Speed = 55.0 },
        };

        /// <summary>guns.gd:28 IDS: index = the weapon number on the wire.</summary>
        public static readonly string[] Ids = { "marker", "slugger", "splatter" };

        public const int Hp = 100;                 // guns.gd:30
        public const double BloomDecay = 9.0;      // :31 degrees per second, once you stop firing for BLOOM_HOLD
        public const double BloomHold = 0.08;      // :32
        public const double CrouchK = 0.65;        // :33 crouched: spread x
        public const double AirSpread = 3.0;       // :34 degrees added in the air
        public const double SprintSpread = 2.5;    // :35 degrees added while sprinting
        public const double CapR = 0.42;           // :38
        public const double CapLo = -0.43;         // :39 axis bottom (feet + radius)
        public const double CapHi = 0.43;          // :40 axis top standing (head top = +0.85)
        public const double CapHiCrouch = 0.05;    // :41 crouched
        public const double HeadY = 0.5;           // :42 a ball that lands this high on the body is a headshot
        public const double HeadYCrouch = 0.12;    // :43 crouched
        public const double BigHeadR = 0.6;        // :44 BIG HEAD: an extra head sphere, centre this high
        public const double BigHeadY = 1.05;       // :45
        public const int HistLen = 30;             // :48 samples kept per player (0.5 s at 60 Hz)
        public const double InterpDelay = 0.05;    // :49
        public const double RewindMax = 0.25;      // :50

        /// <summary>guns.gd:53-54 w(id): the row, or the marker's for an unknown id.</summary>
        public static GunStats W(string id) => Weapons.TryGetValue(id, out GunStats? row) ? row! : Weapons["marker"];

        /// <summary>guns.gd:58-68 spread(wid, ads, crouch, speed, air, sprint, bloom): cone half-angle (degrees) right now.</summary>
        public static double Spread(string wid, double ads, bool crouch, double speed, bool air, bool sprint, double bloom)
        {
            GunStats d = W(wid);
            double s = GdMath.Lerp(d.Hip, d.Ads, Math.Clamp(ads, 0.0, 1.0));
            s += Math.Clamp(speed / 5.5, 0.0, 1.5) * d.Move * GdMath.Lerp(1.0, 0.45, ads);
            if (crouch)
            {
                s *= CrouchK;
            }
            if (air)
            {
                s += AirSpread;
            }
            if (sprint)
            {
                s += SprintSpread;
            }
            return s + bloom;
        }

        /// <summary>guns.gd:72-83 cone(dir, deg, rng): a random direction inside the cone of half-angle deg round dir
        /// (Godot float32 vectors; draws exactly as the GDScript: none when deg &lt;= 0.001, else two rng.Randf()).</summary>
        public static Vector3 Cone(Vector3 dir, double deg, GodotRng rng)
        {
            dir = dir.Normalized();
            if (deg <= 0.001)
            {
                return dir;
            }
            Vector3 side = dir.Cross(GdVec.Up);
            if (side.LengthGd() < 0.01)
            {
                side = dir.Cross(GdVec.Right);
            }
            side = side.Normalized();
            Vector3 up = side.Cross(dir).Normalized();
            double r = Math.Tan(GdMath.DegToRad(deg)) * Math.Sqrt(rng.Randf());
            double a = rng.Randf() * GdMath.TAU;
            return (dir + side * (float)Math.Cos(a) * (float)r + up * (float)Math.Sin(a) * (float)r).Normalized();
        }

        /// <summary>guns.gd:87-92 damage(wid, dist, head): damage of one ball that travelled dist metres.</summary>
        public static double Damage(string wid, double dist, bool head)
        {
            GunStats d = W(wid);
            double k = 1.0;
            if (dist > d.Fall0)
            {
                k = GdMath.Lerp(1.0, d.FallK, Math.Clamp((dist - d.Fall0) / Math.Max(d.Fall1 - d.Fall0, 0.1), 0.0, 1.0));
            }
            return d.Dmg * k * (head ? d.Head : 1.0);
        }

        /// <summary>guns.gd:126-129 hist_push(h, t, pos, up, crouch): append, drop the oldest past HIST_LEN.</summary>
        public static void HistPush(List<HistSample> h, double t, Vector3 pos, Vector3 up, bool crouch)
        {
            h.Add(new HistSample(t, pos, up, crouch));
            if (h.Count > HistLen)
            {
                h.RemoveAt(0);
            }
        }

        /// <summary>guns.gd:133-146 hist_at(h, t): where a body was at time t; null when h is empty (GDScript []).</summary>
        public static HistPose? HistAt(IReadOnlyList<HistSample> h, double t)
        {
            if (h.Count == 0)
            {
                return null;
            }
            HistSample newest = h[h.Count - 1];
            if (t >= newest.T)
            {
                return new HistPose(newest.Pos, newest.Up, newest.Crouch);
            }
            for (int i = h.Count - 1; i >= 1; i--)
            {
                HistSample a = h[i - 1];
                HistSample b = h[i];
                if (t >= a.T)
                {
                    double k = (t - a.T) / Math.Max(b.T - a.T, 0.0001);
                    return new HistPose(a.Pos.Lerp(b.Pos, k), a.Up.Lerp(b.Up, k).Normalized(), k > 0.5 ? b.Crouch : a.Crouch);
                }
            }
            HistSample first = h[0];
            return new HistPose(first.Pos, first.Up, first.Crouch);
        }

        /// <summary>guns.gd:149-152 rewind_for(rtt_ms): seconds to rewind for a shooter with that round trip.</summary>
        public static double RewindFor(double rttMs)
        {
            if (rttMs <= 0.0)
            {
                return 0.0;
            }
            return Math.Clamp(rttMs * 0.001 + InterpDelay, 0.0, RewindMax);
        }
    }
}
