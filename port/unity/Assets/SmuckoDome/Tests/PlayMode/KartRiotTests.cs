using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.Kart.Items;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The three big ones (the tank, the police car, the ball and chain) on the real tracks, on another's screen, how they move, and how often they turn up.
    /// Their rules alone: port/tests/Kart/KartRiotTests.cs; whole races of sixteen: KartItemsTests.SixteenWithEverythingOn.</summary>
    public class KartRiotTests
    {
        static void Done()
        {
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
            KartRaceMode.BotSkillArg = false;
        }

        static SessionPeer Host(string track, string lab = "kart16")
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            var m = (KartRaceMode)srv.Session.Mode!;
            for (int i = 0; i < 60 * 15 && m.Race!.State != "race"; i++)
                srv.Session.Tick();
            Assert.AreEqual("race", m.Race!.State);
            m.Race.Hooks.Clear();
            m.Race.BotWants = (_, __) => (false, false);
            Physics.SyncTransforms();
            return srv;
        }

        /// <summary>Nothing solid between two points for something `half` m either side of its middle, knee and shoulder high.</summary>
        static bool Clear(KartRaceMode m, Vec3 a, Vec3 b, float half)
        {
            var d = b - a;
            if (d.Length() < 0.01f)
                return true;
            var side = Vec3.Normalize(new Vec3(-d.Z, 0, d.X)) * half;
            foreach (float s in new[] { -1f, 0f, 1f })
                foreach (float y in new[] { 0.7f, 1.5f })
                    if (m.Ray(a + side * s + Vec3.UnitY * y, b + side * s + Vec3.UnitY * y) < 0.999)
                        return false;
            return true;
        }

        /// <summary>The police car round a whole lap in the outermost lanes and the middle: no part of it goes through anything solid, and it never stops.</summary>
        [UnityTest]
        public IEnumerator NothingOfItThroughAWall([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "space", "neon", "beach")] string track)
        {
            try
            {
                using var srv = Host(track);
                var m = (KartRaceMode)srv.Session.Mode!;
                var R = m.Race!;
                var g = new GodotGlobalRandom(5);
                var bad = new List<string>();
                double slowest = 9.0;
                // out of their way
                var were = m.Racers.Select(r => (r, r.R.Kart)).ToList();
                foreach (var (r, _) in were)
                    r.R.Kart = null;
                double edge = R.T.W * 0.5 - 1.6;
                foreach (var (kind, lane) in new[] { ("police", -edge), ("police", 0.0), ("police", edge) })
                {
                    var car = R.Put(kind, null, R.RoadAt(5.0, lane), t => { t.S = 5.0; t.Wait = lane; t.Life = 999.0; });
                    var was = car.Pos;
                    double gone = 0.0, secs = 0.0;
                    for (int i = 0; i < 60 * 150 && gone < R.T.LapLen; i++)
                    {
                        secs += 1.0 / 60.0;
                        R.RaceT = 40.0;   // (nothing else starts)
                        R.ItemsTick(1.0 / 60.0, g);
                        if (car.Gone)
                        {
                            bad.Add(kind + " " + lane.ToString("0.0") + ": gone at " + gone.ToString("0") + " m");
                            break;
                        }
                        if (i % 3 != 2)
                            continue;
                        if (!Clear(m, was, car.Pos, 0.95f))
                            bad.Add(kind + " " + lane.ToString("0.0") + ": " + car.Pos.ToString("0.0", null));
                        gone += Vec3.Distance(was, car.Pos);
                        was = car.Pos;
                        if (i % 600 == 599)
                            yield return null;
                    }
                    slowest = Math.Min(slowest, gone / secs / KartRace.PoliceV);
                    R.Remove(car, "fade");
                }
                Debug.Log("PCLAB riot " + track + ": the police car " + bad.Count + " times through something in three laps, slowest " + slowest.ToString("0.00") + " of its speed: " + string.Join("; ", bad.Take(14)));
                Assert.Greater(slowest, 0.9, "they keep going");
                Assert.IsEmpty(bad);
            }
            finally { Done(); }
        }

        /// <summary>One who joins late sees the police car and the ball where they are, as KartLilithTests.ALateJoinerSeesHer
        /// measures it: against where each should be by the last word heard.</summary>
        [UnityTest]
        public IEnumerator ALateJoinerSeesTheSame()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,1", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                srv.Node.MaxFrameTicks = 1;
                var one = DeadlineLabTests.Join(LabPort.At(1), "First", kids, LabPort.At(1));
                one.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => m.Race != null && m.Race.State == "race" && m.Racers.Count == 1, 40, "one is racing");
                var R = m.Race!;
                R.Hooks.Clear();
                var a = m.Racers[0];
                R.Put("police", a.R, R.RoadAt(320.0, 2.0), t => { t.S = 320.0; t.Wait = 2.0; t.Life = 60.0; });
                R.Put("ball", a.R, a.Kart.Position, t => { t.Target = a.R.Pid; t.Life = 60.0; });
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Late", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode x && x.T != null && x.Own != null && x.SeenThings.Count >= 2, 40, "the late joiner is in and has them all");
                var c = (KartRaceMode)cl.Session.Mode!;
                Assert.AreEqual(a.R.Pid, c.SeenThings.Values.Single(t => t.Kind == "ball").Target);
                foreach (var kind in new[] { "police" })
                {
                    var car = R.Things.Single(t => t.Kind == kind);
                    var seen = c.SeenThings[car.Id];
                    var had = new List<(double At, KartThing Car)>();
                    KartThing? should = null;
                    double now = 0.0, worst = 0.0, worstNow = 0.0;
                    int heard = c.Got.TryGetValue("move", out int h0) ? h0 : 0;
                    while (now < 6.0 && !car.Gone)
                    {
                        worstNow = Math.Max(worstNow, Vec3.Distance(car.Pos, seen.Pos));
                        had.Add((now, car.Copy()));
                        yield return null;
                        now += Time.deltaTime;
                        if (should != null)
                            KartRace.MoveThing(c.T!, should, Time.deltaTime);
                        if (c.Got.TryGetValue("move", out int h) && h != heard)
                        {
                            heard = h;
                            should = had[Math.Max(0, had.FindLastIndex(x => x.At <= now - 0.06))].Car.Copy();
                            should.Unheard = 0.0;
                            KartRace.MoveThing(c.T!, should, 0.06);
                        }
                        if (should != null && now > 0.5)
                            worst = Math.Max(worst, Vec3.Distance(should.Pos, seen.Pos));
                    }
                    Debug.Log("PCLAB riot_net " + kind + ": " + worst.ToString("0.0") + " m from where it should be at most, " + worstNow.ToString("0.0") + " m from the server's own");
                    Assert.Less(worst, 5.0, kind + ": the same place on both screens");
                }
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Done();
            }
        }

        /// <summary>The race is over: what flew, burned or lay about is gone, on the server and on a joined player's screen (there it flew on through the results).</summary>
        [UnityTest]
        public IEnumerator NothingFliesThroughTheResults()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(1), "First", kids, LabPort.At(1));
                yield return NetHandshakeTests.Until(() => m.Race != null && m.Race.State == "race" && cl.Session.Mode is KartRaceMode x && x.T != null && x.Own != null, 40, "racing");
                var R = m.Race!;
                var c = (KartRaceMode)cl.Session.Mode!;
                R.Put("rocket", null, R.RoadAt(200.0, 0.0), t => { t.Vel = R.RoadAt(203.0, 0.0) - R.RoadAt(200.0, 0.0); t.Life = 60.0; });
                R.Put("police", null, R.RoadAt(300.0, 0.0), t => { t.S = 300.0; t.Life = 60.0; });
                R.Put("smoke", null, R.RoadAt(120.0, 0.0), t => t.Life = 60.0);
                R.Put("oil", null, R.RoadAt(130.0, 0.0));
                yield return NetHandshakeTests.Until(() => c.SeenThings.Count >= 4, 5, "all of it on my screen");
                R.State = "done";
                yield return NetHandshakeTests.Until(() => R.Things.Count == 0 && c.SeenThings.Count == 0, 5, "gone on both");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Done();
            }
        }

        /// <summary>The owner's rule for every game: a body may fall, it may not twitch. Each of them drawn for four seconds at 60 a second: nothing in it turns back and forth
        /// more often than about twice a second, and nothing jumps.</summary>
        [Test]
        public void NothingOfItShivers()
        {
            using var srv = Host("court");
            KartItemsView? view = null;
            try
            {
                var m = (KartRaceMode)srv.Session.Mode!;
                var R = m.Race!;
                var g = new GodotGlobalRandom(5);
                view = new KartItemsView(m);
                var me = m.Racers[0];
                R.Put("police", null, R.RoadAt(30.0, 0.0), t => { t.S = 30.0; t.Life = 60.0; });
                R.Put("ball", null, me.Kart.Position, t => { t.Target = me.R.Pid; t.Life = 60.0; });
                m.Racers[1].R.TankT = 60.0;
                var last = new Dictionary<Transform, (Vector3 Turn, Vector3 Pos)>();
                var rot = new Dictionary<Transform, (Quaternion R, Vector3 P)>();
                var back = new Dictionary<Transform, int>();
                var worst = "";
                int most = 0;
                for (int i = 0; i < 300; i++)
                {
                    R.RaceT = 40.0;
                    R.ItemsTick(1.0 / 60.0, g);
                    foreach (var t in R.Things)
                    {
                        if (!m.SeenThings.TryGetValue(t.Id, out var s))
                            m.SeenThings[t.Id] = s = t.Copy();
                        (s.Pos, s.Vel, s.Age, s.Target) = (t.Pos, t.Vel, t.Age, t.Target);
                    }
                    if (!m.Arms.ContainsKey(m.Racers[1].R.Pid))
                        m.Arms[m.Racers[1].R.Pid] = new KartArmsState { Pid = m.Racers[1].R.Pid, Eid = m.Racers[1].Kart.Eid };
                    m.Arms[m.Racers[1].R.Pid].Flags = KartArmsState.Tank;
                    view.Frame(1f / 60f);
                    view.Late();
                    if (i < 60)
                        continue;   // (they get into their stride)
                    foreach (var x in view.Root.GetComponentsInChildren<Transform>(true).Concat(view.Karts[m.Racers[1].R.Pid].Root.GetComponentsInChildren<Transform>(true)))
                    {
                        if (x.name == "iron ball" || x.name == "chain link" || x.name == "swivel" || x.name.Contains("wheel") || x.name.Contains("cyl") || x.name == "part" || x.name == "bit" || x.name == "puff" || x.GetComponentInParent<KartBat>() != null)
                            continue;   // (what's meant to spin; the bits of smoke)
                        var now = (x.localRotation, x.localPosition);
                        if (rot.TryGetValue(x, out var w))
                        {
                            (now.localRotation * Quaternion.Inverse(w.R)).ToAngleAxis(out float a, out var ax);
                            if (a > 180f)
                                a -= 360f;
                            var turn = Mathf.Abs(a) < 0.03f || float.IsInfinity(ax.x) ? Vector3.zero : ax * a;
                            var step = now.localPosition - w.P;
                            var was = last.TryGetValue(x, out var l) ? l : (Vector3.zero, Vector3.zero);
                            if (Vector3.Dot(turn, was.Item1) < 0f || (step.magnitude > 0.002f && Vector3.Dot(step, was.Item2) < 0f))
                            {
                                back[x] = back.TryGetValue(x, out int n) ? n + 1 : 1;
                                if (back[x] > most)
                                    (most, worst) = (back[x], Path(x));
                            }
                            last[x] = (turn == Vector3.zero ? was.Item1 : turn, step.magnitude > 0.002f ? step : was.Item2);
                        }
                        rot[x] = now;
                    }
                }
                Debug.Log("PCLAB riot_still: " + rot.Count + " pieces watched for 4 s; the one that turns back most often: " + worst + ", " + most + " times");
                Assert.Greater(rot.Count, 12);
                Assert.LessOrEqual(most, 9, worst + " shivers");
            }
            finally
            {
                view?.Dispose();
                Done();
            }
        }

        /// <summary>The owner: "it's not attached to anything". The chain from the swivel on the kart's hoop to the ring on the ball, on a kart that drives, turns and does
        /// tricks, and with a wall pulling the ball in: no gap at either end nor between two links, and in line, in every picture.</summary>
        [UnityTest]
        public IEnumerator TheChainHoldsTheBall()
        {
            yield return null;
            using var srv = Host("court");
            KartItemsView? view = null;
            try
            {
                var m = (KartRaceMode)srv.Session.Mode!;
                var R = m.Race!;
                m.ItemsView = view = new KartItemsView(m);
                double acc = 0.0, most = 0.0, bend = 0.0, shortest = 9.0, longest = 0.0, tilt = 0.0;
                srv.Session.TickClock = () => acc * 60.0;
                var me = m.Racers[0];
                var look = KartLook.On(me.Kart, m);
                look.enabled = false;
                me.Kart.GetComponent<KartLookBack>().enabled = false;
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.layer = PhysicsLayers.UnityLayerOf(1);
                wall.transform.localScale = new Vector3(0.2f, 3f, 400f);
                int seen = 0;
                for (int f = 0; f < 120 * 12; f++)
                {
                    look.Undo();
                    for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                    {
                        me.R.HazT = 0.5;
                        if (!R.Things.Exists(t => t.Kind == "ball"))
                            R.Put("ball", null, me.Kart.Position, t => { t.Target = me.R.Pid; t.Life = 999.0; });
                        srv.Session.Tick();
                    }
                    acc = Math.Max(acc, 0.0);
                    // (from the sixth second on a wall comes along, 1.6 m to its right)
                    var k = KartLook.Drawn(me.Kart);
                    wall.transform.SetPositionAndRotation(k.position + k.rotation * new Vector3(f > 720 ? 1.7f : 60f, 0f, 0f), k.rotation);
                    Physics.SyncTransforms();
                    m.ClientFrame(1.0 / 120.0);
                    look.Draw(1f / 120f);
                    view.Late();
                    var ball = view.Root.Find("ball");
                    if (ball == null || f < 30)
                        continue;
                    seen++;
                    var swivel = me.Kart.transform.Find("kart arms/ball hoop/swivel");
                    Assert.IsNotNull(swivel, "a hoop on the kart");
                    var links = new List<Transform>();
                    foreach (Transform c in ball)
                        if (c.name == "chain link" && c.gameObject.activeSelf)
                            links.Add(c);
                    var iron = ball.Find("iron ball");
                    Vector3 eye = swivel.TransformPoint(new Vector3(0f, 0f, KartWeaponArt.EyeAt)), ring = iron.TransformPoint(new Vector3(0f, KartWeaponArt.BallRing, 0f));
                    most = Math.Max(most, Math.Max(Vector3.Distance(eye, links[0].position), Vector3.Distance(ring, links[links.Count - 1].position)));
                    // the swivel sits on the hoop as it's drawn, whatever the kart does
                    most = Math.Max(most, Vector3.Distance(swivel.position, me.Kart.transform.Find("kart arms").TransformPoint(KartWeaponArt.HoopTop)));
                    tilt = Math.Max(tilt, Quaternion.Angle(me.Kart.transform.Find("kart arms").rotation, k.rotation));
                    for (int i = 1; i < links.Count; i++)
                    {
                        float step = Vector3.Distance(links[i].position, links[i - 1].position);
                        (shortest, longest) = (Math.Min(shortest, step), Math.Max(longest, step));
                        bend = Math.Max(bend, Vector3.Cross((ring - eye).normalized, links[i].position - eye).magnitude);
                    }
                }
                Debug.Log(FormattableString.Invariant($"PCLAB riot_chain: {seen} pictures, the ends at most {most * 1000.0:0.00} mm off, links {shortest:0.000} to {longest:0.000} m apart, {bend * 1000.0:0.00} mm out of line; the kart leaned up to {tilt:0} degrees"));
                Assert.Greater(seen, 1000);
                Assert.Less(most, 0.002, "it starts in the eye on the kart and ends in the ring on the ball");
                Assert.Less(bend, 0.002, "taut");
                Assert.Less(longest, 0.36, "each link in the next (they're 36 cm long)");
                Assert.Greater(tilt, 3.0, "(the kart leaned)");
            }
            finally
            {
                view?.Dispose();
                Done();
            }
        }

        static readonly List<(string Track, int Tank, int Police, int Ball)> Seen = new List<(string, int, int, int)>();

        /// <summary>An ordinary race of eight, as anybody starts one: it runs to its end, how often each of the three turns up, and never two at once.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator AnOrdinaryRace([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "space", "neon", "beach")] string track, [Values(1, 2)] int race)
        {
            KartRaceMode.LabOverride = "kart";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                for (int i = 0; i < race * 7; i++)
                    srv.Session.Rng.Randi();   // (another race)
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                int most = 0, home = 0;
                double secs = 0.0;
                for (int i = 0; i < 60 * 400 && home < m.Racers.Count + (i < 600 ? 1 : 0); i++)
                {
                    srv.Session.Tick();
                    if (m.Race == null || m.Race.State != "race" && i < 1200)
                        continue;
                    var R = m.Race;
                    most = Math.Max(most, R.Things.Count(t => t.Kind == "police" || t.Kind == "ball") + R.Racers.Count(r => r.TankT > 0.0));
                    home = R.Racers.Count(r => r.Fin);
                    secs = R.RaceT;
                    if (i % 900 == 899)
                        yield return null;
                }
                int N(string k) => m.LabM.TryGetValue(k, out var v) ? Convert.ToInt32(v) : 0;
                // (a tank's press counts once for itself and once for every shell)
                Seen.Add((track, N("tanks"), N("used_police"), N("used_ball")));
                Debug.Log(FormattableString.Invariant($"PCLAB riot_race {track} {race}: {m.Racers.Count} karts, {home} home after {secs:0} s; tank {N("tanks")}, police {N("used_police")}, ball {N("used_ball")}, at most {most} at once; {N("hit_tank") + N("hit_shell")} / {N("hit_police")} / {N("hit_ball")} hits; {N("items_got")} weapons off hooks. So far, a race: {Seen.Average(x => x.Tank):0.00} / {Seen.Average(x => x.Police):0.00} / {Seen.Average(x => x.Ball):0.00} in {Seen.Count}"));
                Assert.AreEqual(8, m.Racers.Count);
                Assert.AreEqual(8, home, "everyone gets home");
                Assert.LessOrEqual(most, 1, "one at a time");
            }
            finally { Done(); }
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
