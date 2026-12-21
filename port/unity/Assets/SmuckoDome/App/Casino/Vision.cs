using System;
using System.Numerics;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/vision.gd (P4-CAS-25): drunk vision (client only, never networked), driven by my own buzz
    /// (0..100, smoothed) and the nap. Hard clamps no buzz can pass: camera roll &lt;= 4 deg, double vision &lt;= 1.2% of
    /// the screen, FOV breathing &lt;= 3 deg; slow smooth noise only (nothing faster than ~0.3 Hz); never any yaw / pitch
    /// drift (your aim stays yours). Setting: "full", "reduced" (tint + vignette only) or "off".
    /// This is the model; Casino.HudTick feeds it (the buzz comes with the bar, CAS-38: Casino.MyBuzz / MyAsleep) and puts
    /// Roll / Fov on the camera rig (ExtraRoll / ExtraFov) and Tint / Vignette / Black on the screen (ClientUi's drunk
    /// layer). Hue / Ghost / Blur are the screen shader's (a post-process: not drawn yet).
    /// </summary>
    public sealed class Vision
    {
        public const double MaxRoll = 4.0, MaxGhost = 0.012, MaxFov = 3.0;
        public double Smooth, Black, T;
        public string Setting = "full";
        /// <summary>Outputs: roll (radians), fov (degrees), and the screen's parameters.</summary>
        public double Roll, Fov, Tint, Sat, Vignette, Hue, Ghost, Blur;
        public Vector2 GhostDir;
        /// <summary>Is anything on screen right now (labs)?</summary>
        public bool Drawn;

        static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));
        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>vision.gd:74-129 _process.</summary>
        public void Step(double dt, double buzz, bool asleep)
        {
            T += dt;
            Smooth = Lerp(Smooth, buzz, 1.0 - Math.Exp(-1.5 * dt));
            if (Math.Abs(Smooth - buzz) < 0.05)
                Smooth = buzz;
            Black = Lerp(Black, asleep ? 1.0 : 0.0, 1.0 - Math.Exp(-(asleep ? 1.5 : 0.8) * dt));
            double k = Clamp((Smooth - 15.0) / 75.0, 0.0, 1.0);    // 0 at sober, 1 at legless
            double lv2 = Clamp((Smooth - 40.0) / 30.0, 0.0, 1.0);  // buzzed and up
            double lv3 = Clamp((Smooth - 65.0) / 25.0, 0.0, 1.0);  // wasted and up
            bool on = Setting != "off" && (k > 0.001 || Black > 0.01);
            bool full = Setting == "full";
            Roll = 0.0;
            Fov = 0.0;
            if (on && full)
            {
                double n1 = Math.Sin(T * 0.37) * 0.55 + Math.Sin(T * 0.91 + 1.7) * 0.3 + Math.Sin(T * 1.73 + 0.4) * 0.15;
                Roll = Clamp(n1 * (k * 0.8 + lv2 * 1.6 + lv3 * 1.6), -MaxRoll, MaxRoll) * Math.PI / 180.0;
                Fov = Clamp((Math.Sin(T * 0.29) * 0.7 + Math.Sin(T * 0.67 + 2.0) * 0.3) * (lv2 * 0.4 + lv3 * 0.6) * MaxFov, -MaxFov, MaxFov);
            }
            Drawn = on;
            if (!on)
            {
                Tint = Sat = Vignette = Hue = Ghost = Blur = 0.0;
                return;
            }
            Tint = Math.Min(k * 1.9, 0.7);
            Sat = k > 0.0 ? 0.12 + lv2 * 0.16 : 0.0;
            Vignette = k > 0.0 ? Math.Min(0.2 + k * 0.55, 0.7) : 0.0;
            if (full)
            {
                Hue = Math.Sin(T * 0.21) * 0.16 * lv2;
                Ghost = Clamp(k * 0.002 + lv2 * 0.004 + lv3 * 0.006, 0.0, MaxGhost);
                var gd = new Vector2((float)(Math.Sin(T * 0.43) + 0.4 * Math.Sin(T * 1.13)), (float)(Math.Cos(T * 0.31) * 0.6));
                GhostDir = gd.LengthSquared() > 1e-8f ? Vector2.Normalize(gd) : Vector2.UnitX;
                Blur = Math.Min(lv2 * 0.4 + lv3 * 0.8, 1.2);
            }
            else
                Hue = Ghost = Blur = 0.0;
        }
    }
}
