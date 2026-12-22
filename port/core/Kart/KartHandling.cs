using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>One handling event: what, and how much.</summary>
    public readonly struct KartEvent
    {
        public readonly string Name;
        public readonly double K;
        public KartEvent(string name, double k) { Name = name; K = k; }
    }

    /// <summary>What a kart's boosts, drift, hops and tricks are doing: the part of its state the race rules touch too.</summary>
    public sealed class KartBoostState
    {
        public const double BoostPowDefault = 1.3;
        public KartTune Tune;
        public double BoostT, BoostPow = BoostPowDefault, BogT, Dir, Top, BaseTop, YawW, Charge;
        public bool Drift, Gnd;
        public int Lvl;
        /// <summary>Boosts on top of one another (0 = one, or none), and the shove the last one still owes.</summary>
        public int Stack;
        public double Kick;
        /// <summary>Seconds in the air; whether a hop put it there; the trick it's doing (0 = none, else which: <see cref="KartHandling"/>).</summary>
        public double AirT;
        public bool Hop;
        public int Trick;
        /// <summary>The last pad it drove over and how long that one stays spent; a jump pad's push it hasn't had yet.</summary>
        public int Pad = -1;
        public double PadT, JumpV;

        public KartBoostState(double top, KartTune? tune = null) { Top = top; BaseTop = top; Tune = tune ?? KartTune.Default; }

        /// <summary>A boost of t seconds at pow x top speed. On top of one that still runs it's wilder: stronger each time, and part of
        /// the old one's time is added, both up to a cap (KartTune: Stack...).</summary>
        public void Give(double t, double pow)
        {
            if (BoostT > 0.0)
            {
                Stack = Math.Min(Stack + 1, 4);
                BoostPow = Math.Max(Math.Max(pow, BoostPow), Math.Min(Math.Max(pow, BoostPow) + Tune.StackPow, Tune.StackMax));
                BoostT = Math.Max(BoostT, Math.Min(Math.Max(t, Tune.StackCap), t + BoostT * Tune.StackKeep));
            }
            else
            {
                Stack = 0;
                BoostPow = pow;
                BoostT = t;
            }
            Kick = Tune.BoostKick;
        }

        /// <summary>Put somewhere else (a respawn): nothing going on.</summary>
        public void Clear()
        {
            Drift = Hop = false;
            Charge = BoostT = Kick = AirT = PadT = JumpV = 0.0;
            Lvl = Stack = Trick = 0;
            Pad = -1;
        }
    }

    /// <summary>The handling state of one kart: <see cref="B"/> (the same object as the racer's <c>KartRacer.C</c>) and the handling's
    /// own.</summary>
    public sealed class KartDriveState
    {
        public readonly KartBoostState B;
        /// <summary>The spin-out's turn rate: whole turns in its time (0 = not spinning).</summary>
        public double SpinW;
        public double Steer, HopT, SpinT, AccelK = 1.0, GripK = 1.0, SteerK = 1.0, WallCd, Slip, Wob, WallT;
        /// <summary>The stick held against a new drift this long; after a drift, how long the kart still straightens; no drift until.</summary>
        public double WrongT, RecT, DriftCd;
        /// <summary>How the drift goes round now (rad/s into it), easing after the stick (KartTune.DriftEase).</summary>
        public double Arc;
        /// <summary>Since the last drift ended (s), and how young (seconds of sparks) this one may still go over: pressed again right after another, the
        /// thumb is on its way across.</summary>
        public double Since = 9.0, Mind;
        /// <summary>How firmly the steering help holds the wheel now (0..1; KartHelp).</summary>
        public double Hand;
        /// <summary>Boosted drifts one after another without touching a wall, and how long the next may take to begin.</summary>
        public int Chain;
        public double ChainT;
        public bool Locked;
        /// <summary>The moving belt under it (KartBelts.cs): a factor on <c>B.Top</c>, under a boost like the grass's. Never sent: the server and
        /// the driver's own screen each read it off the race clock where the kart is.</summary>
        public double BeltK = 1.0;
        /// <summary>Tricks done (which one comes next).</summary>
        public int Tricks;
        public Vector3 WallDir = GdVec.Forward, WallN = GdVec.Back;
        public readonly List<KartEvent> Events = new List<KartEvent>();

        public KartDriveState(KartBoostState b) { B = b; }
        public KartDriveState(double top, KartTune? tune = null) : this(new KartBoostState(top, tune)) { }

        public void Clear()
        {
            B.Clear();
            Steer = HopT = SpinT = SpinW = Slip = Wob = WallT = WrongT = RecT = DriftCd = ChainT = 0.0;
            Chain = 0;
            Since = 9.0;
            Hand = 0.0;
        }
    }

    /// <summary>Steer (-1 left .. 1 right), gas (-1 .. 1), the drift button (held; pressed this tick).</summary>
    public struct KartInput
    {
        public double Steer, Thr;
        public bool Drift, DriftP;
        public static KartInput From((double Steer, double Thr, bool Drift, bool DriftP) c)
            => new KartInput { Steer = c.Steer, Thr = c.Thr, Drift = c.Drift, DriftP = c.DriftP };
        public static KartInput From(KartBotInput b) => new KartInput { Steer = b.Steer, Thr = b.Thr, Drift = b.Drift, DriftP = b.DriftP };
    }

    /// <summary>Where a kart is and how it moves (W: its spin).</summary>
    public struct KartPose
    {
        public Vector3 P, V, W;
        public Quaternion Q;
    }

    /// <summary>The level as the handling feels it: Unity's colliders in the game, a track's own ground in the tests.</summary>
    public interface IKartWorld
    {
        /// <summary>The first solid ground from a to b.</summary>
        bool Ray(Vector3 from, Vector3 to, out Vector3 pos, out Vector3 nrm);
        /// <summary>The wall the kart will touch this tick (its normal, level); a floor or a ramp is no wall.</summary>
        bool Wall(in KartPose at, Vector3 up, Vector3 vel, double dt, out Vector3 nrm);
    }

    /// <summary>
    /// The karts' handling (redesigned 2026-12-21: the owner drove the ported one and found it slow and stiff, its drift hardly there).
    /// One step for one kart and one tick; the server and a driver's own client run the same one (prediction), and so do the
    /// tests. All the numbers are <see cref="KartTune"/>'s.
    /// <para>Every tick it sets the kart's velocity and spin outright: ray suspension, always upright on the ground under it. Gripping,
    /// the kart turns its nose and the way it's going follows (a little slide at speed). Drifting is the other way round: the
    /// stick bends the way it's going, tighter or wider, and the body hangs across it at an angle, so a drift can't stall, stick or run
    /// away. It starts the moment the button is held and the stick is over, in either order, on the ground or in the air;
    /// letting go fires what its sparks have earned, and pressing again the other way goes over to that side.</para>
    /// </summary>
    public static class KartHandling
    {
        /// <summary>The body's middle over the ground (the model's wheels touch down there).</summary>
        public const double RideH = 0.42;
        public static readonly Vector2[] Probes = { new Vector2(-0.45f, -0.62f), new Vector2(0.45f, -0.62f), new Vector2(-0.45f, 0.62f), new Vector2(0.45f, 0.62f) };
        /// <summary>The suspension (1/s^2), critically damped; how hard it holds a kart down over a crest.</summary>
        public const double Spring = 300.0, Damp = 34.0, Hold = 30.0;
        /// <summary>Into a wall steeper than this (sine) it bounces; under it, it slides along.</summary>
        public const double WallGlance = 0.95;
        public const double G = 9.8;
        /// <summary>The tricks: rolls to the left and right, a backflip, a flat spin, standing up on the seat.</summary>
        public const int RollLeft = 1, RollRight = 2, Flip = 3, Whirl = 4, Surf = 5;

        static void Ev(KartDriveState c, string name, double k = 1.0) => c.Events.Add(new KartEvent(name, k));

        public static int DriftLevel(double charge, KartTune t)
        {
            int lvl = 0;
            for (int k = 0; k < t.Tier.Length; k++)
                if (charge >= t.Tier[k])
                    lvl = k + 1;
            return lvl;
        }

        /// <summary>The shortest signed turn from `from` to `to`.</summary>
        public static double AngleDifference(double from, double to)
        {
            double d = GdMath.FMod(to - from, GdMath.TAU);
            return GdMath.FMod(2.0 * d, GdMath.TAU) - d;
        }

        static double Three(double into, double wide, double mid, double tight) => into < 0.0 ? GdMath.Lerp(mid, wide, -into) : GdMath.Lerp(mid, tight, into);

        /// <summary>How fast a drift goes round (rad/s) with the stick `into` it (-1 .. 1), and the stick that gives a rate (the CPUs').</summary>
        public static double DriftRate(KartTune t, double into) => Three(into, t.DriftWide, t.DriftMid, t.DriftTight);
        public static double DriftStickFor(KartTune t, double rate)
        {
            double k = GdMath.Clamp(rate < t.DriftMid ? -(t.DriftMid - rate) / (t.DriftMid - t.DriftWide) : (rate - t.DriftMid) / (t.DriftTight - t.DriftMid), -1.0, 1.0);
            return GdMath.Sign(k) * Math.Pow(Math.Abs(k), 1.0 / t.DriftCurve);
        }

        /// <summary>How fast a spin-out of t seconds turns (rad/s): whole turns, so it ends up facing on.</summary>
        public static double SpinRate(double t) => Math.PI * 2.0 * Math.Max(1.0, Math.Round(9.0 * t / (Math.PI * 2.0))) / t;

        /// <summary>The turn rate gripping at full lock (rad/s) at speed v.</summary>
        public static double GripRate(KartTune t, double v, double top)
            => GdMath.Lerp(t.TurnLow, t.TurnTop, GdMath.Clamp((v - 6.0) / Math.Max(top - 6.0, 1.0), 0.0, 1.0)) * GdMath.Clamp(v / 3.0, 0.0, 1.0);

        static Vector3 Xf(Vector3 o, Quaternion q, Vector3 local) => o + Vector3.Transform(local, q);

        /// <summary>The four suspension rays: hits, mean normal, mean distance.</summary>
        public static (int Hits, Vector3 N, double D) Probe(in KartPose v, IKartWorld world)
        {
            var up = Vector3.Transform(GdVec.Up, v.Q);
            int hits = 0;
            var nsum = Vector3.Zero;
            double dsum = 0.0;
            foreach (var pr in Probes)
            {
                var from = Xf(v.P, v.Q, new Vector3(pr.X, 0.35f, pr.Y));
                if (!world.Ray(from, from - up * (float)(0.35 + RideH + 0.55), out var hp, out var hn))
                    continue;
                hits += 1;
                nsum += hn;
                dsum += (from - hp).Dot(up) - 0.35;
            }
            if (hits == 0)
                return (0, GdVec.Up, 99.0);
            return (hits, (nsum / hits).Normalized(), dsum / hits);
        }

        /// <summary>The speed after a tick of engine, brake or boost.</summary>
        static double Pull(KartDriveState c, KartTune t, double v, double top, double thr, bool boosting, bool spinning, double dt)
        {
            var bs = c.B;
            if (boosting && thr > -0.05)
            {
                if (bs.Kick > 0.0)
                    v = Math.Max(v, Math.Min(v + bs.Kick, top));
                v = v < top ? GdMath.MoveToward(v, top, t.BoostAccel * dt) : v;
            }
            bs.Kick = 0.0;
            if (thr > 0.05)
            {
                double tgt = top * thr;
                if (v < tgt)
                {
                    double a = t.Accel * top * GdMath.Clamp(1.0 - v / (1.25 * top), 0.12, 1.0) * c.AccelK;
                    if (bs.BogT > 0.0)
                        a *= 0.35;
                    return Math.Min(v + a * dt, tgt);
                }
                return GdMath.MoveToward(v, tgt, (top < bs.BaseTop * 0.9 ? t.GrassDecay : t.OverDecay) * dt);   // (on the grass / after a boost)
            }
            if (thr < -0.05)
                return v > 0.5 ? GdMath.MoveToward(v, 0.0, t.Brake * dt) : GdMath.MoveToward(v, -t.Reverse * -thr, 14.0 * dt);
            return boosting ? v : GdMath.MoveToward(v, 0.0, (!spinning ? t.Coast : 9.0) * dt);
        }

        /// <summary>Which trick: the stick left or right rolls, pulled back flips, else the next of the others.</summary>
        static int PickTrick(KartDriveState c, double steer, double thr)
            => steer < -0.4 ? RollLeft : steer > 0.4 ? RollRight : thr < -0.3 ? Flip : c.Tricks % 3 == 0 ? Whirl : c.Tricks % 3 == 1 ? Surf : Flip;

        /// <summary>One physics tick: the kart's new velocity and spin (whoever owns the body moves it). Events go in c.Events: hop, drift,
        /// flick (it began the wrong way and went over), tier (level), boost (level), drift_end, trick (which), trick_land (seconds of air), jump, wall, land.</summary>
        public static void Step(ref KartPose v, KartDriveState c, KartInput inp, double dt, IKartWorld world)
        {
            var bs = c.B;
            var t = bs.Tune;
            double g = G * t.Gravity;
            var up = Vector3.Transform(GdVec.Up, v.Q);
            var bz = Vector3.Transform(GdVec.Back, v.Q);
            var vel = v.V;
            var pr = Probe(v, world);
            c.HopT = Math.Max(0.0, c.HopT - dt);
            c.WallCd = Math.Max(0.0, c.WallCd - dt);
            c.DriftCd = Math.Max(0.0, c.DriftCd - dt);
            c.RecT = Math.Max(0.0, c.RecT - dt);
            c.Since = bs.Drift ? 0.0 : c.Since + dt;
            if (!bs.Drift && (c.ChainT -= dt) <= 0.0)
                c.Chain = 0;
            bs.BogT = Math.Max(0.0, bs.BogT - dt);
            bool wasGnd = bs.Gnd;
            double reach = RideH + (wasGnd ? 0.35 : 0.12);   // (stick over crests once down; land only when close)
            bool gnd = pr.Hits >= 2 && pr.D < reach && !(c.HopT > 0.0 && vel.Dot(up) > 0.0);
            var n = gnd ? pr.N : GdVec.Up;
            double steerIn = GdMath.Clamp(inp.Steer, -1.0, 1.0) * c.SteerK;
            double thr = GdMath.Clamp(inp.Thr, -1.0, 1.0);
            bool held = inp.Drift, pressed = inp.DriftP;
            bool spinning = c.SpinT > 0.0;
            if (!spinning)
                c.SpinW = 0.0;
            else if (c.SpinW == 0.0)
                c.SpinW = SpinRate(c.SpinT);
            if (spinning)
                c.SpinT = Math.Max(0.0, c.SpinT - dt);
            if (c.Locked || spinning)
            {
                steerIn = thr = 0.0;
                held = pressed = false;
            }
            c.Steer = GdMath.MoveToward(c.Steer, steerIn, (Math.Abs(steerIn) < Math.Abs(c.Steer) || steerIn * c.Steer < 0.0 ? t.SteerOut : t.SteerIn) * dt);
            double steer = c.Steer;

            // --- landing
            if (gnd && !wasGnd)
            {
                double vn0 = vel.Dot(n);
                Ev(c, "land", GdMath.Clamp(-vn0 / 9.0, 0.0, 1.0));
                if (vn0 < 0.0)
                    vel -= n * (float)vn0;   // land flat: no bounce, keep all the speed along the ground
                if (bs.Trick > 0 && bs.AirT >= t.TrickAir)
                {
                    bs.Give(t.TrickT + (bs.AirT >= t.BigAir ? t.BigAirT : 0.0), t.TrickPow);
                    Ev(c, "trick_land", bs.AirT);
                }
                bs.Trick = 0;
                bs.Hop = false;
            }
            bs.Gnd = gnd;
            bs.AirT = gnd ? 0.0 : bs.AirT + dt;
            if (!gnd && bs.Trick == 0 && !c.Locked && !spinning && (bs.Hop ? bs.AirT > t.HopT * 1.25 : pressed && bs.AirT > 0.04))
            {
                bs.Trick = PickTrick(c, steerIn, thr);
                c.Tricks += 1;
                Ev(c, "trick", bs.Trick);
            }

            // --- frame along the ground
            var fwd = -bz;
            fwd = (fwd - n * fwd.Dot(n)).Normalized();
            var right = fwd.Cross(n);
            double vf = vel.Dot(fwd);
            double vr = vel.Dot(right);
            double vn = vel.Dot(n);
            double spd = Math.Abs(vf), sp = Math.Sqrt(vf * vf + vr * vr);
            double top = bs.Top * c.BeltK;
            if (thr < -0.05 && gnd)
                bs.BoostT = Math.Max(0.0, bs.BoostT - 4.0 * dt);   // (the brakes win: they burn a boost off)
            bool boosting = bs.BoostT > 0.0;
            if (boosting)
            {
                top = Math.Max(top, bs.BaseTop * bs.BoostPow);
                bs.BoostT = Math.Max(0.0, bs.BoostT - (gnd ? dt : dt * 0.5));   // (in the air it burns half as fast)
                if (bs.BoostT <= 0.0)
                    bs.Stack = 0;
            }

            // --- the hop, and a jump pad's push
            if (pressed && gnd && !bs.Drift)
            {
                vn = Math.Max(vn, 0.0) + t.HopV;
                c.HopT = 0.4;
                bs.Hop = true;
                Ev(c, "hop");
            }
            if (bs.JumpV > 0.0)
            {
                if (gnd)
                    vn = bs.JumpV;
                else
                    vel.Y = Math.Max(vel.Y, (float)bs.JumpV);
                bs.JumpV = 0.0;
                c.HopT = 0.4;
                bs.Hop = false;
                Ev(c, "jump");
            }

            // --- the drift: on and off
            if (!bs.Drift)
            {
                if (held && c.DriftCd <= 0.0 && Math.Abs(steerIn) > t.DriftStick && sp > t.DriftMin && vf > 0.0)
                {
                    bs.Drift = true;
                    bs.Dir = GdMath.Sign(steerIn);
                    bs.Charge = 0.0;
                    bs.Lvl = 0;
                    c.WrongT = 0.0;
                    c.Mind = c.Since < 0.5 ? t.MindAgain : t.Mind;
                    // (from how it goes round already, gripping)
                    c.Arc = GripRate(t, sp, bs.BaseTop) * Math.Abs(steer);
                    Ev(c, "drift");
                }
            }
            else if (!held || sp < t.DriftEnd || vf < -1.0)
            {
                int lvl = spinning ? 0 : DriftLevel(bs.Charge, t);
                bs.Drift = false;
                bs.Charge = 0.0;
                bs.Lvl = 0;
                c.RecT = t.RecT;
                if (lvl > 0)
                {
                    bs.Give(t.TierT[lvl], t.TierPow[lvl]);
                    boosting = true;
                    top = Math.Max(top, bs.BaseTop * bs.BoostPow);
                    Ev(c, "boost", lvl);
                    c.Chain++;
                    c.ChainT = t.ChainGap;
                    if (c.Chain % 3 == 0)   // (three in a row, clean: one on top)
                    {
                        bs.Give(t.ChainT, t.ChainPow);
                        Ev(c, "chain", c.Chain);
                    }
                }
                else
                    Ev(c, "drift_end");
            }

            double w = 0.0;
            if (spinning)
                w = c.SpinW;
            if (bs.Drift)
            {
                // --- drifting: the stick bends the way it's going, the body hangs across it
                c.WrongT = bs.Charge < c.Mind && steerIn * bs.Dir < (c.Mind > t.Mind ? -0.5 : -0.8) ? c.WrongT + dt : 0.0;
                if (c.WrongT >= 0.03)   // (hardly begun, and the stick is hard over the other way: it began the wrong way)
                {
                    bs.Dir = -bs.Dir;
                    c.WrongT = 0.0;
                    c.Arc = 0.0;
                    Ev(c, "flick");
                }
                double into = GdMath.Clamp(steer * bs.Dir, -1.0, 1.0);
                double ask = DriftRate(t, GdMath.Sign(into) * Math.Pow(Math.Abs(into), t.DriftCurve));
                c.Arc += (ask - c.Arc) * (1.0 - Math.Exp(-t.DriftEase * dt));
                double path = -bs.Dir * c.Arc * GdMath.Clamp(sp / 8.0, 0.5, 1.0) * (gnd || bs.Hop ? 1.0 : 0.6) * (c.GripK < 0.2 ? 0.3 : 1.0);   // (on oil it hardly answers)
                double way = Math.Atan2(vr, vf);   // (the way it's going, right of the nose)
                double slip = -way, want = bs.Dir * GdMath.DegToRad(Three(into, t.SlipWide, t.SlipMid, t.SlipTight));
                double swing = GdMath.Clamp((want - slip) * (1.0 - Math.Exp(-t.SlipRate * dt)) / dt, -7.5, 7.5);
                w = path - swing;
                if (gnd)
                {
                    sp = Pull(c, t, sp, boosting ? top : top * t.DriftSpeed, thr > -0.05 ? thr : thr * 0.6, boosting, false, dt);
                    sp = Math.Max(sp, 0.0);
                }
                way -= path * dt;
                vf = sp * Math.Cos(way);
                vr = sp * Math.Sin(way);
                if (!gnd)
                    vel = fwd * (float)vf + right * (float)vr + n * (float)vn;
                if (gnd || bs.Hop)
                {
                    bs.Charge += dt * GdMath.Lerp(0.75, 1.25, (into + 1.0) * 0.5);
                    int lvl = DriftLevel(bs.Charge, t);
                    if (lvl > bs.Lvl)
                    {
                        bs.Lvl = lvl;
                        Ev(c, "tier", lvl);
                    }
                }
            }
            else if (gnd && t.RecOn && c.RecT > 0.0 && !spinning && vf > 1.0 && c.GripK > 0.2)
            {
                // --- out of a drift: the engine and the boost push it on the way it's going, the nose comes back to that, and only the grip
                // (RecGrip, growing to its own) brings the way it's going round to the nose
                double way = Math.Atan2(vr, vf), k = GdMath.Lerp(t.Grip, t.RecGrip, c.RecT / t.RecT), turn = way * (1.0 - Math.Exp(-k * dt));
                w = -way * t.RecNose - steer * GripRate(t, sp, bs.BaseTop);
                sp = Pull(c, t, sp, top, thr, boosting, false, dt);
                way -= turn;
                vf = sp * Math.Cos(way);
                vr = sp * Math.Sin(way);
            }
            else if (gnd && c.WallT > 0.0 && !spinning && sp > 2.0 && Math.Abs(Math.Atan2(vr, vf)) > 0.6)
            {
                // --- knocked across its own way by a wall: it slides on along it, and the nose comes round, no speed lost
                double way = Math.Atan2(vr, vf);
                w = -GdMath.Clamp(way * 9.0, -9.0, 9.0);
                sp = Pull(c, t, sp, top, thr, boosting, false, dt);
                vf = sp * Math.Cos(way);
                vr = sp * Math.Sin(way);
            }
            else if (gnd)
            {
                // --- gripping: the nose turns, the way it's going follows
                double sgn = vf >= -0.5 ? 1.0 : -1.0;
                if (!spinning)
                    w = -steer * GripRate(t, spd, bs.BaseTop) * (1.0 + 0.45 * c.Hand) * sgn;
                double lose = boosting ? 0.0 : t.Scrub * Math.Abs(steer) * GdMath.Clamp((spd - 6.0) / Math.Max(bs.BaseTop - 6.0, 1.0), 0.0, 1.0);
                vf = Pull(c, t, vf, top * (1.0 - lose), thr, boosting, spinning, dt);
                double k = t.Grip;
                if (c.RecT > 0.0 && !spinning && vf > 1.0)
                {
                    // out of a drift: the nose comes back and the way it's going comes round to it
                    k = GdMath.Lerp(t.Grip, t.RecGrip, c.RecT / t.RecT);
                    w -= Math.Atan2(vr, vf) * t.RecNose;
                }
                k *= c.GripK;
                double vr2 = vr * Math.Exp(-k * dt);
                if (vf >= 0.0 && !spinning)
                    vf = Math.Sqrt(vf * vf + (vr * vr - vr2 * vr2) * t.Keep);   // (the slide that dies away carries on as speed)
                vr = vr2;
            }
            else if (!spinning)
            {
                // --- in the air: the nose turns, and the flight bends a little
                w = -steer * t.AirTurn;
                double a = steer * t.AirSteer * dt;
                vel = vel.Rotated(GdVec.Up, -a);
            }

            if (Math.Abs(c.Wob) > 0.05)   // a fishtail (oil, shot tires)
            {
                w += c.Wob;
                c.Wob = c.Wob * Math.Exp(-5.0 * dt);
            }

            if (gnd)
            {
                // the suspension: critically damped, gravity cancelled while it carries the kart
                if (c.HopT <= 0.0 || vn <= 0.0)
                    vn += GdMath.Clamp(Spring * (RideH - pr.D) - Damp * vn, -Hold, 220.0) * dt;
                vel = fwd * (float)vf + right * (float)vr + n * (float)vn;
                vel += GdVec.Up * (float)(g * dt);
            }
            c.Slip = vr;

            // --- walls: glance off instead of stopping dead
            var tf = new Vector3(fwd.X, 0f, fwd.Z).Normalized();
            if (world.Wall(v, up, vel, dt, out var nw))
            {
                var hv = new Vector3(vel.X, 0f, vel.Z);
                double hs = hv.LengthGd();
                double into = -hv.Dot(nw) / Math.Max(hs, 0.01);
                if (into > 0.05 && hs > 1.0)
                {
                    c.Chain = 0;
                    var tang = hv - nw * hv.Dot(nw);
                    var td = tang.LengthGd() > 0.05f ? tang.Normalized() : (tf - nw * tf.Dot(nw)).Normalized();
                    if (td.Dot(tf) < 0.0f && into >= WallGlance)
                        td = -td;
                    Vector3 o;
                    if (into < WallGlance)
                        o = tang.Normalized() * (float)(hs * (1.0 - 0.32 * into * into)) + nw * (float)(0.5 + 2.0 * into);
                    else   // (near head-on: bounce back off it, most of the speed gone)
                        o = tang * 0.6f + nw * (float)Math.Min(hs * 0.4, 6.0);
                    if (into > 0.6 && bs.Drift)
                    {
                        bs.Drift = false;
                        bs.Charge = 0.0;
                        bs.Lvl = 0;
                        c.DriftCd = 0.3;
                        Ev(c, "drift_end");
                    }
                    vel = new Vector3(o.X, vel.Y, o.Z);
                    c.WallT = 0.3;
                    c.WallDir = td;
                    c.WallN = nw;
                    if (c.WallCd <= 0.0)
                    {
                        Ev(c, "wall", GdMath.Clamp(into * hs / 14.0, 0.1, 1.0));
                        c.WallCd = 0.25;
                    }
                }
            }
            if (c.WallT > 0.0)
            {
                // for a moment after: the nose swings round to run along the wall, and grip can't steer it back in
                c.WallT -= dt;
                double ang = tf.SignedAngleTo(c.WallDir, GdVec.Up);
                if (Math.Abs(ang) > 0.03 && Math.Abs(ang) < 0.6 && tf.Dot(c.WallN) < 0.05f && !spinning && !bs.Drift)
                    w += GdMath.Clamp(ang * 7.0, -5.0, 5.0);
                double iv = vel.Dot(c.WallN);
                if (iv < 0.0)
                    vel -= c.WallN * (float)iv;
            }

            // --- stay upright: line up with the ground (or the ground we're about to land on), spin about it
            var wantUp = n;
            if (!gnd)
                wantUp = world.Ray(v.P, v.P + GdVec.Down * 8.0f, out _, out var hn) && hn.Y > 0.6f ? hn : GdVec.Up;
            var align = up.Cross(wantUp) * (gnd ? 16.0f : 5.0f);
            bs.YawW = w;
            v.V = vel + GdVec.Down * (float)(g * dt);
            v.W = align + wantUp * (float)w;
        }
    }
}
