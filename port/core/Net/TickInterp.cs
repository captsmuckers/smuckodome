using System;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// Render-rate interpolation of one body between its last two physics ticks: what Godot's physics interpolation
    /// does for every networked body (main.gd:41-48 turns it on per node; game.gd:263 for entities) and what
    /// scripts/interp.gd <c>drawn()</c> reads. The port needs its own because physics is stepped by script on the
    /// FishNet tick (port/unity/FIRST_OPEN.md step 3), where Unity's Rigidbody interpolation does not run
    /// (port/PHASE2.md "Risks"). Includes game.gd:854-887 <c>_interp_guard</c>: a body that moved further in one tick
    /// than anything moves (1.5 m + 80 m/s x dt) was teleported, so it is drawn at its new place at once
    /// (<c>reset_physics_interpolation</c>). New code apart from that rule.
    /// </summary>
    public sealed class TickInterp
    {
        Vec3 _p0, _p1;
        Quat _r0 = GdQuat.Identity, _r1 = GdQuat.Identity;
        bool _any;

        /// <summary>game.gd:875 lim: metres one tick may move before it counts as a teleport.</summary>
        public static double GuardLimit(double dt) => 1.5 + 80.0 * dt;

        /// <summary>The end of a physics tick: the body's new pose. Returns true if it was treated as a teleport.</summary>
        public bool Push(Vec3 pos, Quat rot, double dt)
        {
            if (!_any)
            {
                Reset(pos, rot);
                return true;
            }
            double lim = GuardLimit(dt);
            if (_p1.DistanceSquaredTo(pos) > lim * lim)
            {
                Reset(pos, rot);
                return true;
            }
            _p0 = _p1;
            _r0 = _r1;
            _p1 = pos;
            _r1 = rot;
            return false;
        }

        /// <summary><c>reset_physics_interpolation()</c>: draw it exactly here from now on (no slide from the old pose).</summary>
        public void Reset(Vec3 pos, Quat rot)
        {
            _p0 = _p1 = pos;
            _r0 = _r1 = rot;
            _any = true;
        }

        /// <summary>Interp.drawn_pos: alpha = how far the render time is past the last tick (0..1, clamped).
        /// Godot draws a body up to one tick behind its newest physics pose; so does this.</summary>
        public Vec3 Position(double alpha) => _p0.Lerp(_p1, Math.Clamp(alpha, 0.0, 1.0));

        /// <summary>Interp.drawn rotation.</summary>
        public Quat Rotation(double alpha) => _r0.SlerpGd(_r1, Math.Clamp(alpha, 0.0, 1.0));

        public Vec3 Newest => _p1;
    }
}
