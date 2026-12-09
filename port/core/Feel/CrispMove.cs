using System;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Core.Feel
{
    /// <summary>The crisp controller's memory between ticks (player.gd:199-202).</summary>
    public struct CrispState
    {
        /// <summary>_crisp_own: the part of your ground velocity that is your own walking.</summary>
        public Vec3 Own;
        /// <summary>_crisp_nv: the velocity it set last tick.</summary>
        public Vec3 Nv;
        /// <summary>_crisp_frame: the tick it ran (a gap = start over from the body's velocity). -10 = never.</summary>
        public long Frame;
        /// <summary>_crisp_dv: the velocity change it asked for (the knock check leaves it out).</summary>
        public Vec3 Dv;

        public static CrispState Fresh => new CrispState { Frame = -10 };
    }

    /// <summary>
    /// The velocity math of the player body's shooter / platformer movement (scripts/entities/player.gd), engine-free:
    /// the kinematic predicted mover (port/PHASE2.md "Player body") calls it on both server and client.
    /// The GDScript returns a FORCE for a RigidBody (<c>(nv - hv) * mass / dt</c>); here the result is the new
    /// horizontal velocity <c>nv</c> (force = (nv - hv) * mass / dt when a dynamic body needs it, see
    /// <see cref="ForceFor"/>). Checked against the real player.gd through golden/snap/crisp and golden/snap/pk_air.
    /// </summary>
    public static class CrispMove
    {
        /// <summary>player.gd:96 PK_AIR_DRAG.</summary>
        public const double PkAirDrag = 0.8;
        /// <summary>player.gd:94 PK_FALL_MAX: fall speed cap (m/s).</summary>
        public const double PkFallMax = 15.0;

        /// <summary>
        /// player.gd:989-1024 _crisp_push: the horizontal velocity the profile wants this tick.
        /// <paramref name="mv"/> = the stick on the floor plane (length &lt;= 1), <paramref name="hv"/> = the current
        /// horizontal velocity (relative to a moving floor), <paramref name="spd"/> = the target speed (walk x carry x mods
        /// x sprint), <paramref name="frame"/> = this physics tick's number.
        /// </summary>
        public static Vec3 Push(Vec3 mv, Vec3 hv, double spd, MoveProfile pf, double dt, long frame, ref CrispState st)
        {
            double stopRate = pf.Walk / pf.TStop;
            Vec3 want = mv * (float)spd;
            double tgt = want.LengthGd();
            Vec3 own;
            if (frame - st.Frame == 1)
            {
                own = st.Own;
                double ol = own.LengthGd();
                if (ol > 0.0001)
                {
                    // what the world did to the velocity we set: the part against your walking eats your own speed
                    double dAlong = (hv - st.Nv).Dot(own / (float)ol);
                    if (dAlong < 0.0)
                        own = own / (float)ol * (float)Math.Max(ol + dAlong, 0.0);
                }
            }
            else
                own = hv.LimitLength(spd);
            Vec3 ext = hv - own;
            if (tgt > 0.0001)
            {
                double s = own.LengthGd();
                own = want.Normalized() * (float)s;
                own = own.MoveToward(want, (s < tgt ? spd / pf.TFull : stopRate) * dt);
            }
            else
                own = own.MoveToward(Vec3.Zero, stopRate * dt);
            ext *= (float)Math.Max(1.0 - pf.Accel * dt, 0.0);
            if ((double)ext.LengthSquared() < 0.0025)
                ext = Vec3.Zero;
            Vec3 nv = (own + ext).LimitLength(Math.Max(tgt, hv.LengthGd()));
            st.Own = own;
            st.Nv = nv;
            st.Frame = frame;
            st.Dv = nv - hv;
            return nv;
        }

        /// <summary>
        /// player.gd:962-971 _pk_air: air steering after your own jump or a drop. <paramref name="airCap"/> = _air_cap
        /// (horizontal speed when you left the ground), <paramref name="walk"/> = your walk speed. Returns the new
        /// horizontal velocity.
        /// </summary>
        public static Vec3 Air(Vec3 mv, Vec3 hv, double walk, double airCap, MoveProfile pf, double dt)
        {
            double cap = GdMath.Clamp(airCap, walk, walk * pf.Sprint);
            if ((double)mv.LengthSquared() > 0.01)
                return hv.MoveToward(mv * (float)cap, pf.AirSteer * dt);
            return hv.MoveToward(Vec3.Zero, PkAirDrag * dt);
        }

        /// <summary>The force the GDScript applied for a velocity change: (nv - hv) * mass / dt (player.gd:971, :1024).</summary>
        public static Vec3 ForceFor(Vec3 nv, Vec3 hv, double mass, double dt) => (nv - hv) * (float)mass / (float)dt;

        /// <summary>
        /// player.gd:1026-1053 _pk_vertical as velocity math: the new vertical speed after this tick's platformer gravity
        /// (heavier rising, a hang at the apex while jump is held, heavier falling, a cap) and the jump cut. The
        /// GDScript let the engine add -g*dt and applied the difference as a force; a kinematic body sets the result.
        /// <paramref name="g"/> = gravity length x gravity_scale (9.8 by default). <paramref name="rise"/> = _pk_rise.
        /// Returns the new vy.
        /// </summary>
        public static double Vertical(double vy, bool jumpHeld, bool onGround, double g, double dt, ref bool rise)
        {
            if (rise)
            {
                if (vy <= 0.0)
                    rise = false;
                else if (!jumpHeld)
                {
                    rise = false;
                    if (vy > PlayerConsts.PkJumpCut)
                        vy = PlayerConsts.PkJumpCut;
                }
            }
            if (onGround && !rise)
                return vy - g * dt;   // (the GDScript added nothing: the engine's own gravity)
            if (g <= 0.0)
                return vy;
            double k = PlayerConsts.PkGUp;
            if (Math.Abs(vy) < PlayerConsts.PkApexV && jumpHeld)
                k = PlayerConsts.PkGApex;
            else if (vy < 0.0)
                k = PlayerConsts.PkGFall;
            return Math.Max(vy - g * k * dt, -PkFallMax);
        }

        /// <summary>player.gd:876-879 _jump with the platformer feel: take-off speed PK_JUMP + PK_JUMP_RUN x how far
        /// between walk and sprint speed you were running. <paramref name="hspeed"/> = horizontal speed.</summary>
        public static double JumpSpeed(double hspeed, MoveProfile pf)
        {
            double run = GdMath.Clamp((hspeed - pf.Walk) / (pf.Walk * (pf.Sprint - 1.0)), 0.0, 1.0);
            return PlayerConsts.PkJump + PlayerConsts.PkJumpRun * run;
        }
    }
}
