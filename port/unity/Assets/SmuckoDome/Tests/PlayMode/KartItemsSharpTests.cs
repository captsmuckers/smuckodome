using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.Kart.Items;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The PC, 2026-12-22: at 120 pictures a second a sticky or a bottle stood still in every other one. What flies, drives, walks and hangs on somebody in the
    /// kart race, about 120 pictures a second, on the host's screen and on a joined player's: for each, the share of pictures it stood still in though it was
    /// on its way, and how far a picture is off the straight line between its neighbours. Both with KartRaceMode.ThingsBetween off (as it was) and on.
    /// </summary>
    public class KartItemsSharpTests
    {
        /// <summary>Where everything was drawn, picture by picture.</summary>
        sealed class Log
        {
            sealed class Row { public string Name = ""; public readonly List<(double T, Vector3 P)> At = new List<(double, Vector3)>(); }
            readonly Dictionary<Transform, Row> _rows = new Dictionary<Transform, Row>();
            /// <summary>What hangs on a kart, seen from a spot of the kart as drawn: how far that wanders (m, by name).</summary>
            public readonly Dictionary<string, List<float>> Loose = new Dictionary<string, List<float>>();

            public void Add(Transform t, string name, double now)
            {
                if (!_rows.TryGetValue(t, out var r))
                    _rows[t] = r = new Row { Name = name };
                r.At.Add((now, t.position));
            }

            readonly Dictionary<int, (int On, double T)> _since = new Dictionary<int, (int, double)>();
            /// <summary>It's been on this kart for a moment (it takes a quarter of a second to jump over to the next).</summary>
            public bool Settled(KartThing t, double now)
            {
                if (!_since.TryGetValue(t.Id, out var s) || s.On != t.Target)
                    _since[t.Id] = s = (t.Target, now);
                return now - s.T > 0.4;
            }

            public sealed class Sum { public int N, Still, Moves; public readonly List<double> Off = new List<double>(); public double Share => Moves == 0 ? 0.0 : (double)Still / Moves; public double Mid => Off.Count == 0 ? 0.0 : Off.OrderBy(x => x).ElementAt(Off.Count / 2) * 1000.0; public double Most => Off.Count == 0 ? 0.0 : Off.OrderBy(x => x).ElementAt(Off.Count * 95 / 100) * 1000.0; }

            /// <summary>By name: only while it's on its way (0.4 m/s and more over five pictures).</summary>
            public Dictionary<string, Sum> Sums()
            {
                var by = new Dictionary<string, Sum>();
                foreach (var r in _rows.Values)
                {
                    if (!by.TryGetValue(r.Name, out var s))
                        by[r.Name] = s = new Sum();
                    for (int i = 3; i < r.At.Count - 3; i++)
                    {
                        var (t0, a) = r.At[i - 1];
                        var (t1, b) = r.At[i];
                        var (t2, c) = r.At[i + 1];
                        double v = (r.At[i + 2].P - r.At[i - 3].P).magnitude / Math.Max(1e-6, r.At[i + 2].T - r.At[i - 3].T);
                        s.N++;
                        if (v < 0.4 || v > 80.0 || t2 - t0 > 0.05)
                            continue;
                        s.Moves++;
                        if ((b - a).magnitude < v * (t1 - t0) * 0.1)
                            s.Still++;
                        s.Off.Add((b - Vector3.Lerp(a, c, (float)((t1 - t0) / (t2 - t0)))).magnitude);
                    }
                }
                return by;
            }
        }

        static void Take(KartItemsView view, KartRaceMode m, Log log, double now, Dictionary<int, Transform> spots)
        {
            foreach (Transform c in view.Root)
                if (KartRace.ThingTable.ContainsKey(c.name) || c.name == "falling")
                    log.Add(c, c.name == "zombie" && m.SeenThings.Values.Any(t => t.Kind == "zombie" && t.Target != 0 && m.KartOf(t.Target) is { } k && (KartLook.Drawn(k).position - c.position).magnitude < 3.2f) ? "zombie on a kart" : c.name, now);
            foreach (Transform c in view.Root)
                if (c.name == "loose" && c.Find("turn") is { } hop)
                    log.Add(hop, "dropped weapon", now);
            foreach (var kv in view.Karts)
                if (kv.Value.Root.Find("tank") is { } tank)
                    log.Add(tank, "tank", now);
            foreach (var kv in spots)
            {
                log.Add(kv.Value, "(the kart)", now);
                void Rel(string kind, Vector3 from)
                {
                    foreach (var t in m.SeenThings.Values)
                        if (t.Kind == kind && t.Target == kv.Key && log.Settled(t, now) && view.Things.DrawnAt(t.Id) is { } l)
                        {
                            if (!log.Loose.TryGetValue(kind, out var w))
                                log.Loose[kind] = w = new List<float>();
                            w.Add(Vector3.Distance(kv.Value.TransformPoint(from), l.position));
                        }
                }
                Rel("sticky", Vector3.zero);
            }
        }

        static Transform Spot(VehicleBody k)
        {
            var s = new GameObject("spot").transform;
            s.SetParent(k.transform, false);
            s.localPosition = new Vector3(0f, 1.55f, -0.2f);   // (where a sticky sits)
            return s;
        }

        /// <summary>One of everything that moves, over and over.</summary>
        static void Stage(KartRace R, int tick, KartRacer[] who)
        {
            void Hold(string kind, KartRacer on, Action<KartThing>? also = null)
            {
                var t = R.Things.Find(x => x.Kind == kind && x.Target == on.Pid && (kind != "zombie" || x.Since >= 0.0));
                if (t == null)
                    t = R.Put(kind, null, on.Kart!.Position, x => { x.Target = on.Pid; x.Life = 999.0; x.From = on.Kart!.Position + Vec3.UnitY; also?.Invoke(x); });
                else if (kind == "zombie")
                    t.Since = t.Age;   // (it doesn't let go)
            }
            R.RaceT = 40.0;
            foreach (var r in who)
            {
                if (r.Kart == null)
                    return;
                r.HazT = Math.Max(r.HazT, 0.5);   // (nothing hurts them: it's the drawing that's looked at)
                r.ClungT = 0.0;
            }
            Hold("sticky", who[0]);
            Hold("zombie", who[1 % who.Length]);
            Hold("ball", who[2 % who.Length]);
            if (who.Length > 3)
                who[3].TankT = 9.0;
            foreach (var kind in new[] { "police", "truck" })
                if (!R.Things.Exists(x => x.Kind == kind))
                    R.Put(kind, null, R.RoadAt(kind == "truck" ? 150.0 : 20.0, 1.0), x => { x.S = kind == "truck" ? 150.0 : 20.0; x.Wait = 1.0; x.Uses = 8; x.Since = -9.0; x.Life = 999.0; });
            if (!R.Things.Exists(x => x.Kind == "gunship"))
                R.Put("gunship", null, R.RoadAt(10.0, 0.0) + Vec3.UnitY * 20f, x => { x.Target = who[0].Pid; x.Uses = 3; x.Since = KartRace.ShipFlyIn; });
            if (tick % 80 != 5)
                return;
            double s = 60.0 + tick / 80 * 37.0 % 200.0;
            Vec3 at = R.RoadAt(s, -2.0), to = R.RoadAt(s + 14.0, 2.0), dir = Vec3.Normalize(R.RoadAt(s + 1.0, -2.0) - at);
            R.Put("rocket", null, at + Vec3.UnitY * 0.8f, x => x.Vel = dir * (float)KartRace.RocketV);
            R.Put("bottle", null, at + Vec3.UnitY, x => x.To = to);
            R.Put("missile", null, at + Vec3.UnitY, x => { x.Vel = dir * (float)KartRace.MissileV; x.Target = who[0].Pid; x.S = s + 6.0; });
            R.Put("strike", null, to);
            R.Put("loose", null, at, x => { x.Item = "rpg"; x.Life = 3.0; });
        }

        static void Say(string where, Log was, Log now)
        {
            var (a, b) = (was.Sums(), now.Sums());
            foreach (var n in b.Keys.OrderBy(x => x))
            {
                a.TryGetValue(n, out var w);
                Debug.Log(FormattableString.Invariant($"PCLAB items_sharp {where} {n}: still in {(w == null ? -1.0 : w.Share * 100.0):0} % of pictures -> {b[n].Share * 100.0:0} %; off its line {(w?.Mid ?? -1.0):0.0} mm (worst twentieth {(w?.Most ?? -1.0):0.0}) -> {b[n].Mid:0.0} ({b[n].Most:0.0}); {b[n].Moves} pictures"));
            }
            foreach (var kv in now.Loose)
                Debug.Log(FormattableString.Invariant($"PCLAB items_sharp {where} {kv.Key} on its kart: up to {(was.Loose.TryGetValue(kv.Key, out var w) ? w.Max() * 1000.0 : -1.0):0} mm off its place -> {kv.Value.Max() * 1000.0:0.0} mm"));
        }

        static readonly string[] All = { "rocket", "bottle", "missile", "sticky", "zombie on a kart", "ball", "police", "truck", "tank", "falling", "gunship", "dropped weapon" };

        static void Judge(string where, Log now, IEnumerable<string> kinds)
        {
            var b = now.Sums();
            foreach (var n in kinds)
            {
                Assert.IsTrue(b.ContainsKey(n) && b[n].Moves > 60, where + ": " + n + " was there to see");
                Assert.Less(b[n].Share, 0.05, where + ": " + n + " stands still on its way");
            }
            Assert.Less(now.Loose["sticky"].Max(), 0.07f, where + ": a sticky sits on the kart that's drawn");
        }

        static void Done()
        {
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
            KartRaceMode.Riot = false;
            KartRaceMode.ThingsBetween = true;
        }

        /// <summary>The host's screen, stepped by hand: 120 uneven pictures a second.</summary>
        [UnityTest]
        public IEnumerator TheHostSeesThemEvenly()
        {
            Log Run(bool on, out double rest)
            {
                KartRaceMode.LabOverride = "kart16";
                KartRaceMode.TrackArg = "court";
                KartRaceMode.CupState = null;
                KartRaceMode.Riot = true;
                KartRaceMode.ThingsBetween = on;
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 15 && m.Race!.State != "race"; i++)
                    srv.Session.Tick();
                var R = m.Race!;
                R.Hooks.Clear();
                R.HooksRev++;
                R.BotWants = (_, __) => (false, false);
                var view = m.ItemsView = new KartItemsView(m);
                double acc = 0.0, now = 0.0;
                srv.Session.TickClock = () => acc * 60.0;
                var rnd = new System.Random(5);
                var log = new Log();
                var who = m.Racers.Take(4).Select(r => r.R).ToArray();
                // one stands, with a bundle on it, and things lie about: none of it may stir
                var stands = m.Racers[5];
                stands.R.LabMv = System.Numerics.Vector2.Zero;
                stands.R.HazT = 9.0;
                var looks = m.Racers.Select(r => { var l = KartLook.On(r.Kart, m); l.enabled = false; r.Kart.GetComponent<KartLookBack>().enabled = false; return l; }).ToArray();
                var spots = who.ToDictionary(r => r.Pid, r => Spot(m.KartOf(r.Pid)!));
                var lie = new List<KartThing>();
                foreach (var (k, i) in new[] { "oil", "mine", "safe", "decoy", "loose" }.Select((k, i) => (k, i)))
                    lie.Add(R.Put(k, null, R.RoadAt(300.0 + i * 8.0, 4.4), t => { t.Item = k == "loose" ? "rpg" : ""; t.Life = 999.0; }));
                var lay = new Dictionary<int, Vector3>();
                rest = 0.0;
                int tick = 0;
                for (int f = 0; now < 9.0; f++)
                {
                    double dt = 1.0 / 120.0 * (0.85 + 0.3 * rnd.NextDouble());
                    now += dt;
                    foreach (var l in looks)
                        l.Undo();
                    for (acc += dt; acc >= 1.0 / 60.0; acc -= 1.0 / 60.0)
                    {
                        Stage(R, tick++, who);
                        stands.R.HazT = 9.0;
                        srv.Session.Tick();
                    }
                    m.ClientFrame(dt);
                    foreach (var l in looks)
                        l.Draw((float)dt);
                    if (now > 1.0)
                        Take(view, m, log, now, spots);
                    if (now > 3.0)
                        foreach (var t in lie)
                            if (!t.Gone && view.Things.DrawnAt(t.Id) is { } d)
                            {
                                if (lay.TryGetValue(t.Id, out var p))
                                    rest = Math.Max(rest, Vector3.Distance(p, d.position));
                                lay[t.Id] = d.position;
                            }
                }
                Assert.GreaterOrEqual(lay.Count, 4, "things lie about");
                return log;
            }
            try
            {
                var was = Run(false, out _);
                yield return null;
                var now = Run(true, out double stir);
                Say("host", was, now);
                Debug.Log(FormattableString.Invariant($"PCLAB items_sharp host: what lies still stirs {stir * 1000.0:0.000} mm at most"));
                Assert.Greater(was.Sums()["bottle"].Share, 0.3, "(the fault)");
                Assert.Greater(was.Loose["sticky"].Max(), 0.1f, "(the fault)");
                Judge("host", now, All);
                Assert.AreEqual(0.0, stir, "what lies still isn't touched");
            }
            finally { Done(); }
        }

        /// <summary>Round the course, foot down.</summary>
        static InputFrame Drive(KartRaceMode c, KartRace R)
        {
            if (c.Own == null || !c.Own.Valid)
                return default;
            var d = R.RoadAt(R.T.LapOf(new System.Numerics.Vector2(c.Own.Position.X, c.Own.Position.Z)) + 11.0, 0.0) - c.Own.Position;
            var f = -Vec3.Transform(Vec3.UnitZ, c.Own.Rotation);
            double a = Math.Atan2(f.X * d.Z - f.Z * d.X, f.X * d.X + f.Z * d.Z);   // (+ = to the right)
            return InputFrame.Of(new System.Numerics.Vector2((float)Math.Clamp(a * 2.2, -1.0, 1.0), 0f), Buttons.Grab);
        }

        /// <summary>After everything else has moved this picture.</summary>
        [DefaultExecutionOrder(30000)]
        sealed class Eye : MonoBehaviour
        {
            public Action? Look;
            void LateUpdate() => Look?.Invoke();
        }

        /// <summary>A joined player's screen, on a connection with 60 ms of delay: real pictures, about 120 a second.</summary>
        [UnityTest]
        public IEnumerator AJoinedPlayerSeesThemEvenly()
        {
            int fps = Application.targetFrameRate, sync = QualitySettings.vSyncCount;
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.Riot = true;
            var kids = new List<SessionPeer>();
            var eye = new GameObject("eye").AddComponent<Eye>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                var one = DeadlineLabTests.Join(LabPort.At(1), "First", kids, LabPort.At(1));
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Second", kids, LabPort.At(1));
                yield return NetHandshakeTests.Until(() => m.Race != null && m.Race.State == "race" && m.Racers.Count == 2 && cl.Session.Mode is KartRaceMode x && x.T != null && x.Own != null, 60, "they race");
                var R = m.Race!;
                var c = (KartRaceMode)cl.Session.Mode!;
                R.Hooks.Clear();
                R.HooksRev++;
                foreach (var kid in new[] { one, cl })
                    kid.Session.LocalBot = (me, t) => Drive((KartRaceMode)kid.Session.Mode!, R);
                Application.targetFrameRate = 120;
                QualitySettings.vSyncCount = 0;
                cl.Session.TickClock = () => cl.Node.TickPercent;   // (as AppEntry has it)
                var view = c.ItemsView = new KartItemsView(c);
                // (the other's kart carries the sticky, mine the ball; a zombie on each in turn)
                var other = m.Racers.First(r => r.R.Pid != cl.Net.MyId).R;
                var mine = m.Racers.First(r => r.R.Pid == cl.Net.MyId).R;
                yield return NetHandshakeTests.Until(() => c.KartOf(other.Pid) != null && c.KartOf(mine.Pid) != null, 10, "both karts are there");
                var spots = new Dictionary<int, Transform>();
                foreach (var r in new[] { other, mine })
                {
                    var k = c.KartOf(r.Pid)!;
                    if (!k.TryGetComponent<KartLook>(out _))
                        KartLook.On(k, c);
                    spots[r.Pid] = Spot(k);
                }
                int tick = 0;
                srv.Session.PreTick += () => Stage(R, tick++, tick / 300 % 2 == 0 ? new[] { other, other, mine } : new[] { other, mine, mine });
                var logs = new Dictionary<bool, Log>();
                foreach (bool on in new[] { false, true })
                {
                    KartRaceMode.ThingsBetween = on;
                    for (int i = 0; i < 60; i++)
                        yield return null;
                    var log = logs[on] = new Log();
                    double now = 0.0;
                    eye.Look = () =>
                    {
                        now += Time.deltaTime;
                        Take(view, c, log, now, spots);
                    };
                    int n = Time.frameCount;
                    while (now < 9.0)
                        yield return null;
                    eye.Look = null;
                    Debug.Log("PCLAB items_sharp joined: " + ((Time.frameCount - n) / 9.0).ToString("0") + " pictures a second");
                }
                Say("joined", logs[false], logs[true]);
                Judge("joined", logs[true], All.Where(k => k != "tank"));
            }
            finally
            {
                UnityEngine.Object.Destroy(eye.gameObject);
                foreach (var k in kids)
                    k.Dispose();
                Application.targetFrameRate = fps;
                QualitySettings.vSyncCount = sync;
                Done();
            }
        }
    }
}
