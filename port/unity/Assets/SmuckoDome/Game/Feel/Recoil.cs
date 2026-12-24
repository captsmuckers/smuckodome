using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Feel
{
    /// <summary>
    /// S-SHOOT (card P4-S-SHOOT-01): scripts/feel/recoil.gd. Client: the gun's kick on the camera, the hit nudge, and
    /// controller aim slowdown. Works on the rig's pitch / yaw from the outside: a kick moves the real aim, so the
    /// server's camera-ray shots follow it, and the recovery takes back only what the burst added. Numbers: Core
    /// <see cref="WeaponFeel"/> (patterns per weapon, RecoverDelay / RecoverRate, ResetT, AdsRecoil).
    /// Pitch in degrees, yaw in radians (the rig's units). A null rig only counts (headless labs).
    /// </summary>
    public sealed class Recoil
    {
        public int ShotI;
        public double LastT = -10.0;
        /// <summary>(up, right) degrees kicked this burst, not yet recovered.</summary>
        public Vec2 Acc;
        /// <summary>(pitch deg, yaw rad) where the burst began.</summary>
        public Vec2 Base;
        Vec2 _nudge, _nudgeAmp;
        double _nudgeT;
        public int Kicks;
        public Vec2 LastKick;
        public static double NudgeT => Flashing.Reduced ? 0.7 : 0.14;   // (a jolt; Reduce flashing: a slow lean)
        public const double PitchMin = -70.0, PitchMax = 40.0;

        static float ClampPitch(double p) => (float)Math.Clamp(p, PitchMin, PitchMax);

        /// <summary>A shot left the gun at clock `now`: kick the camera by the pattern's next row (x scale).</summary>
        public Vec2 Shot(ICameraRig? rig, IReadOnlyDictionary<string, FeelRow> table, string wname, double now, double scale = 1.0)
        {
            if (now - LastT > WeaponFeel.ResetT)
                ShotI = 0;
            if (ShotI == 0 || Acc == Vec2.Zero)
                Base = rig != null ? new Vec2(rig.PitchDeg, rig.Yaw) : Vec2.Zero;
            var k = WeaponFeel.Kick(table, wname, ShotI) * (float)scale;
            ShotI += 1;
            LastT = now;
            Kicks += 1;
            LastKick = k;
            if (rig != null && k != Vec2.Zero)
            {
                rig.PitchDeg = ClampPitch(rig.PitchDeg + k.X);
                rig.Yaw -= (float)GdMath.DegToRad(k.Y);
                Acc += k;
            }
            return k;
        }

        /// <summary>Every frame: drift back once the trigger is off, and play out a nudge.</summary>
        public void Tick(ICameraRig? rig, double dt, double now)
        {
            if (rig == null)
                return;
            if (now - LastT > WeaponFeel.RecoverDelay && Acc.Length() > 0.001f)
            {
                double f = Math.Min(1.0, dt * WeaponFeel.RecoverRate);
                double up = Acc.X * f;
                double right = Acc.Y * f;
                // never back past where the burst began (a player who pulled down already did the work)
                double room = rig.PitchDeg - Base.X;
                up = Acc.X > 0f ? Math.Clamp(up, 0.0, Math.Max(0.0, room)) : 0.0;
                rig.PitchDeg = ClampPitch(rig.PitchDeg - up);
                rig.Yaw += (float)GdMath.DegToRad(right);
                Acc -= new Vec2((float)(Acc.X * f), (float)right);
                if (Acc.Length() < 0.01f)
                    Acc = Vec2.Zero;
            }
            if (_nudgeT > 0.0)
            {
                _nudgeT = Math.Max(0.0, _nudgeT - dt);
                double k = _nudgeT > 0.0 ? Math.Sin(Math.PI * (1.0 - _nudgeT / NudgeT)) : 0.0;
                var want = _nudgeAmp * (float)k;
                var d = want - _nudge;
                rig.PitchDeg = ClampPitch(rig.PitchDeg + d.X);
                rig.Yaw -= (float)GdMath.DegToRad(d.Y);
                _nudge = want;
            }
        }

        /// <summary>Got hit from `from` (world): a small push of the view away from the hit, back within NudgeT.</summary>
        public void Nudge(ICameraRig? rig, Vec3 mePos, Vec3 from, double deg = 1.4)
        {
            if (Flashing.Reduced)
                deg *= 0.43;
            if (rig == null)
                return;
            var to = from - mePos;
            // the camera's right (Godot basis x for a yaw about +Y)
            var right = new Vec3((float)Math.Cos(rig.Yaw), 0f, -(float)Math.Sin(rig.Yaw));
            double side = Math.Clamp(to.Normalized().Dot(right), -1.0, 1.0);
            _nudgeAmp = new Vec2((float)(deg * 0.6), (float)(-side * deg));
            _nudgeT = NudgeT;
        }

        /// <summary>Controller only (never the mouse): while the crosshair is over a target, take back part of this
        /// frame's stick turn (the rig turned it already). look = the right stick this frame; k = the share kept.</summary>
        public static bool AimSlowdown(ICameraRig? rig, double dt, bool overTarget, Vec2 look, double padSens, bool invertY, double k = 0.55)
        {
            if (rig == null || !overTarget || look.Length() <= 0.05f)
                return false;
            double undo = 1.0 - k;
            rig.Yaw += (float)(GdMath.DegToRad(look.X * padSens * dt) * undo);
            rig.PitchDeg = ClampPitch(rig.PitchDeg + look.Y * padSens * 0.6 * dt * (invertY ? -1.0 : 1.0) * undo);
            return true;
        }
    }
}
