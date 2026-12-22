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
        /// <summary>Metres the camera's arm is longer (a boost pulls it back).</summary>
        double Pull { get; set; }
    }

    /// <summary>
    /// S-CAM-VEH (P4-KART-28; camera_rig.gd:163-175, kart_race.gd:661-697): the camera when your body sits in a vehicle.
    /// By default (<see cref="Default"/>) it drifts round behind the vehicle once you haven't looked round for 1.2 s. A mode
    /// can run its own (ModeBase.ChaseCam): the kart race's (<see cref="Kart"/>) follows where the kart is going, looks into turns,
    /// shows a bit of the drift angle, widens the FOV with speed, kicks it out and backs off on a boost; looking round with the mouse / stick wins for 0.9 s. Godot space: a heading is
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

        /// <summary>How the kart's chase widens the view and backs off: degrees at the top speed, more in a boost, metres back in one.</summary>
        public struct Feel
        {
            public double Top, FovTop, FovBoost, Back;
        }

        /// <summary>The kart race's, one per mode instance.</summary>
        public sealed class Kart
        {
            public Vec3 P, V;
            public double Fov, Head, Yr, Pull;
            /// <summary>The kart's speed along the ground as the camera sees it.</summary>
            public double Speed { get; private set; }
            bool _started;
            /// <summary>The heading held through a spin; seconds of easing back left after it.</summary>
            double _hold, _back;
            bool _lost;
            /// <summary>The view never turns faster than this (rad/s): in a race, and coming out of a spin.</summary>
            public const double MaxTurn = 4.5, MaxBack = 2.5, BackT = 0.6;
            /// <summary>How much of the kart's own angle shows (the rest is where it's going), and how far ahead of a turn it looks
            /// (seconds of turning, radians at most).</summary>
            public const double NoseShare = 0.25, Lead = 0.15, LeadMax = 0.42;

            /// <summary>pos / fwd: the kart as drawn this frame (Godot space); boosting: its flags &amp; 32; lost: it's spinning or
            /// sliding (the owner, 2026-12-21: never turn the view with a spinning kart, it makes people sick): the view keeps
            /// looking where the kart was going, no lead into the turn, no FOV kick, and eases back behind it afterwards. The view goes by
            /// where the kart is GOING, not its nose, so a drift hangs across the picture instead of swinging it. A kart put
            /// somewhere else (a rescue): the view is cut there with it. Returns true (the mode runs the camera).</summary>
            public bool Step(IChaseRig rig, Vec3 pos, Vec3 fwd, bool boosting, Feel feel, double dt, bool lost = false)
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
                V = Vec3.Lerp(V, vel, (float)(1.0 - Math.Exp(-14.0 * dt)));
                var hv = new Vec3(V.X, 0, V.Z);
                fwd.Y = 0;
                fwd = fwd.LengthSquared() > 1e-8f ? Vec3.Normalize(fwd) : new Vec3(0, 0, -1);
                double nose = Heading(fwd), spd = Speed = hv.Length();
                // the way it's going; the nose's when it hardly moves, or backs up
                double going = spd > 1.0 && Vec3.Dot(hv, fwd) > 0f ? Math.Atan2(-hv.X, -hv.Z) : nose;
                double head = LerpAngle(nose, going, Math.Clamp((spd - 1.0) / 3.0, 0.0, 1.0));
                if (cut)
                {
                    Head = head = nose;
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
                double want = head + Math.Clamp(AngleDiff(head, nose), -0.9, 0.9) * NoseShare;
                want += Math.Clamp(Yr * Lead, -LeadMax, LeadMax);                       // look into the turn
                double pull = 7.0, most = MaxTurn;
                if (lost)
                    (want, pull, most) = (_hold, 2.0, 0.5);
                else if (_back > 0.0)
                {
                    _back -= dt;
                    (want, most) = (nose, MaxBack);
                    if (Math.Abs(AngleDiff(rig.Yaw, nose)) > 0.15)
                        _back = Math.Max(_back, dt);   // (it ended up facing elsewhere: take the time it needs)
                }
                if (rig.LookIdle > 0.9)
                    rig.Yaw = (float)(rig.Yaw + Math.Clamp(AngleDiff(rig.Yaw, want) * (1.0 - Math.Exp(-pull * dt)), -most * dt, most * dt));
                double k = Math.Clamp(spd / feel.Top, 0.0, 1.0);   // (past the top speed only a boost widens it: not the kick out of a wreck)
                double tgt = k * k * feel.FovTop + (boosting && !lost ? feel.FovBoost : 0.0);
                if (lost)
                    tgt = Math.Min(tgt, Fov);
                Fov = Fov + (tgt - Fov) * (1.0 - Math.Exp(-(tgt > Fov ? 7.0 : 2.5) * dt));
                rig.ExtraFov = Fov;
                double back = boosting && !lost ? feel.Back : 0.0;
                Pull = Pull + (back - Pull) * (1.0 - Math.Exp(-(back > Pull ? 5.0 : 2.0) * dt));
                rig.Pull = Pull;
                return true;
            }
        }
    }
}
