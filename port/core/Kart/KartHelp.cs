using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// STEERING HELP (2026-12-22, for people who don't play games: "the steering was too sensitive, she kept turning too much and crashing"). A
    /// setting of each player's own, sent with every tick's input (<see cref="Bit"/>), so the server and that player's screen always agree and it
    /// can change in the middle of a race. Two things:
    /// <para>calmer handling (<see cref="KartTune.Helped"/>): softer round the middle of the stick, slower to full lock, less of it at speed, a drift
    /// that's easy to hold; the top speed and the boosts are everyone's;</para>
    /// <para>a hand on the wheel: when the way it's going leaves the road within a moment, the wheel is turned back toward it, as much as it's
    /// needed, and the gas eased (the brakes, if it's far off); a slide the wrong way is let go of. On the road, or toward a shortcut's mouth, it does nothing at all.</para>
    /// </summary>
    public static class KartHelp
    {
        /// <summary>The bit in a tick's buttons that says it's on.</summary>
        public const int Bit = (int)SmuckoDome.Core.Net.Buttons.SteerHelp;
        /// <summary>How far ahead it looks (s); from this far inside the edge (m) it begins, and from this far past it, it has the wheel as firmly as it
        /// ever does (<see cref="Firm"/>, a share: the player always keeps the rest).</summary>
        public const double Look = 0.65, From = 1.5, Full = 1.2, Firm = 0.88;

        /// <summary>What the help made of one tick's controls.</summary>
        public struct Did
        {
            /// <summary>The wheel and the gas as it left them; how firmly it holds the wheel (c.Hand); it let go of the slide.</summary>
            public double Steer, Thr, Hand;
            public bool LetGo;
        }

        /// <summary>A tick's controls from what a player does, for their kart where it is now. Sets the tune the kart drives with. Whoever sits at this machine:
        /// a joined player's own machine does it for them, once, and sends what it did along (<see cref="Given"/>).</summary>
        public static KartInput Drive(KartTrack? t, in KartPose at, KartDriveState c, Vector2 raw, int b, int pressed, KartTune tune, double dt)
            => Drive(t, at, c, raw, b, pressed, tune, dt, out _);

        /// <summary>The server, for a joined player: their controls with what the help on their own machine did to them. (Until 2026-12-22 the server worked the help
        /// out again for itself. It looks 18 m down the road: after the slightest shove, which that player hears of later, the two sides
        /// disagreed whether to take the wheel or to let go of the drift, and nearly every other boost had to be put right.)</summary>
        public static KartInput Given(KartDriveState c, Vector2 raw, int b, int pressed, KartTune tune, in Did did)
        {
            c.B.Tune = tune.Helped;
            var inp = KartInput.From(KartRace.CtlFrom(raw, b, pressed, c.B.Tune));
            (inp.Steer, inp.Thr, c.Hand) = (Safe(did.Steer, -1.0), Safe(did.Thr, -1.0), Safe(did.Hand, 0.0));
            if (did.LetGo)
                LetGo(c, ref inp);
            return inp;
        }

        static double Safe(double v, double least) => double.IsNaN(v) ? 0.0 : GdMath.Clamp(v, least, 1.0);

        /// <summary>Out of the slide, without the boost.</summary>
        static void LetGo(KartDriveState c, ref KartInput inp)
        {
            c.B.Charge = 0.0;
            c.DriftCd = Math.Max(c.DriftCd, 0.4);
            inp.Drift = false;
        }

        /// <summary>The same, and what it did.</summary>
        public static KartInput Drive(KartTrack? t, in KartPose at, KartDriveState c, Vector2 raw, int b, int pressed, KartTune tune, double dt, out Did did)
        {
            did = default;
            bool on = (b & Bit) != 0;
            c.B.Tune = on ? tune.Helped : tune;
            var inp = KartInput.From(KartRace.CtlFrom(raw, b, pressed, c.B.Tune));
            if (!on || t == null)
            {
                c.Hand = 0.0;
            }
            else
                inp = Steady(t, at, c, inp, dt, out did.LetGo);
            (did.Steer, did.Thr, did.Hand) = (inp.Steer, inp.Thr, c.Hand);
            return inp;
        }

        /// <summary>How far p is past the edge of anything one may drive on (m; less than 0: on it), and the point `on` metres further along it.</summary>
        static double Past(KartTrack t, Vector2 p, double on, out Vector2 ahead)
        {
            var rd = t.RoadDist(p);
            double best = rd.D - t.W * 0.5;
            int n = t.Wp.Count;
            Vector2 a = t.Wp[rd.I], b = t.Wp[(rd.I + 1) % n];
            ahead = t.AtLap(GdMath.FPosMod(GdMath.Lerp(t.Cum[rd.I], t.Cum[rd.I + 1], KartTrack.Seg(p, a, b).T) + on, t.LapLen));
            foreach (var sc in t.Shortcuts)
                for (int i = -1; i < sc.Pts.Count; i++)
                {
                    Vector2 q = i < 0 ? t.Wp[sc.From % n] : sc.Pts[i], r = i + 1 < sc.Pts.Count ? sc.Pts[i + 1] : t.Wp[sc.To % n];
                    var s = KartTrack.Seg(p, q, r);
                    if (s.D - sc.W * 0.5 >= best)
                        continue;
                    best = s.D - sc.W * 0.5;
                    ahead = r.DistanceTo(p) > on || i + 1 >= sc.Pts.Count ? r : i + 2 < sc.Pts.Count ? sc.Pts[i + 2] : t.Wp[sc.To % n];
                }
            return best;
        }

        static KartInput Steady(KartTrack t, in KartPose at, KartDriveState c, KartInput inp, double dt, out bool letGo)
        {
            letGo = false;
            var bs = c.B;
            var pos = new Vector2(at.P.X, at.P.Z);
            var v = new Vector2(at.V.X, at.V.Z);
            double sp = v.LengthGd(), need = 0.0, err = 0.0;
            if (sp > 5.0 && !c.Locked && c.SpinT <= 0.0 && inp.Thr > -0.05)
            {
                var way = v.Normalized();
                // where it will be, going on turning as it does (a drift: as its arc says)
                double rate = bs.Drift ? bs.Dir * c.Arc : bs.Gnd ? -bs.YawW : 0.0, turn = GdMath.Clamp(rate * Look * 0.5, -0.6, 0.6);
                Vector2 half = pos + way.Rotated(turn * 0.5) * (float)(sp * Look * 0.5), far = pos + way.Rotated(turn) * (float)(sp * Look);
                double past = Math.Max(Past(t, far, 0.0, out _), Past(t, half, 0.0, out _) + 0.4);
                need = GdMath.SmoothStep(-From, Full, past);
                Past(t, pos, 6.0 + sp * 0.6, out var aim);
                err = way.AngleTo((aim - pos).Normalized());
            }
            c.Hand = GdMath.MoveToward(c.Hand, need, (need > c.Hand ? 9.0 : 4.0) * dt);
            if (c.Hand <= 0.0)
                return inp;
            double k = c.Hand * Firm, want = GdMath.Clamp(err * 2.8, -1.0, 1.0);
            inp.Steer = GdMath.Lerp(inp.Steer, want, k);
            if (bs.Drift && c.Hand > 0.5 && err * bs.Dir < -0.12)
            {
                // (a slide the wrong way: it lets go of it, without the boost that would throw it off the road)
                letGo = true;
                LetGo(c, ref inp);
            }
            if (Math.Abs(err) > 0.35)
                inp.Thr = Math.Min(inp.Thr, c.Hand > 0.8 && Math.Abs(err) > 0.5 && sp > 13.0 ? -0.5 : GdMath.Lerp(1.0, 0.45, c.Hand));
            return inp;
        }
    }
}
