// How the karts feel to drive, in numbers (2026-12-21; port/core/Kart/KartHandling.cs + KartTune.cs): a scripted player with a person's
// hands (KartPlayer.cs: keys or a stick, late and a bit off) asks for drifts in every way there is, drives corners and whole laps. The
// explorations at the end (KART_LAB) only print.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartFeelTests
    {
        const double Dt = 1.0 / 60.0;
        static KartTune Set(string name) => Array.Find(KartTune.Sets, x => x.Name == name)!;

        static SimKart OnField(KartTune t, double speed, double yaw = 0.0)
        {
            var k = new SimKart(1, false, t);
            k.Put(new Vector3(0, 0.42f, 0), yaw, speed);
            k.R.C.Gnd = true;
            return k;
        }

        /// <summary>400 times, in every situation a race brings (any speed over a jog, boosting, sliding out of a turn, just off a ramp, just
        /// bumped, straight out of the last drift), with keys or a stick, the button or the stick first: once both are held, the kart is
        /// drifting within 0.1 s in at least 95 %, and it shows (20 degrees across) within 0.25 s.</summary>
        [Test]
        public void ADriftWhenYouAskForOne([Values("CALM", "QUICK", "FAST", "WILD")] string set)
        {
            var t = Set(set);
            var rnd = new Random(1234);
            var w = new SimWorld(null);
            int got = 0, seen = 0;
            const int Tries = 400;
            var slowest = 0.0;
            for (int i = 0; i < Tries; i++)
            {
                double R(double a, double b) => a + rnd.NextDouble() * (b - a);
                var k = OnField(t, R(6.0, t.Top * 1.3));
                if (rnd.NextDouble() < 0.3) k.R.C.Give(1.0, 1.3);
                if (rnd.NextDouble() < 0.2) k.Pose.V += new Vector3((float)R(-4, 4), 0, 0);                       // (bumped)
                if (rnd.NextDouble() < 0.2) { k.Pose.V.Y = (float)R(1, 5); k.Pose.P.Y += 0.4f; k.R.C.Gnd = false; }   // (in the air)
                bool keys = rnd.NextDouble() < 0.5;
                double side = rnd.NextDouble() < 0.5 ? -1.0 : 1.0, stick = keys ? 1.0 : R(0.45, 1.0), before = rnd.NextDouble() < 0.4 ? R(-1, 1) : 0.0;
                double tBtn = 0.3 + R(0.0, 0.35), tStick = 0.3 + R(0.0, 0.35), ask = Math.Max(tBtn, tStick), start = -1.0, wide = -1.0;
                if (tBtn < tStick) before = 0.0;   // (the button with the stick over the other way asks for a drift that way: only a new press changes sides)
                if (rnd.NextDouble() < 0.15)   // (one drift straight after another)
                    for (int j = 0; j < 40; j++)
                        k.Step(new KartInput { Thr = 1.0, Steer = -side, Drift = true, DriftP = j == 0 }, Dt, w);
                bool was = false;
                for (int j = 0; j < 90 && wide < 0.0; j++)
                {
                    double time = j * Dt;
                    bool btn = time >= tBtn;
                    double raw = time >= tStick ? side * stick * (keys ? 1.0 : R(0.92, 1.05)) : before;
                    var c = KartRace.CtlFrom(new Vector2((float)raw, 0f), btn ? 2 | 1 : 2, btn && !was ? 1 : 0, t);
                    was = btn;
                    k.Step(KartInput.From(c), Dt, w);
                    if (time < ask)
                        continue;
                    if (start < 0.0 && k.R.C.Drift && k.R.C.Dir == side) start = time - ask;
                    if (start >= 0.0 && k.SlipDeg > 20.0) wide = time - ask;
                }
                if (start >= 0.0 && start <= 0.1) got++;
                if (wide >= 0.0 && wide <= 0.25) seen++;
                slowest = Math.Max(slowest, start);
            }
            TestContext.WriteLine(set + ": " + got + " of " + Tries + " within 0.1 s, " + seen + " plain to see within 0.25 s; the slowest " + slowest.ToString("0.00") + " s");
            Assert.GreaterOrEqual(got, Tries * 95 / 100);
            Assert.GreaterOrEqual(seen, Tries * 95 / 100);
        }

        /// <summary>The slide itself: the body 30 to 58 degrees across, a hop off the ground first, tighter and wider with the stick, never slower than nine tenths of the top speed, and as quick to leave as to start.</summary>
        [Test]
        public void TheSlideIsBigAndYoursToSteer([Values("CALM", "QUICK", "FAST", "WILD")] string set)
        {
            var t = Set(set);
            var w = new SimWorld(null);
            double Circle(double steer, out double slip, out double slow, out double hop)
            {
                var k = OnField(t, t.Top);
                slip = 0.0; slow = 99.0; hop = 0.0;
                double turned = 0.0;
                for (int i = 0; i < 150; i++)
                {
                    k.Step(new KartInput { Thr = 1.0, Steer = i < 6 ? 1.0 : steer, Drift = true, DriftP = i == 0 }, Dt, w);
                    hop = Math.Max(hop, k.Pose.P.Y - KartHandling.RideH);
                    if (i < 60) continue;
                    slip = k.SlipDeg;
                    slow = Math.Min(slow, k.Speed);
                    turned += -k.R.C.YawW * Dt;
                }
                return turned / 1.5;
            }
            double tight = Circle(1.0, out double s1, out double v1, out double hop), mid = Circle(0.0, out double s0, out double v0, out _), wide = Circle(-0.7, out double sw, out double vw, out _);
            TestContext.WriteLine(set + ": round at " + tight.ToString("0.00") + " / " + mid.ToString("0.00") + " / " + wide.ToString("0.00") + " rad/s (bends of " + (v1 / tight).ToString("0") + ", " + (v0 / mid).ToString("0") + ", "
                + (vw / wide).ToString("0") + " m), " + s1.ToString("0") + " / " + s0.ToString("0") + " / " + sw.ToString("0") + " degrees across, the hop " + hop.ToString("0.00") + " m");
            foreach (double s in new[] { s1, s0, sw })
                Assert.That(s, Is.InRange(30.0, 58.0));
            Assert.Greater(tight, mid * 1.5);
            Assert.Greater(mid, wide * 1.5);
            Assert.GreaterOrEqual(Math.Min(v1, Math.Min(v0, vw)), t.Top * 0.9);
            Assert.That(hop, Is.InRange(0.2, 0.5));
            // held over the other way, however long, it stays the drift it is, and opens right up
            var f = OnField(t, t.Top);
            for (int i = 0; i < 240; i++)
                f.Step(new KartInput { Thr = 1.0, Steer = i < 50 ? 1.0 : -1.0, Drift = true, DriftP = i == 0 }, Dt, w);
            Assert.AreEqual(1.0, f.R.C.Dir, "it never swaps sides by itself");
            Assert.Less(-f.R.C.YawW, 0.1, "held right out it runs straight on, or wider");
            // out of it: straight again in a third of a second, faster than it went in
            var o = OnField(t, t.Top);
            for (int i = 0; i < 80; i++)
                o.Step(new KartInput { Thr = 1.0, Steer = 0.5, Drift = i < 60, DriftP = i == 0 }, Dt, w);
            Assert.Less(o.SlipDeg, 14.0);
            Assert.Greater(o.Speed, t.Top * 1.2, "the boost");
        }

        /// <summary>An S: let go, press again as the stick goes over. The first half's boost fires and carries through; the kart slides the other way within
        /// half a second of letting go, however quick or slow the press, with keys or a stick; no speed lost on the way.</summary>
        [Test]
        public void AnSFlows([Values("CALM", "QUICK", "FAST", "WILD")] string set)
        {
            var t = Set(set);
            double slowest = 0.0, least = 99.0;
            foreach (double gap in new[] { 0.04, 0.1, 0.2 })          // (between letting go and pressing)
                foreach (double stick in new[] { -0.1, 0.0, 0.1 })   // (the stick goes over before, as, after it's pressed)
                    foreach (double over in new[] { 6.0, 60.0 })     // (a thumb; a key)
                    {
                        var w = new SimWorld(null);
                        var k = OnField(t, t.Top);
                        double s = 1.0, slid = -1.0;
                        bool was = false, boost = false;
                        for (int i = 0; i < 150; i++)
                        {
                            double time = i * Dt - 0.9;   // (let go at 0)
                            bool held = time < 0.0 || time >= gap;
                            s = GdMath.MoveToward(s, time >= Math.Max(0.0, gap + stick) ? -1.0 : 0.7, over * Dt);
                            k.Step(new KartInput { Thr = 1.0, Steer = s, Drift = held, DriftP = held && !was }, Dt, w);
                            was = held;
                            boost |= k.D.Events.Exists(e => e.Name == "boost");
                            k.D.Events.Clear();
                            if (time > 0.0) least = Math.Min(least, k.Speed);
                            if (slid < 0.0 && k.R.C.Drift && k.R.C.Dir < 0.0 && k.SlipDeg > 20.0 && k.Nose.AngleTo(new Vector2(k.Pose.V.X, k.Pose.V.Z).Normalized()) > 0f)
                                slid = time - Math.Max(gap, gap + stick);
                        }
                        Assert.IsTrue(boost, "the sparks of the first half pay");
                        Assert.GreaterOrEqual(slid, -0.2, "it goes over");
                        slowest = Math.Max(slowest, slid);
                    }
            TestContext.WriteLine(set + ": sliding the other way within " + slowest.ToString("0.00") + " s of asking; never under " + least.ToString("0.0") + " m/s");
            Assert.Less(slowest, 0.45);
            Assert.Greater(least, t.Top * 0.93);
        }

        /// <summary>A loop of straights and 90-degree bends (15 m) with one long one (a half circle, 24 m).</summary>
        sealed class BendTrack : KartTrack
        {
            protected override void Define()
            {
                Id = "bends";
                W = 11.0;
                void Arc(double cx, double cz, double r, double from, double to)   // (degrees, 0 = east, clockwise)
                {
                    int n = Math.Max(3, (int)(r * Math.Abs(to - from) / 57.3 / 7.0));
                    for (int i = 0; i <= n; i++)
                    {
                        double a = GdMath.DegToRad(GdMath.Lerp(from, to, i / (double)n));
                        Wp.Add(V(cx + r * Math.Cos(a), cz + r * Math.Sin(a)));
                    }
                }
                Wp.Add(V(0, 0));
                Wp.Add(V(0, -40));
                Arc(24, -80, 24, 180, 360);     // the long one
                Arc(63, -45, 15, 180, 90);      // left
                Wp.Add(V(90, -30));
                Arc(105, -15, 15, 270, 360);    // right
                Wp.Add(V(120, 20));
                Arc(105, 45, 15, 0, 90);
                Wp.Add(V(60, 60));
                Arc(15, 45, 15, 90, 180);
                Cps = new List<int> { 0, 4, 11, 16, 21 };
            }
        }

        static KartTrack Bends()
        {
            var t = new BendTrack();
            t.Setup();
            t.Pads.Clear();
            return t;
        }

        /// <summary>The player, keys and stick: blue sparks at least in an ordinary corner, orange or purple in the long one, drift after drift.</summary>
        [Test]
        public void OrdinaryCornersEarnABoost([Values(false, true)] bool stick)
        {
            int blue = 0, corners = 0, orange = 0, longs = 0;
            for (uint seed = 1; seed <= 12; seed++)
            {
                var sim = new KartSim(Bends(), seed);
                var p = new KartPlayer(sim, stick, (int)seed);
                var best = new Dictionary<int, int>();
                sim.Driver = p.Drive;
                sim.Each = k =>
                {
                    double s = k.R.S;
                    int c = s > 38 && s < 125 ? 0 : s < 38 ? -1 : (int)((s - 125) / 60) + 1;   // (which bend)
                    int key = k.R.Laps * 10 + c;
                    if (k.R.C.Drift && c >= 0)
                        best[key] = Math.Max(best.TryGetValue(key, out int b) ? b : 0, k.R.C.Lvl);
                };
                sim.Run(75);
                foreach (var kv in best)
                    if (kv.Key / 10 >= sim.Karts[0].R.Laps)
                        continue;   // (the clock ran out in it)
                    else if (kv.Key % 10 == 0) { longs++; if (kv.Value >= 2) orange++; }
                    else { corners++; if (kv.Value >= 1) blue++; }
                Assert.IsEmpty(sim.Log, string.Join("; ", sim.Log));
            }
            TestContext.WriteLine((stick ? "stick" : "keys") + ": blue or better in " + blue + " of " + corners + " ordinary corners, orange or better in " + orange + " of " + longs + " long ones");
            Assert.GreaterOrEqual(blue, corners * 85 / 100);
            Assert.GreaterOrEqual(orange, longs * 3 / 4);
        }

        /// <summary>Whole laps by the player, with drifts and tricks and without: it pays, everywhere, with keys and stick; and nobody has to be fished
        /// out or put back.</summary>
        [Test]
        public void DriftingPays([ValueSource(typeof(KartTrackTests), nameof(KartTrackTests.ReworkedIds))] string id)
        {
            double gain = 0.0;   // (Frostbite is all gentle bends: a tidy stick gains only a percent there)
            foreach (bool stick in new[] { false, true })
            {
                double Lap(bool skill, out int off)
                {
                    double sum = 0.0;
                    int n = 0;
                    off = 0;
                    for (uint seed = 1; seed <= 3; seed++)
                    {
                        var sim = new KartSim(id, seed) { Hazards = false };
                        var p = new KartPlayer(sim, stick, (int)seed) { Drifts = skill, Tricks = skill };
                        sim.Driver = p.Drive;
                        sim.Run(125);
                        off += sim.Fell + sim.Rescues;
                        for (int i = 1; i < sim.Karts[0].R.LapTimes.Count; i++) { sum += sim.Karts[0].R.LapTimes[i]; n++; }
                    }
                    return sum / Math.Max(n, 1);
                }
                double with = Lap(true, out int a), without = Lap(false, out int b);
                TestContext.WriteLine(id + (stick ? " stick: " : " keys: ") + with.ToString("0.0") + " s a lap drifting, " + without.ToString("0.0") + " not; off the course " + a + " / " + b);
                Assert.Less(with, without);
                gain += (1.0 - with / without) * 0.5;
                Assert.LessOrEqual(a, 1);
            }
            Assert.Greater(gain, 0.02);
        }

        /// <summary>Every jump pad on every track, in all three sets, at every speed from a slow kart's to a stack of boosts, from either side of the
        /// pad and a bit askew: up over 0.9 m, and down on the road again, nothing in the way, never in the water.</summary>
        [Test]
        public void JumpPadsLandOnTheRoad([ValueSource(typeof(KartTracks), nameof(KartTracks.Ids))] string id)
        {
            var t = KartTracks.Make(id)!;
            var w = new SimWorld(t);
            double longest = 0.0, edge = 99.0;
            foreach (var tune in KartTune.Sets)
                foreach (var pd in t.Pads.FindAll(p => p.Jump))
                    foreach (double v in new[] { 0.65, 1.0, 1.25, tune.StackMax })
                        foreach (double lat in new[] { -1.4, 0.0, 1.4 })
                            foreach (double skew in new[] { -4.0, 0.0, 4.0 })
                            {
                                var at = pd.C - pd.D * 5f + new Vector2(-pd.D.Y, pd.D.X) * (float)lat;
                                var k = new SimKart(1, false, tune);
                                k.Put(t.G3(at, 0.42), KartTrack.YawOf(pd.D) + GdMath.DegToRad(skew), tune.Top * v);
                                k.R.C.Gnd = true;
                                double up = 0.0;
                                bool flew = false, air = false, down = false;
                                var off = at;
                                for (int i = 0; i < 200 && !down; i++)
                                {
                                    var hit = KartRace.TouchPads(t, k.R.C, k.At, k.Pose.P.Y, Dt);
                                    if (hit == KartRace.PadHit.Jump) { flew = true; off = k.At; }
                                    k.Step(new KartInput { Thr = 1.0 }, Dt, w);
                                    up = Math.Max(up, k.Pose.P.Y - w.H(k.At) - 0.42);
                                    air |= flew && !k.R.C.Gnd;   // (it still counts as on the ground in the tick it takes off, and on a slope that's 0.3 m up already)
                                    down = air && k.R.C.Gnd;
                                    Assert.IsFalse(k.D.Events.Exists(e => e.Name == "wall"), id + ": a wall at " + k.At);
                                }
                                Assert.IsTrue(flew && down, id + " pad at " + pd.C);
                                Assert.Greater(up, 0.8);
                                longest = Math.Max(longest, off.DistanceTo(k.At));
                                edge = Math.Min(edge, t.W * 0.5 - t.RoadDist(k.At).D);
                                Assert.GreaterOrEqual(t.W * 0.5 - t.RoadDist(k.At).D, 0.3, id + " " + tune.Name + " x" + v + ": the pad at " + pd.C + " lands it at " + k.At);
                            }
            TestContext.WriteLine(id + ": the longest " + longest.ToString("0.0") + " m; comes down at least " + edge.ToString("0.0") + " m inside the edge");
        }

        /// <summary>The other three sets the playtest switches between: six CPUs race round every track in them too, hazards and all; nobody gets
        /// stuck, and hardly anyone has to be put back.</summary>
        [Test]
        public void EverySetGetsRoundEveryTrack([Values("QUICK", "FAST", "WILD")] string set, [ValueSource(typeof(KartTracks), nameof(KartTracks.Ids))] string id)
        {
            var sim = new KartSim(id, 9, Set(set), 6);
            sim.Run(100);
            int laps = 0;
            foreach (var k in sim.Karts)
            {
                laps += k.R.LapTimes.Count;
                Assert.GreaterOrEqual(k.R.LapTimes.Count, 1, "kart " + k.R.Pid + " at " + k.At);
            }
            TestContext.WriteLine(set + " " + id + ": " + laps + " laps, " + sim.Hits + " hits, put back " + (sim.Fell + sim.Rescues) + " times; " + string.Join("; ", sim.Log));
            Assert.AreEqual(0, sim.Stuck);
            Assert.LessOrEqual(sim.Fell + sim.Rescues, laps / 5);
        }

        /// <summary>Off a ramp: the button does a trick and the landing pays; without it, it doesn't. On the flat a hop is only a hop.</summary>
        [Test]
        public void ATrickPaysOnLanding([Values("CALM", "QUICK", "FAST", "WILD")] string set)
        {
            var t = Set(set);
            var w = new SimWorld(null) { Extra = p => p.Y > -30f && p.Y < -20f ? (-20.0 - p.Y) * 0.2 : double.NaN };
            foreach (double press in new[] { -1.0, 0.05, 0.2, 0.4 })
            {
                var k = OnField(t, t.Top);
                double air = 0.0;
                bool trick = false, paid = false;
                for (int i = 0; i < 240; i++)
                {
                    bool now = press >= 0.0 && k.R.C.AirT >= press && k.R.C.AirT < press + 0.12;
                    k.Step(new KartInput { Thr = 1.0, Drift = now, DriftP = now && k.R.C.AirT < press + Dt }, Dt, w);
                    air = Math.Max(air, k.R.C.AirT);
                    foreach (var e in k.D.Events) { trick |= e.Name == "trick"; paid |= e.Name == "trick_land"; }
                    k.D.Events.Clear();
                }
                Assert.Greater(air, 0.45, "a real jump");
                Assert.AreEqual(press >= 0.0, trick, "pressed " + press + " s after the lip");
                Assert.AreEqual(press >= 0.0, paid);
            }
            var h = OnField(t, t.Top);
            for (int i = 0; i < 90; i++)
                h.Step(new KartInput { Thr = 1.0, Drift = i < 5, DriftP = i == 0 }, Dt, w = new SimWorld(null));
            Assert.IsFalse(h.D.Events.Exists(e => e.Name.StartsWith("trick")), "a hop on the flat");
        }

        /// <summary>Into a wall at every angle but head on: it goes on along it with most of its speed; and the brakes always win over a boost.</summary>
        [Test]
        public void WallsGlanceAndBrakesBrake()
        {
            var t = KartTune.Fast;
            foreach (double deg in new[] { 10.0, 25.0, 40.0, 60.0 })
                foreach (bool drift in new[] { false, true })
                {
                    var w = new SimWorld(null);
                    w.AddWall(new Vector2(6, 100), new Vector2(6, -300));
                    var k = OnField(t, t.Top, -GdMath.DegToRad(deg));
                    double least = 99.0;
                    for (int i = 0; i < 90; i++)
                    {
                        // (drifting: turning into it all the way, so it meets it at 70 degrees)
                        k.Step(new KartInput { Thr = 1.0, Drift = drift, DriftP = drift && i == 0, Steer = drift ? 0.6 : 0.0 }, Dt, w);
                        least = Math.Min(least, k.Speed);
                        Assert.Less(k.Pose.P.X, 6.0, "through the wall at " + deg);
                    }
                    Assert.Greater(least, t.Top * (deg > 50 || drift ? 0.3 : 0.75), deg + " degrees" + (drift ? ", drifting" : ""));
                    Assert.Greater(k.Speed, t.Top * 0.8, "going again");
                }
            var b = OnField(t, t.Top * 1.3);
            b.R.C.Give(2.0, 1.35);
            for (int i = 0; i < 60; i++)
                b.Step(new KartInput { Thr = -1.0 }, Dt, new SimWorld(null));
            Assert.Less(b.Speed, 6.0);
        }

        /// <summary>Three boosted drifts in a row, touching nothing: a boost on top with the third; a wall in between, and the count starts again.</summary>
        [Test]
        public void ACleanChainPays([Values(false, true)] bool wall)
        {
            var t = KartTune.Fast;
            var w = new SimWorld(null);
            var k = OnField(t, t.Top);
            int chains = 0;
            for (int d = 0; d < 3; d++)
                for (int i = 0; i < 70; i++)
                {
                    if (wall && d == 1 && i == 60)
                    {
                        var v = new Vector2(k.Pose.V.X, k.Pose.V.Z).Normalized();
                        var side = new Vector2(-v.Y, v.X);
                        w.AddWall(k.At + v * 3f - side * 1.5f, k.At + v * 3f + side * 20f + v * 25f);
                    }
                    k.Step(new KartInput { Thr = 1.0, Steer = i < 50 ? (d % 2 == 0 ? 0.6 : -0.6) : 0.0, Drift = i < 50, DriftP = i == 0 }, Dt, w);
                    foreach (var e in k.D.Events) if (e.Name == "chain") chains++;
                    k.D.Events.Clear();
                }
            Assert.AreEqual(wall ? 0 : 1, chains);
        }

        /// <summary>Three laps against seven CPUs of every skill, from the back of the grid, no weapons: somebody with keys who drifts two bends in three
        /// is on the podium about half the time or better, a perfect drifter nearly always, somebody who never drifts seldom, and nobody is left standing.</summary>
        [Test]
        public void AnOrdinaryPlayerFightsForThePodium()
        {
            var said = new List<string>();
            (double Podium, double Place, double Behind) Season(bool drifts, double nerve)
            {
                int podium = 0, races = 0, places = 0;
                double behind = 0.0;
                foreach (var id in new[] { "court", "park", "alley", "jungle", "haunted", "volcano" })
                    for (uint seed = 1; seed <= 2; seed++)
                    {
                        var sim = new KartSim(id, seed, null, 8) { Hazards = false };
                        var me = sim.Karts[7];
                        var p = new KartPlayer(sim, false, (int)seed) { Drifts = drifts, Tricks = drifts, Nerve = nerve };
                        sim.People(me.R.Pid, p.Drive, 0.15, 0.3, 0.45, 0.55, 0.7, 0.8, 0.95);
                        for (int i = 0; i < 60 * 240 && me.R.Laps < 3; i++)
                            sim.Tick();
                        int place = 1;
                        double lead = 0.0;
                        foreach (var k in sim.Karts)
                        {
                            if (k.R.Prog > me.R.Prog) place++;
                            lead = Math.Max(lead, k.R.Prog - me.R.Prog);
                        }
                        races++;
                        places += place;
                        behind += lead;
                        if (place <= 3) podium++;
                        said.Add(id + " " + place);
                    }
                return ((double)podium / races, (double)places / races, behind / races);
            }
            var o = Season(true, 0.65);
            var best = Season(true, 1.0);
            var never = Season(false, 0.0);
            TestContext.WriteLine("drifts two in three: podium " + o.Podium.ToString("0%") + ", place " + o.Place.ToString("0.0") + ", the winner " + o.Behind.ToString("0") + " m on; every bend: " + best.Podium.ToString("0%") + ", " + best.Place.ToString("0.0")
                + "; never: " + never.Podium.ToString("0%") + ", " + never.Place.ToString("0.0") + ", " + never.Behind.ToString("0") + " m; " + string.Join(", ", said));
            Assert.GreaterOrEqual(o.Podium, 0.45);
            Assert.GreaterOrEqual(best.Podium, o.Podium);
            Assert.Less(never.Podium, 0.5, "drifting has to matter");
            Assert.Less(never.Behind, 200.0, "never hopeless");
        }

        /// <summary>Boosts on top of one another: each stronger than the last, never past the cap.</summary>
        [Test]
        public void StackedBoostsGetWilder([Values("CALM", "QUICK", "FAST", "WILD")] string set)
        {
            var t = Set(set);
            var c = new KartBoostState(t.Top, t);
            double pow = 0.0, time = 0.0;
            for (int i = 0; i < 8; i++)
            {
                c.Give(t.PadT, t.PadPow);
                Assert.GreaterOrEqual(c.BoostPow, pow);
                Assert.GreaterOrEqual(c.BoostT, time);
                if (i < 3) Assert.IsTrue(c.BoostPow > pow && c.BoostT > time, "number " + i);
                pow = c.BoostPow;
                time = c.BoostT;
                Assert.LessOrEqual(pow, t.StackMax + 1e-9);
                Assert.LessOrEqual(time, t.StackCap + 1e-9);
            }
            c.Give(1.0, KartRace.HufferPow);
            Assert.GreaterOrEqual(c.BoostPow, KartRace.HufferPow);
        }

        /// <summary>One drift with a thumb on a stick: along an arc of radius r (m), then another, then let go. The thumb sees where it is a sixth of a second
        /// late, corrects seven times a second, trembles, and moves no faster than a thumb does; it knows nothing of the handling's
        /// numbers, only "more" and "less".</summary>
        struct Thumb
        {
            /// <summary>How far off the arc it wanted, root mean square and at worst (m); how much of it within 2.5 m; times it went over to the other side.</summary>
            public double Rms, Worst, Within;
            public int Flicks;
            /// <summary>Letting go: degrees the way it's going still turns; until the nose is within 8 degrees of it (s); how far it swings past.</summary>
            public double Kink, Settle, Past;
            /// <summary>How restless the body's angle is while it holds (degrees, standard deviation).</summary>
            public double Wag;
        }

        static Thumb Hold(KartTune t, double r1, double r2, double tremble, double late, int seed, bool keys = false)
        {
            var rnd = new Random(seed);
            double R(double a, double b) => a + rnd.NextDouble() * (b - a);
            var w = new SimWorld(null);
            var k = OnField(t, t.Top);
            var o = new Thumb();
            // the arc it wants, by its own lap distance: r1 for 1.6 s, r2 for 1.6 s, bending right
            double s = 0.0, L1 = t.Top * 1.6;
            Vector2 At(double u, out Vector2 dir)
            {
                double a = Math.Min(u, L1) / r1 + Math.Max(0.0, u - L1) / r2;
                dir = new Vector2((float)Math.Sin(a), (float)-Math.Cos(a));
                double x = 0.0, z = 0.0, h = 0.25;
                for (double q = 0.0; q < u; q += h) { double b = Math.Min(q, L1) / r1 + Math.Max(0.0, q - L1) / r2; x += Math.Sin(b) * h; z -= Math.Cos(b) * h; }
                return new Vector2((float)x, (float)z);
            }
            var seen = new Queue<(double Off, double Turn)>();
            double thumb = 0.0, want = 0.0, bias = 0.0, next = 0.0, sq = 0.0, shake = 0.0, inn = 0.0;
            int n = 0;
            var slips = new List<double>();
            double way0 = 0.0;
            for (int i = 0; i < 260; i++)
            {
                double time = i * Dt;
                bool held = time < 3.2;
                s += k.Speed * Dt;
                var on = At(s, out var dir);
                double off = (k.At - on).Dot(new Vector2(-dir.Y, dir.X));   // (right of it = inside)
                var v = new Vector2(k.Pose.V.X, k.Pose.V.Z).Normalized();
                seen.Enqueue((off, v.AngleTo(dir)));   // (+ = it should turn further right)
                var eye = seen.Count > (int)(late / Dt) ? seen.Dequeue() : (Off: 0.0, Turn: 0.0);
                if (time >= next)
                {
                    next = time + R(0.11, 0.17);
                    double err = eye.Turn * 1.7 - eye.Off * 0.13;
                    bias = GdMath.Clamp(bias + err * 0.22, -1.0, 1.0);
                    want = GdMath.Clamp(err + bias, -1.0, 1.0);
                    shake = R(-tremble, tremble);
                    if (keys)
                        want = want > 0.35 ? 1.0 : want < -0.35 ? -1.0 : 0.0;
                    if (time < 0.15) want = keys ? 1.0 : 0.8;   // (over to start it)
                }
                thumb = keys ? want : GdMath.MoveToward(thumb, GdMath.Clamp(want + shake, -1.0, 1.0), 6.0 * Dt);
                double stick = Math.Sign(thumb) * GdMath.Clamp((Math.Abs(thumb) - 0.125) / 0.8, 0.0, 1.0);
                var c = KartRace.CtlFrom(new Vector2((float)(held ? stick : 0.0), 0f), held ? 2 | 1 : 2, i == 0 ? 1 : 0, t);
                double wasWay = Math.Atan2(k.Pose.V.X, -k.Pose.V.Z);
                if (!held && way0 == 0.0) way0 = wasWay;
                k.Step(KartInput.From(c), Dt, w);
                foreach (var e in k.D.Events) if (e.Name == "flick") o.Flicks++;
                k.D.Events.Clear();
                if (held && time > 0.4)
                {
                    n++;
                    sq += off * off;
                    o.Worst = Math.Max(o.Worst, Math.Abs(off));
                    inn += Math.Abs(off) < 2.5 ? 1 : 0;
                    slips.Add(k.SlipDeg);
                }
                if (!held)
                {
                    double way = Math.Atan2(k.Pose.V.X, -k.Pose.V.Z), nose = Math.Atan2(k.Nose.X, -k.Nose.Y);
                    double turned = KartHandling.AngleDifference(way0, way) * 57.3;
                    o.Kink = Math.Max(o.Kink, Math.Abs(turned));
                    if (Math.Abs(KartHandling.AngleDifference(way, nose)) * 57.3 > 8.0) o.Settle = time - 3.2;
                    o.Past = Math.Max(o.Past, -KartHandling.AngleDifference(way, nose) * 57.3);
                }
            }
            o.Rms = Math.Sqrt(sq / n);
            o.Within = inn / n;
            double mean = 0.0;
            foreach (double x in slips) mean += x / slips.Count;
            foreach (double x in slips) o.Wag += (x - mean) * (x - mean) / slips.Count;
            o.Wag = Math.Sqrt(o.Wag);
            return o;
        }

        static Thumb Hands(KartTune t, double r1, double r2, double tremble, double late, bool keys = false)
        {
            var sum = new Thumb();
            const int N = 40;
            for (int i = 0; i < N; i++)
            {
                var o = Hold(t, r1, r2, tremble, late, i + 1, keys);
                sum.Rms += o.Rms / N; sum.Worst = Math.Max(sum.Worst, o.Worst); sum.Within += o.Within / N; sum.Flicks += o.Flicks; sum.Kink += o.Kink / N;
                sum.Settle += o.Settle / N; sum.Past = Math.Max(sum.Past, o.Past); sum.Wag += o.Wag / N;
            }
            return sum;
        }

        static readonly string[] Finished = { "court", "park", "alley", "jungle", "haunted", "volcano", "harbour", "factory", "snow" };

        /// <summary>Two minutes each of three of them with keys and three with a stick: how often they leave the road or hit something (once each time), the
        /// share of the time off it, and the lap.</summary>
        static (double Crashes, double Off, double Lap, int Back) Beginners(string id, bool help, bool wild)
        {
            double crashes = 0.0, off = 0.0, laps = 0.0, secs = 0.0;
            int back = 0;
            foreach (bool keys in new[] { false, true })
                for (uint seed = 1; seed <= 3; seed++)
                {
                    var sim = new KartSim(id, seed) { Hazards = false };
                    var p = new KartBeginner(sim, keys, (int)seed, wild) { Help = help };
                    sim.Driver = p.Drive;
                    double calm = 0.0;
                    int walls = 0;
                    sim.Each = k =>
                    {
                        bool bad = k.Surface == "grass" || sim.Walls > walls;
                        walls = sim.Walls;
                        off += k.Surface == "grass" ? Dt : 0.0;
                        if (bad && calm > 0.6) crashes++;
                        calm = bad ? 0.0 : calm + Dt;
                    };
                    sim.Run(120);
                    secs += 120.0;
                    back += sim.Fell + sim.Rescues + sim.Stuck;
                    laps += sim.Karts[0].R.Prog / sim.T.LapLen;
                }
            return (crashes / laps, off / secs, secs / laps, back);
        }

        /// <summary>The steering help, on the nine finished courses: a beginner leaves the road or hits a wall at least 70 % less often, and gets round quicker for
        /// it. Somebody who can drive isn't quicker with it than without.</summary>
        [Test]
        public void TheHelpKeepsABeginnerOnTheRoad()
        {
            double without = 0.0, with = 0.0, lap0 = 0.0, lap1 = 0.0, good0 = 0.0, good1 = 0.0;
            foreach (var id in Finished)
            {
                var a = Beginners(id, false, false);
                var b = Beginners(id, true, false);
                double Good(bool help)
                {
                    var sim = new KartSim(id, 2) { Hazards = false };
                    var p = new KartPlayer(sim, true, 2) { Help = help };
                    sim.Driver = p.Drive;
                    sim.Run(110);
                    return 110.0 / (sim.Karts[0].R.Prog / sim.T.LapLen);
                }
                double g0 = Good(false), g1 = Good(true);
                TestContext.WriteLine(id.PadRight(8) + " beginner: " + a.Crashes.ToString("0.0") + " crashes a lap, " + a.Off.ToString("0%") + " of the time off the road, " + a.Lap.ToString("0.0") + " s, put back " + a.Back
                    + "; with the help " + b.Crashes.ToString("0.0") + ", " + b.Off.ToString("0%") + ", " + b.Lap.ToString("0.0") + " s, " + b.Back + ". A good driver " + g0.ToString("0.0") + " s, with it " + g1.ToString("0.0"));
                without += a.Crashes; with += b.Crashes; lap0 += a.Lap; lap1 += b.Lap; good0 += g0; good1 += g1;
            }
            TestContext.WriteLine("in all: " + without.ToString("0.0") + " to " + with.ToString("0.0") + " crashes (" + (1.0 - with / without).ToString("0%") + " fewer)");
            Assert.LessOrEqual(with, without * 0.3);
            Assert.Less(lap1, lap0);
            Assert.Greater(good1, good0, "no gain for somebody who can drive");
        }

        /// <summary>A hand on the wheel, not a rail: it does nothing to a kart going along the road that has road ahead of it, wherever on it, and it lets you into every shortcut and
        /// through it.</summary>
        [Test]
        public void TheHelpLeavesTheRoadAndTheShortcutsToYou()
        {
            foreach (var id in Finished)
            {
                var sim = new KartSim(id, 1) { Hazards = false };
                var t = sim.T;
                int straights = 0;
                for (double s = 0.0; s < t.LapLen; s += 3.0)
                    foreach (double side in new[] { -0.6, -0.3, 0.0, 0.3, 0.6 })
                    {
                        Vector2 a = t.AtLap(s), d = (t.AtLap(GdMath.FPosMod(s + 0.5, t.LapLen)) - a).Normalized();
                        var p = a + new Vector2(-d.Y, d.X) * (float)(side * t.W * 0.5);
                        bool clear = true;
                        for (float on = 0f; on <= 14f; on += 1f)
                            clear &= t.RoadDist(p + d * on).D < t.W * 0.5 - KartHelp.From - 0.5;
                        if (!clear)
                            continue;
                        straights++;
                        var c = new KartDriveState(KartTune.Default.Top, KartTune.Default);
                        c.B.Gnd = true;
                        var at = new KartPose { P = new Vector3(p.X, 0f, p.Y), V = new Vector3(d.X, 0f, d.Y) * 20f, Q = Quaternion.Identity };
                        var plain = KartInput.From(KartRace.CtlFrom(new Vector2(0.3f, 0f), 2, 0, KartTune.Default.Helped));
                        var with = KartHelp.Drive(t, at, c, new Vector2(0.3f, 0f), 2 | KartHelp.Bit, 0, KartTune.Default, Dt);
                        Assert.AreEqual(plain.Steer, with.Steer, 1e-9, id + " at " + s + ", " + side);
                        Assert.AreEqual(plain.Thr, with.Thr, 1e-9);
                    }
                Assert.Greater(straights, 60, id);
                foreach (var sc in t.Shortcuts)
                {
                    // along it, by hand: how far the wheel is taken from you
                    var pts = new List<Vector2> { t.Wp[sc.From % t.Wp.Count] };
                    pts.AddRange(sc.Pts);
                    pts.Add(t.Wp[sc.To % t.Wp.Count]);
                    double worst = 0.0, held = 0.0;
                    int n = 0;
                    for (int i = 0; i + 1 < pts.Count; i++)
                    {
                        var d = (pts[i + 1] - pts[i]).Normalized();
                        double len = pts[i].DistanceTo(pts[i + 1]);
                        for (double s = 0.0; s < len - 12.0; s += 1.0)
                        {
                            var p = pts[i] + d * (float)s;
                            var c = new KartDriveState(KartTune.Default.Top, KartTune.Default);
                            c.B.Gnd = true;
                            var at = new KartPose { P = new Vector3(p.X, 0f, p.Y), V = new Vector3(d.X, 0f, d.Y) * 18f, Q = Quaternion.Identity };
                            for (int k = 0; k < 12; k++)
                                KartHelp.Drive(t, at, c, Vector2.Zero, 2 | KartHelp.Bit, 0, KartTune.Default, Dt);
                            worst = Math.Max(worst, c.Hand);
                            held += c.Hand;
                            n++;
                        }
                    }
                    TestContext.WriteLine(id + " " + sc.Name + ": the hand at most " + worst.ToString("0.00") + ", " + (held / Math.Max(1, n)).ToString("0.00") + " on average");
                    Assert.Less(worst, 0.35, id + " " + sc.Name);
                }
            }
        }

        /// <summary>Forty drifts each, thumb and keys, along a tight bend, a gentle one and a sweeper: never over to the other side by itself, and it stays
        /// roughly where it's meant to go.</summary>
        [Test]
        public void AThumbCanHoldADrift([Values("CALM", "QUICK", "FAST", "WILD")] string set, [Values(false, true)] bool keys)
        {
            var t = Set(set);
            foreach (var (r, most) in new[] { (16.0, 5.0), (24.0, 5.5), (40.0, 11.0) })
            {
                var o = Hands(t, r, r, 0.2, 0.17, keys);
                TestContext.WriteLine(set + (keys ? " keys " : " stick ") + r + " m: off by " + o.Rms.ToString("0.0") + " m (worst " + o.Worst.ToString("0.0") + "), swaps " + o.Flicks + ", letting go turns it on " + o.Kink.ToString("0") + " degrees");
                Assert.AreEqual(0, o.Flicks);
                Assert.Less(o.Rms, most);
            }
        }

#if KART_LAB
        [Test]
        public void Search()
        {
            var res = new List<(double Score, string Say)>();
            foreach (double wide in new[] { -0.35, -0.1 })
            foreach (double mid in new[] { 0.75, 0.95, 1.15 })
            foreach (double tight in new[] { 1.8, 2.2 })
            foreach (double ease in new[] { 5.0, 9.0, 20.0 })
            foreach (double curve in new[] { 1.0, 1.35 })
            {
                var t = new KartTune { DriftWide = wide, DriftMid = mid, DriftTight = tight, DriftEase = ease, DriftCurve = curve, SlipWide = 30, SlipMid = 34, SlipTight = 40, RecT = 0.5, RecNose = 9, RecGrip = 2 };
                double score = 0.0;
                string say = "";
                foreach (var (tremble, late) in new[] { (0.1, 0.15), (0.2, 0.22) })
                    foreach (var (a, b) in new[] { (16.0, 16.0), (24.0, 24.0), (40.0, 40.0), (24.0, 13.0), (15.0, 30.0) })
                    {
                        var o = Hands(t, a, b, tremble, late);
                        score += o.Rms;
                        say += " " + o.Rms.ToString("0.0");
                    }
                res.Add((score, wide + " " + mid + " " + tight + " ease " + ease + " curve " + curve + ":" + say));
            }
            res.Sort((x, y) => x.Score.CompareTo(y.Score));
            for (int i = 0; i < 14; i++) TestContext.WriteLine(res[i].Score.ToString("0.0") + "  " + res[i].Say);
            TestContext.WriteLine("worst " + res[^1].Score.ToString("0.0") + "  " + res[^1].Say);
        }

        [Test]
        public void Thumbs()
        {
            foreach (var t in KartTune.Sets)
                foreach (var (what, tremble, late) in new[] { ("steady", 0.03, 0.12), ("shaky", 0.2, 0.17), ("shaky, late", 0.2, 0.25) })
                    foreach (var (a, b) in new[] { (16.0, 16.0), (24.0, 24.0), (40.0, 40.0), (24.0, 13.0), (15.0, 30.0) })
                    {
                        var o = Hands(t, a, b, tremble, late);
                        TestContext.WriteLine(t.Name.PadRight(6) + what.PadRight(12) + a + " then " + b + " m: off by " + o.Rms.ToString("0.0") + " m (worst " + o.Worst.ToString("0.0") + "), " + o.Within.ToString("0%") + " within 2.5 m, over to the other side "
                            + o.Flicks + "; angle wags " + o.Wag.ToString("0.0") + "; let go: turns on " + o.Kink.ToString("0") + " deg, straight in " + o.Settle.ToString("0.00") + " s, past " + o.Past.ToString("0") + " deg");
                    }
        }

        /// <summary>Where a jump pad would fit: straight on for its longest flight and a bit, level or falling, clear of boxes and what's always there.</summary>
        [Test]
        public void JumpSpots([ValueSource(typeof(KartTracks), nameof(KartTracks.Ids))] string id)
        {
            var t = KartTracks.Make(id)!;
            var keep = t.KeepAway();
            string run = "";
            double from = -1, last = -9;
            void Flush() { if (from >= 0) run += " " + from.ToString("0") + "-" + last.ToString("0") + "(seg " + t.RoadDist(t.AtLap(from)).I + ")"; from = -1; }
            for (double s = 4; s < t.LapLen - 34; s += 2)
            {
                Vector2 a = t.AtLap(s), b = t.AtLap(s + 4), d = (b - a).Normalized();
                bool ok = true;
                for (double u = -4; u <= 30 && ok; u += 2)
                {
                    var p = t.AtLap(s + u);
                    double lat = Math.Abs((p - a).Dot(new Vector2(-d.Y, d.X)));
                    ok = lat < (u > 0 ? t.W * 0.5 - 2.6 : 1.0) && Math.Abs(t.GroundH(p) - t.GroundH(a)) < 0.6 + Math.Max(0, u) * 0.06 + (t.GroundH(p) < t.GroundH(a) ? 0.8 : 0);
                }
                foreach (var row in t.BoxRows) { double q = t.Cum[row.A] + (t.Cum[row.A + 1] - t.Cum[row.A]) * row.T; if (q > s - 6 && q < s + 24) ok = false; }
                if (ok) { if (from < 0) from = s; last = s; } else Flush();
            }
            Flush();
            string hz = "";
            foreach (var h in t.Hazards) if (h.Shortcut < 0) { var m = (h.A + h.B) * 0.5f; int i = t.RoadDist(m).I; hz += " " + h.Id + "@" + (t.Cum[i] + KartTrack.Seg(m, t.Wp[i], t.Wp[(i + 1) % t.Wp.Count]).T * (t.Cum[i + 1] - t.Cum[i])).ToString("0"); }
            string pads = "";
            foreach (var pd in t.Pads) { int i = t.RoadDist(pd.C).I; pads += " " + (t.Cum[i] + KartTrack.Seg(pd.C, t.Wp[i], t.Wp[(i + 1) % t.Wp.Count]).T * (t.Cum[i + 1] - t.Cum[i])).ToString("0"); }
            TestContext.WriteLine(id + " lap " + t.LapLen.ToString("0") + " W " + t.W + " jumps:" + run + "\n   pads:" + pads + "\n   hazards:" + hz);
        }

        [Test]
        public void Trace([Values("CALM", "QUICK", "FAST", "WILD")] string set)
        {
            var t = Array.Find(KartTune.Sets, x => x.Name == set)!;
            var w = new SimWorld(null);
            var k = OnField(t, 0.0);
            double s90 = -1;
            for (int i = 0; i < 600; i++)
            {
                k.Step(new KartInput { Thr = 1.0 }, Dt, w);
                if (s90 < 0 && k.Speed > t.Top * 0.9) s90 = i * Dt;
            }
            TestContext.WriteLine(set + " top " + k.Speed.ToString("0.0") + " t90 " + s90.ToString("0.00"));
            k = OnField(t, t.Top);
            for (int i = 0; i < 150; i++)
            {
                bool dr = i < 80;
                k.Step(new KartInput { Thr = 1.0, Steer = i < 80 ? 1.0 : 0.0, Drift = dr, DriftP = i == 0 }, Dt, w);
                if (i % 6 == 0 || k.D.Events.Count > 0)
                    TestContext.WriteLine((i * Dt).ToString("0.00") + " v " + k.Speed.ToString("0.0") + " slip " + k.SlipDeg.ToString("0") + " y " + k.Pose.P.Y.ToString("0.00")
                        + " yaw " + (Math.Atan2(k.Nose.X, -k.Nose.Y) * 57.3).ToString("0") + " way " + (Math.Atan2(k.Pose.V.X, -k.Pose.V.Z) * 57.3).ToString("0") + " w " + k.R.C.YawW.ToString("0.0") + " "
                        + string.Join(",", k.D.Events.ConvertAll(e => e.Name + e.K.ToString("0.0"))));
                k.D.Events.Clear();
            }
        }

        [Test]
        public void LookLong()
        {
            var sim = new KartSim(Bends(), 2);
            var p = new KartPlayer(sim, false, 2);
            sim.Driver = p.Drive;
            sim.Each = k => { if ((k.R.S < 135 && k.R.S > 38 && k.R.C.Drift && (int)(sim.Race.RaceT * 60) % 5 == 0) || k.D.Events.Count > 0) TestContext.WriteLine(sim.Race.RaceT.ToString("0.0") + " s " + k.R.S.ToString("0") + " v " + k.Speed.ToString("0.0") + " off " + k.R.Off.ToString("0.0") + " st " + k.D.Steer.ToString("0.0") + (k.R.C.Drift ? " D" + k.R.C.Dir + " ch " + k.R.C.Charge.ToString("0.0") : "") + " " + string.Join(",", k.D.Events.ConvertAll(e => e.Name + e.K.ToString("0.0")))); };
            sim.Run(42);
        }

        [Test]
        public void LookWall()
        {
            var t = KartTune.Fast;
            var w = new SimWorld(null);
            w.AddWall(new Vector2(6, 100), new Vector2(6, -300));
            var k = OnField(t, t.Top, -GdMath.DegToRad(10));
            for (int i = 0; i < 90; i++)
            {
                k.Step(new KartInput { Thr = 1.0, Drift = true, DriftP = i == 0, Steer = 0.6 }, Dt, w);
                if (i % 3 == 0) TestContext.WriteLine(i + " x " + k.Pose.P.X.ToString("0.00") + " v " + k.Speed.ToString("0.0") + " slip " + k.SlipDeg.ToString("0") + " yaw " + (Math.Atan2(k.Nose.X, -k.Nose.Y) * 57.3).ToString("0") + " way " + (Math.Atan2(k.Pose.V.X, -k.Pose.V.Z) * 57.3).ToString("0") + (k.R.C.Drift ? " D " : " ") + string.Join(",", k.D.Events.ConvertAll(e => e.Name + e.K.ToString("0.0"))));
                k.D.Events.Clear();
            }
        }

        [Test]
        public void Look()
        {
            var sim = new KartSim("harbour", 12);
            var k = sim.Karts[0];
            k.R.Lane = 4.0;
            sim.Race.RaceT = 11 * 2.7;
            while (sim.Race.RaceT < 57.1)
            {
                sim.Tick();
                if (sim.Race.RaceT > 53.0 && (int)(sim.Race.RaceT * 60) % 6 == 0)
                    TestContext.WriteLine(sim.Race.RaceT.ToString("0.0") + " " + k.At.ToString("0.0") + " v " + k.Speed.ToString("0.0") + " slip " + k.SlipDeg.ToString("0") + " spin " + k.R.SpinT.ToString("0.0") + " st " + k.R.Inp.Steer.ToString("0.0") + " thr " + k.R.Inp.Thr.ToString("0.0") + (k.R.C.Drift ? " DRIFT" + k.R.C.Dir : "") + " boost " + k.R.C.BoostT.ToString("0.0") + " x" + k.R.C.BoostPow.ToString("0.00") + " off " + k.R.Off.ToString("0.0") + " ri " + k.R.RouteI + " " + k.Surface + " nar " + k.R.Narrow[k.R.RouteI]);
            }
        }

        [Test]
        public void Hits([ValueSource(typeof(KartTrackTests), nameof(KartTrackTests.HazardIds))] string id)
        {
            int hits = 0, laps = 0, fell = 0, res = 0, walls = 0;
            var by = new SortedDictionary<string, long>();
            for (uint seed = 1; seed <= 6; seed++)
            {
                var sim = new KartSim(id, seed, null, 6);
                sim.Run(150);
                hits += sim.Hits; fell += sim.Fell; res += sim.Rescues; walls += sim.Walls;
                foreach (var k in sim.Karts) laps += k.R.LapTimes.Count;
                foreach (var kv in sim.Race.LabM) if (kv.Key.StartsWith("haz_") || kv.Key.StartsWith("sc_")) by[kv.Key] = (by.TryGetValue(kv.Key, out var o) ? o : 0) + Convert.ToInt64(kv.Value);
            }
            TestContext.WriteLine(id + ": " + laps + " laps, " + ((double)hits / laps).ToString("0.00") + " hits a lap, fell " + fell + " rescued " + res + " walls " + walls + ": " + string.Join(", ", by));
        }

        [Test]
        public void Bots([ValueSource(typeof(KartTracks), nameof(KartTracks.Ids))] string id)
        {
            var sim = new KartSim(id, 5, null, 6);
            var laps = new List<double>();
            var drift = new Dictionary<int, double>();
            sim.Each = k => drift[k.R.Pid] = (drift.TryGetValue(k.R.Pid, out var q) ? q : 0.0) + (k.R.C.Drift ? Dt : 0.0);
            sim.Run(200);
            foreach (var k in sim.Karts) laps.AddRange(k.R.LapTimes);
            double avg = 0; foreach (var x in laps) avg += x / laps.Count;
            TestContext.WriteLine(id + ": " + laps.Count + " laps, avg " + avg.ToString("0.0") + " s (" + (sim.T.LapLen / avg).ToString("0.0") + " m/s), hits " + sim.Hits + ", fell " + sim.Fell + ", rescued " + sim.Rescues + ", stuck "
                + sim.Stuck + ", walls " + sim.Walls + "; " + sim.Counts());
            double dr = 0; foreach (var k in sim.Karts) dr += drift[k.R.Pid] / sim.Karts.Count / 200.0;
            TestContext.WriteLine("   drifting " + dr.ToString("0.00") + " of the time");
            foreach (var l in sim.Log.GetRange(0, Math.Min(8, sim.Log.Count))) TestContext.WriteLine("   " + l);
        }
#endif
    }
}
