using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    /// <summary>
    /// P4-BR-12 (group B6, PHASE4 "BrAim.cs"): the aim maths the bots and labs use: the ground marks' shapes
    /// (_in_decal), every aim a camera can give (_human_aims) and a body's throw without a camera (player.gd
    /// throw_velocity's no-crosshair path). The throw flight itself is RickRules.Fly / Closest / HeightAt.
    /// </summary>
    public static class RickAim
    {
        /// <summary>scripts/camera_rig.gd:7-8 PITCH_MIN / PITCH_MAX (degrees).</summary>
        public const double PitchMin = -70.0;
        public const double PitchMax = 40.0;
        /// <summary>player.gd:51-52 THROW_MIN / THROW_MAX.</summary>
        public const double ThrowMin = 3.5;
        public const double ThrowMax = 15.0;

        /// <summary>game.gd:2088-2098 _in_decal: pos inside a ground mark (with a 0.4 m margin).</summary>
        public static bool InDecal(Vector3 pos, RickDecal d)
        {
            Vector3 c = d.P;
            switch (d.K)
            {
                case "wedge":
                    return RickRules.InWedge(pos, c, d.Yaw, d.A + 0.4, d.B);
                case "circle":
                case "hand":
                    return RickRules.Flat(pos - c).LengthGd() < d.A + 0.4;
                case "rect":
                {
                    Vector3 l = RickRules.Flat3(pos - c).Rotated(GdVec.Up, -d.Yaw);
                    return Math.Abs(l.X) < d.A * 0.5 + 0.4 && Math.Abs(l.Z) < d.B * 0.5 + 0.4;
                }
            }
            return false;
        }

        /// <summary>game.gd:2143-2151 _human_aims: from PITCH_MAX down to max(PITCH_MIN, -30) every step degrees, about
        /// aimFlat.</summary>
        public static List<Vector3> HumanAims(Vector3 aimFlat, double step)
        {
            var o = new List<Vector3>();
            double deg = PitchMax;
            while (deg >= Math.Max(PitchMin, -30.0) - 0.01)
            {
                double r = GdMath.DegToRad(deg);
                o.Add((aimFlat * (float)Math.Cos(r) + GdVec.Up * (float)Math.Sin(r)).Normalized());
                deg -= step;
            }
            return o;
        }

        /// <summary>player.gd:1677-1698 throw_velocity without a crosshair (bots): wind-up c 0..1, the held thing's mass
        /// (isPlayer: a carried friend), the thrower's velocity, aim and aim_flat.</summary>
        public static Vector3 ThrowVelocity(double c, double mass, bool isPlayer, Vector3 vel, Vector3 aim, Vector3 aimFlat)
        {
            double k = isPlayer ? 0.75 : GdMath.Clamp(Math.Sqrt(10.0 / Math.Max(mass, 0.1)), 0.35, 1.0);
            double speed = GdMath.Lerp(ThrowMin, ThrowMax, c) * k;
            Vector3 inherit = new Vector3(vel.X, 0, vel.Z) * 0.5f;
            double pitch = GdMath.Clamp(Math.Asin(GdMath.Clamp(aim.Y, -1.0, 1.0)) + 0.35, -0.35, 1.15);
            Vector3 dir = aimFlat * (float)Math.Cos(pitch) + GdVec.Up * (float)Math.Sin(pitch);
            return dir * (float)speed + inherit;
        }
    }
}
