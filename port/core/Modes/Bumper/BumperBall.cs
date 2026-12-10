using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>Yoga Ball Sumo ball handling and ball-on-ball punches (games/bumper/game.gd:683-749 vehicle_step,
    /// :780-822 _punch) as pure maths over a <see cref="BallBody"/>: the engine applies the returned forces and copies
    /// the velocity / mass / damp back to the rigid body. The ground check (_on_ground, a shape query :667-681) is an
    /// input. Card P4-BUM-03.</summary>
    public static class BumperBall
    {
        /// <summary>game.gd:73.</summary>
        public const double BallR = 0.8;
        /// <summary>game.gd:74.</summary>
        public const double SeatH = 1.45;
        // Ball handling
        /// <summary>top rolling speed (m/s) (game.gd:79).</summary>
        public const double Top = 8.0;
        public const double Accel = 16.0;
        public const double Air = 0.35;
        /// <summary>added speed (game.gd:82).</summary>
        public const double Dash = 7.5;
        public const double DashCd = 1.6;
        public const double DashT = 0.45;
        public const double JumpCd = 0.55;
        public const double BraceMass = 2.6;
        public const double MaxSpeed = 16.0;
        // Ball-on-ball hits
        /// <summary>extra speed for the victim per m/s of closing speed (game.gd:89).</summary>
        public const double Punch = 0.55;
        public const double Recoil = 0.3;
        public const double DashHit = 1.5;
        public const double Braced = 0.35;

        static readonly Vector3 Up = GdVec.Up;
        static readonly Vector3 Down = GdVec.Down;

        static Vector3 Mul(Vector3 v, double s) => v * (float)s;

        /// <summary>game.gd:683-749 <c>vehicle_step(v, dt)</c> for one of our balls (the caller already found
        /// <paramref name="st"/>, game.gd:684-686). <paramref name="hasDriver"/> = a valid rider; <paramref name="hasInput"/>
        /// = <c>game.inputs</c> has the rider's peer (else m = 0, b = 0); <paramref name="countdown"/> = phase is
        /// "countdown"; <paramref name="ground"/> = _on_ground(v); <paramref name="jump"/> = <c>M.jump</c>;
        /// <paramref name="bt"/> = <c>_bt</c>. <paramref name="dashes"/> is the per-pid dash count.</summary>
        public static BallStepResult VehicleStep(BallState st, BallBody v, bool hasDriver, bool hasInput, Vector2 mIn, int bIn,
            bool countdown, bool ground, double jump, double dt, double bt, GdDict<int, int> dashes)
        {
            var res = new BallStepResult { Handled = true };
            // v.action_cd = 1.0   # vehicle.action() (the cart ram) never fires; Slap is our dash  (engine side)
            res.NetFlags = hasDriver ? 1 : 0;
            if (!hasDriver)
                return res;
            Vector2 m = hasInput ? mIn : Vector2.Zero;
            int b = hasInput ? bIn : 0;
            if (countdown)
            {
                m = Vector2.Zero;
                b = 0;
            }
            int pressed = b & ~st.PrevB;
            st.PrevB = b;
            st.JumpCd = Math.Max(st.JumpCd - dt, 0.0);
            st.DashCd = Math.Max(st.DashCd - dt, 0.0);
            st.DashT = Math.Max(st.DashT - dt, 0.0);
            bool brace = (b & 2) != 0;
            st.Brace = brace;
            v.Mass = st.Mass * (brace ? BraceMass : 1.0);
            v.LinearDamp = brace && ground ? 1.4 : 0.12;
            Vector3 mv = new Vector3(m.X, 0, m.Y).LimitLength(1.0);
            Vector3 vel = v.Vel;
            Vector3 flat = new Vector3(vel.X, 0, vel.Z);
            if (mv.LengthGd() > 0.05)
            {
                Vector3 dir = mv.Normalized();
                double along = flat.Dot(dir);
                double k = Accel * (ground ? 1.0 : Air) * (brace ? 0.3 : 1.0);
                if (along < 0.0)
                    k *= 1.6;   // turning around is quick
                double room = GdMath.Clamp((Top - along) / (Top * 0.35), 0.0, 1.6);
                res.Forces.Add(Mul(Mul(Mul(Mul(dir, mv.LengthGd()), k), room), v.Mass));
                // a little sideways grip so steering feels responsive (still slidey)
                Vector3 side = flat - Mul(dir, along);
                res.Forces.Add(Mul(Mul(-side, ground ? 1.2 : 0.3), v.Mass));
            }
            if ((pressed & 1) != 0 && ground && st.JumpCd <= 0.0)
            {
                st.JumpCd = JumpCd;
                v.Vel = new Vector3(vel.X, (float)(Math.Max(vel.Y, 0.0) + jump), vel.Z);
                res.Fx.Add(new BallFx { Kind = "poof", Pos = v.Pos + Mul(Down, BallR), Size = 0.5 });
            }
            if ((pressed & 4) != 0 && st.DashCd <= 0.0 && !brace)
            {
                Vector3 dd = mv.LengthGd() > 0.2 ? mv.Normalized()
                    : (flat.LengthGd() > 1.0 ? flat.Normalized()
                        : Mul(new Vector3((float)Math.Sin(st.Yaw), 0, (float)Math.Cos(st.Yaw)), -1.0));
                st.DashCd = DashCd;
                st.DashT = DashT;
                v.Vel += Mul(dd, Dash) + Mul(Up, ground ? 0.8 : 0.0);
                dashes[st.Pid] = (dashes.TryGetValue(st.Pid, out int n) ? n : 0) + 1;
                res.Fx.Add(new BallFx { Kind = "poof", Pos = v.Pos - Mul(dd, 0.9), Size = 0.8 });
            }
            flat = new Vector3(v.Vel.X, 0, v.Vel.Z);
            double cap = MaxSpeed;
            if (st.SoakT > 0.0)
            {
                st.SoakT -= dt;
                cap = st.SoakCap;
            }
            if (flat.LengthGd() > cap)
            {
                Vector3 f2 = Mul(flat.Normalized(), cap);
                v.Vel = new Vector3(f2.X, v.Vel.Y, f2.Z);
            }
            if (flat.LengthGd() > 0.8)
                st.Yaw = GdMath.LerpAngle(st.Yaw, Math.Atan2(-flat.X, -flat.Z), GdMath.Clamp(dt * 6.0, 0.0, 1.0));
            else if (mv.LengthGd() > 0.2)
                st.Yaw = GdMath.LerpAngle(st.Yaw, Math.Atan2(-mv.X, -mv.Z), GdMath.Clamp(dt * 6.0, 0.0, 1.0));
            double bob = ground ? Math.Sin(bt * 9.0 + st.Pid) * 0.03 : 0.0;
            res.Seat = true;
            res.SeatYaw = st.Yaw;
            res.SeatPos = v.Pos + Mul(Up, SeatH - (brace ? 0.12 : 0.0) + bob);
            return res;
        }

        /// <summary>game.gd:780-822 <c>_punch(a, sa, b, sb, n, rel, ca, cb)</c>: changes both velocities (and the
        /// braced victim's soak), records <c>last_hit</c> at <paramref name="clock"/> and returns the poof fx. (The
        /// bumper_knock lab's <c>_lab._last_rel = rel</c> is the caller's.)</summary>
        public static BallFx PunchHit(BallBody a, BallState sa, BallBody b, BallState sb, Vector3 n, double rel, double ca, double cb,
            double clock, GdDict<int, BumperHit> lastHit)
        {
            Vector3 nf = new Vector3(n.X, 0, n.Z);
            Vector3 flatN = nf.LengthGd() > 0.1 ? nf.Normalized() : n;
            bool headOn = Math.Min(ca, cb) > 0.4 * Math.Max(ca, cb);
            bool aAtt = ca >= cb;
            BallBody att = aAtt ? a : b;
            BallBody vic = aAtt ? b : a;
            BallState sAtt = aAtt ? sa : sb;
            BallState sVic = aAtt ? sb : sa;
            Vector3 away = aAtt ? flatN : -flatN;   // from attacker to victim
            double kv = Punch;
            double ka = Recoil;
            if (headOn)
            {
                kv = Punch * 0.7;
                ka = Punch * 0.7;
            }
            if (sAtt.DashT > 0.0)
            {
                kv *= DashHit;
                ka *= 0.5;
            }
            if (sVic.Brace)
            {
                kv *= Braced;
                ka *= 1.6;
            }
            if (sAtt.Brace)
                ka *= Braced;
            double dvV = rel * kv;
            double dvA = rel * ka;
            vic.Vel += Mul(away, dvV) + Mul(Up, Math.Min(dvV * 0.22, 2.5));
            if (sVic.Brace)
            {
                // planted: for a moment it can't be knocked faster than this (the physics hit included)
                sVic.SoakT = 0.15;
                sVic.SoakCap = dvV + 1.5;
                Vector3 lv = vic.Vel;
                Vector3 fl = new Vector3(lv.X, 0, lv.Z).LimitLength(dvV + 1.5);
                vic.Vel = new Vector3(fl.X, lv.Y, fl.Z);
            }
            att.Vel += Mul(-away, dvA) + Mul(Up, Math.Min(dvA * 0.15, 1.5));
            lastHit[sVic.Pid] = new BumperHit { By = sAtt.Pid, At = clock, Kind = "ball" };
            if (headOn)
                lastHit[sAtt.Pid] = new BumperHit { By = sVic.Pid, At = clock, Kind = "ball" };
            Vector3 mid = (a.Pos + b.Pos) * 0.5f;
            return new BallFx { Kind = "poof", Pos = mid, Size = GdMath.Clamp(rel / 6.0, 0.4, 1.6) };
        }
    }
}
