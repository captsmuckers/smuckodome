using System;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Camera
{
    /// <summary>What a chase camera turns: the rig's yaw (radians), how long since the player last looked round, the FOV
    /// push. <see cref="CameraRig"/> is one; labs use their own.</summary>
    public interface IChaseRig
    {
        float Yaw { get; set; }
        /// <summary>Seconds since the mouse / stick last turned the view.</summary>
        double LookIdle { get; }
        double ExtraFov { get; set; }
    }

    /// <summary>
    /// S-CAM-VEH (P4-KART-28; camera_rig.gd:163-175, kart_race.gd:661-697): the camera when your body sits in a vehicle.
    /// By default (<see cref="Default"/>) it drifts round behind the vehicle once you haven't looked round for 1.2 s. A mode
    /// can run its own (ModeBase.ChaseCam): the kart race's (<see cref="Kart"/>) swings in behind fast, leads into turns
    /// (between the nose and where you're going, plus the turn rate), shows a bit of the drift angle, widens the FOV with
    /// speed and kicks it out on a boost; looking round with the mouse / stick wins for 0.9 s. Godot space: a heading is
    /// atan2(-fwd.x, -fwd.z), like the rig's yaw.
    /// </summary>
    public static class VehicleChaseCam
    {
        public static double Heading(Vec3 fwd) => Math.Atan2(-fwd.X, -fwd.Z);

        /// <summary>Godot angle_difference(from, to): the shortest signed turn from from to to.</summary>
        public static double AngleDiff(double from, double to)
        {
            double d = (to - from) % (2.0 * Math.PI);
            return (2.0 * d) % (2.0 * Math.PI) - d;
        }

        /// <summary>Godot lerp_angle.</summary>
        public static double LerpAngle(double from, double to, double w) => from + AngleDiff(from, to) * w;

        /// <summary>camera_rig.gd:171-175: drift behind the vehicle unless you're looking round.</summary>
        public static void Default(IChaseRig rig, Vec3 vehicleFwd, double dt)
        {
            if (rig.LookIdle > 1.2)
                rig.Yaw = (float)LerpAngle(rig.Yaw, Heading(vehicleFwd), 1.0 - Math.Exp(-2.5 * dt));
        }

        /// <summary>kart_race.gd:663-697 chase_cam's state, one per mode instance.</summary>
        public sealed class Kart
        {
            public Vec3 P, V;
            public double Fov, Head, Yr;
            bool _started;
            /// <summary>The heading held through a spin; seconds of easing back left after it.</summary>
            double _hold, _back;
            bool _lost;
            /// <summary>The view never turns faster than this (rad/s): in a race, and coming out of a spin.</summary>
            public const double MaxTurn = 4.5, MaxBack = 2.5, BackT = 0.6;

            /// <summary>pos / fwd: the kart as drawn this frame (Godot space); boosting: its flags &amp; 32; baseSpeed: the
            /// race's; lost: it's spinning or sliding (the owner, 2026-12-21: never turn the view with a spinning kart, it makes
            /// people sick): the view keeps looking where the kart was going, no lead into the turn, no FOV kick, and eases back
            /// behind it afterwards. A kart put somewhere else (a rescue): the view is cut there with it. Returns true (the
            /// mode runs the camera).</summary>
            public bool Step(IChaseRig rig, Vec3 pos, Vec3 fwd, bool boosting, double baseSpeed, double dt, bool lost = false, bool back = false)
            {
                // looking back (held): the same view from the other side, cut there and cut back; it goes on following underneath
                if (Back)
                    rig.Yaw = (float)(rig.Yaw - Math.PI);
                Follow(rig, pos, fwd, boosting, baseSpeed, dt, lost);
                Back = back;
                if (back)
                    rig.Yaw = (float)(rig.Yaw + Math.PI);
                return true;
            }

            /// <summary>The view is turned round now.</summary>
            public bool Back { get; private set; }

            void Follow(IChaseRig rig, Vec3 pos, Vec3 fwd, bool boosting, double baseSpeed, double dt, bool lost)
            {
                if (!_started)
                {
                    _started = true;
                    P = pos;
                }
                double sdt = Math.Max(dt, 0.001);
                var vel = (pos - P) / (float)sdt;
                P = pos;
                bool cut = vel.Length() > 60f;
                if (cut)
                    vel = V = Vec3.Zero;
                var went = V;
                V = Vec3.Lerp(V, vel, (float)(1.0 - Math.Exp(-10.0 * dt)));
                var hv = new Vec3(V.X, 0, V.Z);
                fwd.Y = 0;
                fwd = fwd.LengthSquared() > 1e-8f ? Vec3.Normalize(fwd) : new Vec3(0, 0, -1);
                double head = Heading(fwd);
                if (cut)
                {
                    Head = head;
                    Yr = _back = 0.0;
                    _lost = false;
                    if (rig.LookIdle > 0.9)
                        rig.Yaw = (float)head;
                }
                if (lost && !_lost)
                    _hold = went.X * went.X + went.Z * went.Z > 4f ? Math.Atan2(-went.X, -went.Z) : rig.Yaw;
                if (lost)
                    _back = BackT;
                _lost = lost;
                double yr = lost || _back > 0.0 ? 0.0 : AngleDiff(Head, head) / sdt;
                Head = head;
                Yr = Yr + (Math.Clamp(yr, -4.0, 4.0) - Yr) * (1.0 - Math.Exp(-6.0 * dt));
                double want = head;
                double spd = hv.Length();
                if (spd > 3.0 && Vec3.Dot(Vec3.Normalize(hv), fwd) > 0.3f)
                    want = head + AngleDiff(head, Math.Atan2(-hv.X, -hv.Z)) * 0.4;   // between the nose and where you're going
                want += Math.Clamp(Yr * 0.14, -0.3, 0.3);                               // look into the turn
                double pull = 7.0, most = MaxTurn;
                if (lost)
                    (want, pull, most) = (_hold, 2.0, 0.5);
                else if (_back > 0.0)
                {
                    _back -= dt;
                    (want, most) = (head, MaxBack);
                    if (Math.Abs(AngleDiff(rig.Yaw, head)) > 0.15)
                        _back = Math.Max(_back, dt);   // (it ended up facing elsewhere: take the time it needs)
                }
                if (rig.LookIdle > 0.9)
                    rig.Yaw = (float)(rig.Yaw + Math.Clamp(AngleDiff(rig.Yaw, want) * (1.0 - Math.Exp(-pull * dt)), -most * dt, most * dt));
                double tgt = Math.Clamp(spd / baseSpeed, 0.0, 1.4) * 5.0 + (boosting && !lost ? 12.0 : 0.0);
                if (lost)
                    tgt = Math.Min(tgt, Fov);
                Fov = Fov + (tgt - Fov) * (1.0 - Math.Exp(-(tgt > Fov ? 7.0 : 2.5) * dt));
                rig.ExtraFov = Fov;
            }
        }
    }
}
