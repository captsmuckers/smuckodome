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
    /// <summary>Wave 3 (--kart-wave3: the tank, the zombies, the police car, the ball and chain, the arms truck) on the real tracks, on another's screen, and
    /// how it moves. Its rules alone: port/tests/Kart/KartRiotTests.cs; whole races with it: KartItemsTests.SixteenWithWaveThree.</summary>
    public class KartRiotTests
    {
        static void Done()
        {
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
            KartRaceMode.Riot = false;
            KartRaceMode.BotSkillArg = false;
        }

        static SessionPeer Host(string track, string lab = "kart16")
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.Riot = true;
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

        /// <summary>The police car round a whole lap in the outermost lanes and the middle, the arms truck down the middle: no part of either goes through anything solid, and
        /// neither ever stops. Then the zombies, let out at every spot of the road and in every shortcut: none in a wall or on the far side of one, all of them on the
        /// ground, and none walks through one.</summary>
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
                foreach (var (kind, lane) in new[] { ("police", -edge), ("police", 0.0), ("police", edge), ("truck", 0.0) })
                {
                    var car = R.Put(kind, null, R.RoadAt(5.0, lane), t => { t.S = 5.0; t.Wait = lane; t.Since = -9.0; t.Uses = 8; t.Life = 999.0; });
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
                    slowest = Math.Min(slowest, gone / secs / (kind == "police" ? KartRace.PoliceV : KartRace.TruckWaits));
                    R.Remove(car, "fade");
                }
                int cars = bad.Count;
                foreach (var (r, k) in were)
                    r.R.Kart = k;
                // the dead
                var me = m.Racers[0];
                var spots = new List<(string What, Vec3 At, Vec3 Way)>();
                for (double s = 8.0; s < R.T.LapLen; s += 24.0)
                    spots.Add(("road " + s.ToString("0"), R.RoadAt(s, 0.0), R.RoadAt(s + 2.0, 0.0)));
                foreach (var sc in R.T.Shortcuts)
                    for (int i = 0; i + 1 < sc.Pts.Count; i++)
                        foreach (float u in new[] { 0.3f, 0.8f })
                            spots.Add((sc.Name + " " + i, R.T.S3(Vec2.Lerp(sc.Pts[i], sc.Pts[i + 1], u)), R.T.S3(Vec2.Lerp(sc.Pts[i], sc.Pts[i + 1], u + 0.1f))));
                int let = 0;
                double sunk = 0.0;
                foreach (var (what, at, way) in spots)
                {
                    foreach (var t in R.Things.ToArray())
                        R.Remove(t, "fade");
                    var d = way - at;
                    var rb = me.Kart.GetComponent<Rigidbody>();
                    var rot = Quaternion.LookRotation(new Vector3(d.X, 0f, -d.Z));
                    rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(way.ToUnity() - at.ToUnity(), Vector3.up).normalized);
                    var p = at.ToUnity() + Vector3.up * 0.45f;
                    rb.position = p;
                    rb.rotation = rot;
                    me.Kart.transform.SetPositionAndRotation(p, rot);
                    rb.linearVelocity = Vector3.zero;
                    Physics.SyncTransforms();
                    KartRace.Disarm(me.R);
                    me.R.GapT = me.R.SpinT = 0.0;
                    Assert.IsTrue(R.Give(me.R, "zombies") && R.UseFront(me.R, false), what);
                    foreach (var z in R.Things.Where(t => t.Kind == "zombie").ToArray())
                    {
                        let++;
                        if (m.Ray(at + Vec3.UnitY * 0.8f, z.Pos + Vec3.UnitY * 0.8f) < 0.99)
                            bad.Add("zombie behind a wall, " + what + ": " + z.Pos.ToString("0.0", null));
                        if (srv.Session.PhysicsScene.Raycast(z.Pos.ToUnity() + Vector3.up * 1.2f, Vector3.down, out var h, 6f, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore) && h.collider.attachedRigidbody == null)
                        {
                            sunk = Math.Max(sunk, Math.Abs(h.point.y - z.Pos.Y));
                            if (Math.Abs(h.point.y - z.Pos.Y) > 0.45)
                                bad.Add("zombie " + (z.Pos.Y - h.point.y).ToString("0.0") + " m off the ground, " + what);
                        }
                    }
                    var old = R.Things.Where(t => t.Kind == "zombie").ToDictionary(t => t, t => t.Pos);
                    for (int i = 0; i < 240; i++)
                    {
                        R.ItemsTick(1.0 / 60.0, g);
                        if (i % 20 != 19)
                            continue;
                        foreach (var z in old.Keys.ToArray())
                            if (!z.Gone && z.Target == 0)
                            {
                                if (m.Ray(old[z] + Vec3.UnitY * 0.8f, z.Pos + Vec3.UnitY * 0.8f) < 0.999)
                                    bad.Add("zombie walked through a wall, " + what);
                                old[z] = z.Pos;
                            }
                    }
                    yield return null;
                }
                Debug.Log("PCLAB riot " + track + ": the cars " + cars + " times through something, slowest " + slowest.ToString("0.00") + " of their speed; " + let + " zombies at " + spots.Count + " spots, at most " + sunk.ToString("0.00")
                    + " m off the ground; " + bad.Count + " bad: " + string.Join("; ", bad.Take(14)));
                Assert.Greater(slowest, 0.9, "they keep going");
                Assert.IsEmpty(bad);
            }
            finally { Done(); }
        }

        /// <summary>One who joins late sees the police car, the truck, the ball and a zombie on a kart's tail where they are, as KartLilithTests.ALateJoinerSeesHer
        /// measures it: against where each should be by the last word heard.</summary>
        [UnityTest]
        public IEnumerator ALateJoinerSeesTheSame()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.Riot = true;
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
                R.Put("truck", null, R.RoadAt(200.0, 0.0), t => { t.S = 200.0; t.Uses = 8; t.Since = -9.0; t.Life = 60.0; });
                R.Put("police", a.R, R.RoadAt(320.0, 2.0), t => { t.S = 320.0; t.Wait = 2.0; t.Life = 60.0; });
                R.Put("ball", a.R, a.Kart.Position, t => { t.Target = a.R.Pid; t.Life = 60.0; });
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Late", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode x && x.T != null && x.Own != null && x.SeenThings.Count >= 3, 40, "the late joiner is in and has them all");
                var c = (KartRaceMode)cl.Session.Mode!;
                Assert.AreEqual(a.R.Pid, c.SeenThings.Values.Single(t => t.Kind == "ball").Target);
                foreach (var kind in new[] { "police", "truck" })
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
                R.Put("zombie", null, a.Kart.Position, t => { t.Target = a.R.Pid; t.Since = 0.0; });
                a.R.TankT = 0.0;
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "zombie" && t.Target == a.R.Pid), 5, "it hangs on the same kart");
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.All(t => t.Kind != "zombie"), 8, "and lets go");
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
                R.Put("truck", null, R.RoadAt(300.0, 0.0), t => { t.S = 300.0; t.Uses = 8; t.Since = -9.0; t.Life = 60.0; });
                R.Put("zombie", null, R.RoadAt(420.0, 0.0), t => t.Life = 60.0);
                R.Put("zombie", null, me.Kart.Position, t => { t.Target = me.R.Pid; t.Life = 60.0; });
                m.Racers[1].R.TankT = 60.0;
                var last = new Dictionary<Transform, (Vector3 Turn, Vector3 Pos)>();
                var rot = new Dictionary<Transform, (Quaternion R, Vector3 P)>();
                var back = new Dictionary<Transform, int>();
                var worst = "";
                int most = 0;
                for (int i = 0; i < 300; i++)
                {
                    foreach (var r in m.Racers)
                        r.R.ClungT = 0.0;
                    R.RaceT = 40.0;
                    R.ItemsTick(1.0 / 60.0, g);
                    foreach (var t in R.Things)
                    {
                        if (t.Kind == "zombie" && t.Target != 0)
                            t.Since = t.Age;   // (it doesn't let go)
                        if (!m.SeenThings.TryGetValue(t.Id, out var s))
                            m.SeenThings[t.Id] = s = t.Copy();
                        (s.Pos, s.Vel, s.Age, s.Target) = (t.Pos, t.Vel, t.Age, t.Target);
                    }
                    if (!m.Arms.ContainsKey(m.Racers[1].R.Pid))
                        m.Arms[m.Racers[1].R.Pid] = new KartArmsState { Pid = m.Racers[1].R.Pid, Eid = m.Racers[1].Kart.Eid };
                    m.Arms[m.Racers[1].R.Pid].Flags = KartArmsState.Tank;
                    view.Frame(1f / 60f);
                    if (i < 60)
                        continue;   // (they get into their stride)
                    foreach (var x in view.Root.GetComponentsInChildren<Transform>(true).Concat(view.Karts[m.Racers[1].R.Pid].Root.GetComponentsInChildren<Transform>(true)))
                    {
                        if (x.name.Contains("wheel") || x.name.Contains("cyl") || x.name == "part" || x.name == "bit" || x.name == "puff" || x.GetComponentInParent<KartBat>() != null)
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
                Assert.Greater(rot.Count, 20);
                Assert.LessOrEqual(most, 9, worst + " shivers");
            }
            finally
            {
                view?.Dispose();
                Done();
            }
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
