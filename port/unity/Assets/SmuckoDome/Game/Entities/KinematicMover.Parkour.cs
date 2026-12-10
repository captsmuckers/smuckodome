using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using C = SmuckoDome.Core.Feel.ClimbTable;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Cards P4-S-CLIMB-01..03 on the predicted mover: player.gd:1056-1131 _parkour_step / _air_ledge / _parkour_off,
    /// :1145-1256 _ledge / _fits / _start_mantle / _mantle_tick, :1257-1389 _climb_find / _climb_n / _climb_tick /
    /// _top_out. Numbers: Core ClimbTable (scripts/feel/climb.gd). Same order and maths as the GDScript; where Godot
    /// set linear_velocity and cancelled gravity, the mover sets S.Vel and moves by it (KinematicMover.Finish).
    /// Climb volumes are <see cref="ClimbVolume"/> triggers on their own layer; the state names one by its Id.
    /// </summary>
    public sealed partial class KinematicMover
    {
        Vec3 _pkMv;
        bool _pkSprint;
        /// <summary>Where the body faces (player.gd facing): -n on a climb, else the way it moves (not state: looks, the
        /// rope normal's fallback).</summary>
        public Vec3 Facing = new Vec3(0, 0, -1);
        /// <summary>The last top-out / mantle target (labs).</summary>
        public Vec3 LastTop;

        /// <summary>player.gd:1118-1123 _parkour_off.</summary>
        public void ParkourOff()
        {
            S.Climb = -1;
            S.Lunge = false;
            S.Mantling = false;
            S.PushT = 0.0;
        }

        public bool Climbing => S.Climb >= 0;
        public bool Mantling => S.Mantling;

        /// <summary>player.gd:1056-1110 _parkour_step. True = it moved you this tick (S.Vel set).</summary>
        bool ParkourStep(Vec3 mv, Vec3 hv, bool ground, bool sprint, double dt)
        {
            S.Regrab = Math.Max(S.Regrab - dt, 0.0);
            S.LeapFromT = Math.Max(S.LeapFromT - dt, 0.0);
            S.CatchT = Math.Max(S.CatchT - dt, 0.0);
            _pkMv = mv;
            _pkSprint = sprint;
            if (S.Mantling && MantleTick(dt))
                return true;
            if (S.Climb >= 0)
                return ClimbTick(mv);
            if (S.Lunge && (S.Vel.Y <= 0.5f || ground))
                S.Lunge = false;
            var flat = new Vec3(mv.X, 0, mv.Z);
            Vec3 dir;
            if (flat.Length() >= 0.3f)
            {
                dir = Vec3.Normalize(flat);
                S.CatchDir = dir;
                S.CatchT = C.CatchGrace;
            }
            else if (!ground && S.AirT > 0.0 && S.CatchT > 0.0)
                dir = S.CatchDir;
            else
            {
                S.PushT = 0.0;
                return false;
            }
            if (S.Regrab <= 0.0 && !S.Lunge && flat.Length() >= 0.3f)
            {
                var c = ClimbFind(S.LeapFromT > 0.0 ? S.LeapFrom : -1);
                // on the ground you push into it; in the air anything but pushing away grabs it
                if (c != null && Vec3.Dot(flat, -ClimbN(c)) > (ground ? 0.35f : -0.1f))
                {
                    S.Climb = c.Id;
                    Stats.Climbs++;
                    S.JumpBuf = 0.0;
                    return ClimbTick(mv);
                }
            }
            if (!ground && S.AirT > 0.0)
            {
                S.PushT = 0.0;
                if (S.Vel.Y > -C.CatchFallMax && AirLedge(dir) is Vec3 top)
                {
                    StartMantle(top, dir);
                    return MantleTick(0.0);
                }
            }
            else if (ground)
            {
                // walking into something: under the knee at once, waist-high at once when you run at it, else after
                // pushing into it for step_push_t
                double feet = S.Pos.Y - 0.85;
                if (!(Ledge(dir, C.StepLow - 0.85, C.StepMax - 0.85, C.MantleReach) is Vec3 top))
                {
                    S.PushT = 0.0;
                    return false;
                }
                double h = top.Y - feet;
                bool run = Vec3.Dot(hv, dir) >= C.StepRunV;
                S.PushT = hv.Length() < 1.2f ? S.PushT + dt : 0.0;
                if ((h <= C.StepKnee || run || S.PushT >= C.StepPushT) && S.JumpBuf <= 0.0)
                {
                    S.PushT = 0.0;
                    StartMantle(top, dir, h <= C.StepKnee);
                    return MantleTick(0.0);
                }
            }
            return false;
        }

        /// <summary>player.gd:1113-1114 _air_ledge: the wider catch in the air.</summary>
        public Vec3? AirLedge(Vec3 dir) => Ledge(dir, C.CatchLow, C.CatchUp, C.CatchReach);

        // ------------------------------------------------------------------ the mantle (P4-S-CLIMB-02)

        /// <summary>player.gd:1139-1162 _ledge: a ledge top in direction dir your hands reach (between lo and hi over your
        /// centre, flat, nothing in the way at its height, room for your body on it): the spot to stand, or null.</summary>
        public Vec3? Ledge(Vec3 dir, double lo, double hi, double[] reach)
        {
            var pos = S.Pos;
            foreach (double r in reach)
            {
                var a = pos + dir * (float)r;
                var from = a + new Vec3(0, (float)(hi + 0.05), 0);
                float len = (float)(hi + 0.05 - lo);
                if (len <= 0f || !Ray(from, new Vec3(0, -1, 0), len, out var hit, worldOnly: true, noPlayers: true) || hit.normal.y < 0.7f)
                    continue;
                var top = hit.point.ToGd() + dir * 0.15f;
                var eye = new Vec3(pos.X, top.Y + 0.25f, pos.Z);
                var to = top + new Vec3(0, 0.25f, 0);
                var d = to - eye;
                float dl = d.Length();
                if (dl > 1e-4f && Ray(eye, d / dl, dl, out _))
                    continue;   // a wall between you and it at that height
                if (!Fits(top + new Vec3(0, 0.93f, 0)))
                    continue;
                return top;
            }
            return null;
        }

        /// <summary>player.gd:1165-1175 _fits: a capsule r 0.34 h 1.6 at c touches nothing solid.</summary>
        public bool Fits(Vec3 c)
        {
            var u = c.ToUnity();
            const float r = 0.34f, half = 0.8f;
            int n = _scene().OverlapCapsule(u + Vector3.up * (half - r), u - Vector3.up * (half - r), r, _cols, _solidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Solid(_cols[i], false))
                    return false;
            return true;
        }

        /// <summary>player.gd:1179-1200 _start_mantle (step: a knee-high step-up).</summary>
        void StartMantle(Vec3 top, Vec3 dir, bool step = false)
        {
            double rise = top.Y + 0.9 - S.Pos.Y;
            double k = GdMath.Clamp((rise - C.MantleRiseWaist) / (C.MantleRiseHead - C.MantleRiseWaist), 0.0, 1.0);
            double T = GdMath.Lerp(C.MantleTWaist, C.MantleTHead, k);
            if (rise < C.MantleRiseWaist)
                T *= Math.Max(rise / C.MantleRiseWaist, 0.35);
            double hs = new Vec3(S.Vel.X, 0, S.Vel.Z).Length();
            if (S.AirT > 0.0)
                hs = Math.Max(hs, S.AirCap);
            S.Mantling = true;
            S.MTop = top;
            S.MDir = dir;
            S.MT = 0.0;
            S.MTT = T;
            S.MRise = Math.Max(rise, 0.05);
            S.MHs = hs;
            S.MStep = step;
            S.Climb = -1;
            S.Lunge = false;
            S.JumpBuf = 0.0;
            LastTop = top;
            if (step)
                Stats.Steps++;
            else
                Stats.Mantles++;
        }

        /// <summary>player.gd:1206-1256 _mantle_tick. False = done (or gave up after mantle_max_t): normal movement.</summary>
        bool MantleTick(double dt)
        {
            S.MT += dt;
            var top = S.MTop;
            var dir = S.MDir;
            var pos = S.Pos;
            double wantY = top.Y + 0.9;
            var flat = new Vec3(top.X - pos.X, 0, top.Z - pos.Z);
            var held = new Vec3(_pkMv.X, 0, _pkMv.Z);
            bool hold = held.Length() >= 0.3f;
            var outDir = hold && Vec3.Dot(Vec3.Normalize(held), dir) > -0.2f ? Vec3.Normalize(held) : dir;
            double outV = 0.0;
            if (hold)
            {
                double walk = Pf.Walk * (_pkSprint ? Pf.Sprint : 1.0) * GdMath.Clamp(held.Length(), 0.0, 1.0);
                outV = GdMath.Clamp(Math.Max(S.MHs, walk), C.MantleFwdMin, C.MantleExitMax);
            }
            double past = -Vec3.Dot(flat, dir);
            bool upDone = pos.Y >= wantY - 0.08;
            if (S.MT > C.MantleMaxT || (upDone && (hold ? past >= -0.12 : flat.Length() < 0.1f)))
            {
                S.Mantling = false;
                S.JumpCd = Math.Max(S.JumpCd, 0.1);
                if (hold)
                {
                    // a narrow perch (a beam, a lamp): no floor a step ahead = you stop on it instead of running off
                    var ahead = pos + outDir * (float)C.MantleEdgeLook;
                    if (!Ray(ahead, new Vec3(0, -1, 0), 1.2f, out _, worldOnly: true))
                        outV = Math.Min(outV, C.MantleEdgeV);
                    S.Vel = outDir * (float)outV;
                }
                return false;
            }
            Vec3 v;
            if (!upDone)
            {
                double vy = Math.Min(S.MRise / S.MTT * 1.2, C.MantleUpMax);
                vy = Math.Min(vy, (wantY - pos.Y) * 20.0 + 1.0);
                double clear = GdMath.Clamp(1.0 - (top.Y - 0.3 - (pos.Y - 0.85)) / 0.5, 0.25, 1.0);
                double fwd = (hold ? outV : C.MantleFwdMin) * clear;
                v = dir * (float)fwd + new Vec3(0, (float)vy, 0);
            }
            else if (hold)
                v = Vec3.Normalize(dir * 0.5f + outDir * 0.5f) * (float)outV + new Vec3(0, 0.2f, 0);
            else
                v = (flat.LengthSquared() > 1e-10f ? Vec3.Normalize(flat) : Vec3.Zero) * (float)Math.Min(C.MantleFwdMin, flat.Length() * 14.0 + 0.4) + new Vec3(0, 0.2f, 0);
            S.Vel = v;
            return true;
        }

        // ------------------------------------------------------------------ climbing (P4-S-CLIMB-03)

        readonly Collider[] _climbCols = new Collider[8];

        /// <summary>player.gd:1260-1277 _climb_find: the climb volume round your chest (r 0.45 at +0.25), the one you're
        /// on first; skip = the one you just leapt off.</summary>
        ClimbVolume? ClimbFind(int skip)
        {
            var c = (S.Pos + new Vec3(0, 0.25f, 0)).ToUnity();
            int n = _scene().OverlapSphere(c, 0.45f, _climbCols, 1 << ClimbVolume.Layer, QueryTriggerInteraction.Collide);
            ClimbVolume? first = null;
            int firstId = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var v = _climbCols[i].GetComponent<ClimbVolume>();
                if (v == null)
                    continue;
                if (v.Id == S.Climb)
                    return v;
                if (v.Id != skip && v.Id < firstId)   // (lowest id: the same pick on every peer)
                {
                    first = v;
                    firstId = v.Id;
                }
            }
            return first;
        }

        /// <summary>player.gd:1281-1287 _climb_n: the volume's climb_n, else away from its axis (ropes).</summary>
        Vec3 ClimbN(ClimbVolume c)
        {
            if (c.N != Vec3.Zero)
                return c.N;
            var n = S.Pos - c.Center;
            n.Y = 0f;
            return n.Length() > 0.05f ? Vec3.Normalize(n) : -Facing;
        }

        /// <summary>The climb's normal for the bots (LavaPlayer.ClimbN), or zero when not climbing.</summary>
        public Vec3 ClimbNormal()
        {
            if (S.Climb < 0)
                return Vec3.Zero;
            var c = ClimbFind(-1);
            return c != null ? ClimbN(c) : Vec3.Zero;
        }

        /// <summary>player.gd:1292-1370 _climb_tick: push toward it = up, away = down (or step off at the bottom),
        /// sideways along a wall; jump = the three climb jumps; at the top you get off onto whatever's there.</summary>
        bool ClimbTick(Vec3 mv)
        {
            var cur = ClimbFind(-1);
            var flat = new Vec3(mv.X, 0, mv.Z);
            if (cur == null)
            {
                bool was = S.Climb >= 0;
                S.Climb = -1;
                if (S.Vel.Y > 0.5f && was && TopOut(flat, Vec3.Zero) is (Vec3 top, Vec3 d))
                {
                    StartMantle(top, d);
                    return MantleTick(0.0);
                }
                return false;
            }
            S.Climb = cur.Id;
            var n = ClimbN(cur);
            bool rope = cur.N == Vec3.Zero;
            if (S.JumpBuf > 0.0)
            {
                var jSide = Vec3.Cross(n, new Vec3(0, 1, 0));
                double towardJ = flat.Length() > 0.3f ? Vec3.Dot(flat, -n) : 0.0;
                double sideJ = flat.Length() > 0.3f && !rope ? Vec3.Dot(flat, jSide) : 0.0;
                S.LeapFrom = cur.Id;
                S.LeapFromT = C.Regrab;
                if (towardJ > 0.5 && towardJ >= Math.Abs(sideJ))
                {
                    S.Vel = new Vec3(0, (float)Math.Sqrt(2.0 * Gravity * PlayerConsts.PkGUp * C.LungeRise), 0) - n * 0.4f;
                    S.Lunge = true;
                    S.Regrab = C.LungeRegrab;
                    S.LeapFromT = 0.0;   // (the same climb catches you again at the top of the lunge)
                }
                else if (Math.Abs(sideJ) > 0.5)
                {
                    var ls = C.LeapSide;
                    S.Vel = jSide * Math.Sign(sideJ) * ls.X + new Vec3(0, ls.Y, 0);
                    S.Regrab = C.LungeRegrab;
                }
                else
                {
                    var o = n;
                    if (flat.Length() > 0.3f && Vec3.Dot(flat, -n) < 0.5f)
                        o = Vec3.Normalize(flat);
                    S.Vel = o * C.Leap.X + new Vec3(0, C.Leap.Y, 0);
                    S.Regrab = C.Regrab;
                }
                S.Climb = -1;
                S.JumpBuf = 0.0;
                S.JumpCd = JumpCooldown;
                S.AirT = CoyoteT + 1.0;
                Stats.Jumps++;
                return true;
            }
            double toward = Vec3.Dot(flat, -n);
            double vy = 0.0;
            double climbV = _pkSprint ? C.ClimbSprint : C.ClimbSpeed;
            if (toward > 0.3)
                vy = climbV * GdMath.Clamp(toward * 1.3, 0.0, 1.0);
            else if (toward < -0.3)
            {
                if (S.AirT <= 0.0)
                {
                    S.Climb = -1;
                    S.Regrab = 0.3;
                    return false;   // at the bottom: step off
                }
                vy = -climbV;
            }
            if (vy > 0.0 && S.Pos.Y + 0.25 >= cur.Top)
            {
                if (TopOut(flat, n) is (Vec3 top, Vec3 d))
                {
                    StartMantle(top, d);
                    return MantleTick(0.0);
                }
                vy = 0.0;   // nothing to get onto: you stay at the top
            }
            var v = new Vec3(0, (float)vy, 0);
            if (!rope)
            {
                var sideDir = Vec3.Cross(n, new Vec3(0, 1, 0));
                v += sideDir * Vec3.Dot(flat, sideDir) * (float)(_pkSprint ? C.ClimbSideSprint : C.ClimbSide);
                v += -n * 0.3f;   // hug the ladder
            }
            else
            {
                var cc = cur.Center;
                double d = new System.Numerics.Vector2(S.Pos.X - cc.X, S.Pos.Z - cc.Z).Length();
                v += -n * (float)GdMath.Clamp((d - 0.35) * 4.0, -1.0, 1.5);
            }
            S.Vel = v;
            Facing = -n;
            return true;
        }

        static readonly List<Vec3> _dirs = new List<Vec3>(16);

        /// <summary>player.gd:1374-1389 _top_out: the best place to stand within reach: where you push first, then into
        /// the ladder, the sides, behind, then 8 ways round. (spot, direction) or null.</summary>
        (Vec3, Vec3)? TopOut(Vec3 flat, Vec3 n)
        {
            _dirs.Clear();
            if (flat.Length() > 0.3f)
                _dirs.Add(Vec3.Normalize(flat));
            if (n != Vec3.Zero)
            {
                _dirs.Add(-n);
                _dirs.Add(Vec3.Cross(n, new Vec3(0, 1, 0)));
                _dirs.Add(-Vec3.Cross(n, new Vec3(0, 1, 0)));
                _dirs.Add(n);
            }
            for (int k = 0; k < 8; k++)
                _dirs.Add(new Vec3((float)Math.Cos(k * GdMath.TAU / 8.0), 0, (float)Math.Sin(k * GdMath.TAU / 8.0)));
            foreach (var d in _dirs)
                if (Ledge(d, -1.0, C.MantleUp + 0.2, C.TopoutReach) is Vec3 top)
                    return (top, d);
            return null;
        }
    }
}
