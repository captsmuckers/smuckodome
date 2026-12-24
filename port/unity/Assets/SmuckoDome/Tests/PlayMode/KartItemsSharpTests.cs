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
using SmuckoDome.Game.World;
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
                    log.Add(c, c.name, now);
            foreach (Transform c in view.Root)
                if (c.name == "loose" && c.Find("turn") is { } hop)
                    log.Add(hop, "dropped weapon", now);
            foreach (var kv in view.Karts)
                if (kv.Value.Root.Find("tank") is { } tank)
                    log.Add(tank, "tank", now);
            // (the iron itself, and the chain's first link)
            foreach (Transform b in view.Root)
                if (b.name == "ball")
                {
                    log.Add(b.Find("iron ball"), "iron ball", now);
                    log.Add(b.Find("chain link"), "chain", now);
                }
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
                var t = R.Things.Find(x => x.Kind == kind && x.Target == on.Pid);
                if (t == null)
                    t = R.Put(kind, null, on.Kart!.Position, x => { x.Target = on.Pid; x.Life = 999.0; x.From = on.Kart!.Position + Vec3.UnitY; also?.Invoke(x); });
            }
            R.RaceT = 40.0;
            foreach (var r in who)
            {
                if (r.Kart == null)
                    return;
                r.HazT = Math.Max(r.HazT, 0.5);   // (nothing hurts them: it's the drawing that's looked at)
            }
            Hold("sticky", who[0]);
            Hold("ball", who[2 % who.Length]);
            if (who.Length > 3)
                who[3].TankT = 9.0;
            if (!R.Things.Exists(x => x.Kind == "police"))
                R.Put("police", null, R.RoadAt(20.0, 1.0), x => { x.S = 20.0; x.Wait = 1.0; x.Life = 999.0; });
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

        static readonly string[] All = { "rocket", "bottle", "missile", "sticky", "ball", "iron ball", "chain", "police", "tank", "falling", "gunship", "dropped weapon" };

        static void Judge(string where, Log now, IEnumerable<string> kinds)
        {
            var b = now.Sums();
            foreach (var n in kinds)
            {
                Assert.IsTrue(b.ContainsKey(n) && b[n].Moves > 60, where + ": " + n + " was there to see");
                Assert.Less(b[n].Share, 0.05, where + ": " + n + " stands still on its way");
            }
            Assert.Less(now.Loose["sticky"].Max(), 0.002f, where + ": a sticky sits on the kart that's drawn");
        }

        static void Done()
        {
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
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
                    view.Late();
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

        /// <summary>The PC, in a film: a kart blew up just ahead of a fast one, and its driver and then the camera went through the growing explosion, one picture all yellow; a
        /// tank's own cloud nearly did the same. A blast right ahead at top speed (the packs' and ours), and every weapon in the race used by the kart the camera's
        /// behind, ahead and behind, till it's over: nothing of any cloud or flash near the camera, nor over more than a third of the picture.</summary>
        [UnityTest]
        public IEnumerator TheDriverCanAlwaysSee()
        {
            (double Near, double Most, string Worst, double Slow) Run(bool clear, List<string> say)
            {
                KartRaceMode.LabOverride = "kart16";
                KartRaceMode.TrackArg = "court";
                KartRaceMode.CupState = null;
                NearFade.On = clear;
                GameObject? rigGo = null;
                try
                {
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
                    var rig = SmuckoDome.Game.Camera.CameraRig.Create(srv.Session, null);
                    rigGo = rig.gameObject;
                    rig.enabled = false;
                    srv.Session.RigImpl = rig;
                    rig.ResetFor(m);
                    rig.Cam.aspect = 16f / 9f;
                    var me = m.ByPid[1];
                    var look = KartLook.On(me.Kart, m);
                    look.enabled = false;
                    me.Kart.GetComponent<KartLookBack>().enabled = false;
                    double nearest = 99.0, most = 0.0, slow = 99.0;
                    string worst = "";
                    int unused = 0, seen = 0;
                    void Pass(string what, double secs, Action<int>? each = null)
                    {
                        double near = 99.0, part = 0.0;
                        for (int f = 0; f < secs * 60; f++)
                        {
                            look.Undo();
                            each?.Invoke(f);
                            R.RaceT = Math.Max(R.RaceT, 60.0);
                            srv.Session.Tick();
                            look.Seat();
                            m.ClientFrame(1.0 / 60.0);
                            rig.Frame(1.0 / 60.0, false);
                            look.Draw(1f / 60f);
                            view.Late();
                            if (what == "")
                                continue;
                            slow = Math.Min(slow, f < 20 ? me.Kart.Velocity.Length() : 99.0);
                            // how much of the picture: 32 x 18 spots of it
                            var over = new bool[32 * 18];
                            var clouds = view.Clouds().ToList();
                            foreach (var fx in UnityEngine.Object.FindObjectsByType<NearFade>(FindObjectsSortMode.None))   // (the packs' effects, a picture on)
                            {
                                fx.GetComponentInChildren<ParticleSystem>().Simulate(1f / 60f, true, false, false);
                                if (NearFade.On)
                                    fx.Step(rig.Cam.transform.position);
                                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
                                {
                                    var bits = new ParticleSystem.Particle[ps.particleCount];
                                    ps.GetParticles(bits);
                                    foreach (var b in bits)
                                        clouds.Add((ps.main.simulationSpace == ParticleSystemSimulationSpace.Local ? ps.transform.TransformPoint(b.position) : b.position,
                                            b.GetCurrentSize(ps) * ps.transform.lossyScale.x * 0.4f, b.GetCurrentColor(ps).a / 255f, false));
                                    seen += bits.Length;
                                }
                            }
                            foreach (var (at, r, much, flat) in clouds)
                            {
                                var v = rig.Cam.WorldToViewportPoint(at);
                                float d = Vector3.Distance(at, rig.Cam.transform.position);
                                if (much < 0.12f || flat || r < 0.03f)
                                    continue;
                                if (d < r + 0.3f)   // (in it)
                                    Array.Fill(over, true);
                                if (v.z < 0.1f)
                                    continue;
                                near = Math.Min(near, d);
                                float h = r / (v.z * Mathf.Tan(rig.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 0.5f;   // (of the picture's height)
                                for (int i = 0; i < over.Length; i++)
                                {
                                    float x = (i % 32 + 0.5f) / 32f - v.x, y = (i / 32 + 0.5f) / 18f - v.y;
                                    if (x * x * (16f / 9f) * (16f / 9f) + y * y < h * h)
                                        over[i] = true;
                                }
                            }
                            part = Math.Max(part, over.Count(x => x) / (double)over.Length);
                        }
                        if (what == "")
                            return;
                        say.Add(FormattableString.Invariant($"{what} {near:0.0} m {part * 100.0:0} %"));
                        nearest = Math.Min(nearest, near);
                        if (part > most)
                            (most, worst) = (part, what);
                    }
                    void Clean()
                    {
                        KartRace.Disarm(me.R);
                        me.R.GapT = me.R.TankT = me.R.ShieldT = me.R.JetT = me.R.SpinT = me.R.SlickT = 0.0;
                        me.R.HazT = 0.0;
                        foreach (var t in R.Things.ToArray())
                            R.Remove(t, "fade");
                    }
                    R.Laps = 99;   // (it doesn't get home first)
                    Pass("", 5.0);
                    double blast = 0.0;
                    foreach (double ahead in new[] { 4.0, 7.0, 10.0, 14.0, 20.0 })
                    {
                        Clean();
                        Pass("", 0.8);
                        var way = -Vec3.Transform(Vec3.UnitZ, me.Kart.Rotation);
                        // (as FxTable plays a kart race's "boom", which doesn't where nothing is drawn)
                        var row = FxTable.Row("boom", "kart")!.Value;
                        if (Resources.Load<GameObject>("Models/fx/" + row.Fx) is { } prefab)
                        {
                            var go = UnityEngine.Object.Instantiate(prefab, (me.Kart.Position + way * (float)ahead + Vec3.UnitY * 0.4f).ToUnity(), Quaternion.identity);
                            go.transform.localScale = prefab.transform.localScale * (1.2f * row.Scale);
                            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
                            {
                                var main = ps.main;
                                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                            }
                            go.AddComponent<NearFade>();
                        }
                        most = 0.0;
                        Pass("boom " + ahead + " m ahead", 1.2, _ => me.Kart.Velocity = Vec3.Normalize(-Vec3.Transform(Vec3.UnitZ, me.Kart.Rotation)) * 28f);   // (with a boost on)
                        blast = Math.Max(blast, most);
                        foreach (var fx in UnityEngine.Object.FindObjectsByType<NearFade>(FindObjectsSortMode.None))
                            UnityEngine.Object.DestroyImmediate(fx.gameObject);
                    }
                    most = blast;
                    if (Resources.Load<GameObject>("Models/fx/" + FxTable.Row("boom", "kart")!.Value.Fx) != null)
                        Assert.Greater(seen, 100, "(the explosion's there)");
                    if (!clear && seen > 0)
                        Assert.Greater(blast, 0.33, "(the fault: " + string.Join("; ", say) + ")");
                    foreach (var id in KartRace.InTheRace.Where(x => x != KartRace.Phone))
                        foreach (bool back in new[] { false, true })
                        {
                            Clean();
                            Pass("", 1.2);
                            Assert.IsTrue(R.Give(me.R, id), id);
                            bool used = R.UseFront(me.R, back);
                            Pass(id + (back ? " back" : ""), 2.4, f =>
                            {
                                if (id == "tank" && f == 60) { me.R.GapT = 0.0; R.UseFront(me.R, back); }   // (a shell)
                                if (id == "tank" && f == 100) me.R.TankT = 0.01;   // (a kart again)
                                if (id == "shield" && f == 60) R.Hit(me.R, 1.0, null, "test");   // (it takes one)
                            });
                            if (!used)
                                say.Add("(" + id + ": not used)");
                            unused += used ? 0 : 1;
                        }
                    Assert.LessOrEqual(unused, 4, "nearly all of them went off: " + string.Join("; ", say));
                    return (nearest, most, worst, slow);
                }
                finally
                {
                    if (rigGo != null)
                        UnityEngine.Object.Destroy(rigGo);
                    NearFade.On = true;
                    Done();
                }
            }
            List<string> a = new List<string>(), b = new List<string>();
            var was = Run(false, a);
            yield return null;
            var now = Run(true, b);
            Debug.Log("PCLAB items_sharp driver before: " + string.Join("; ", a));
            Debug.Log("PCLAB items_sharp driver now: " + string.Join("; ", b));
            Debug.Log(FormattableString.Invariant($"PCLAB items_sharp driver: nearest {was.Near:0.0} -> {now.Near:0.0} m, most of the picture {was.Most * 100.0:0} % ({was.Worst}) -> {now.Most * 100.0:0} % ({now.Worst}); at {now.Slow:0} m/s or more"));
            Assert.Greater(was.Most, 0.9, "(the fault: all of it)");
            Assert.Greater(now.Slow, 14.0, "it was driving");
            Assert.Greater(now.Near, 2.8, "nothing right in front of the lens");
            Assert.Less(now.Most, 0.33, "and the road stays in sight: " + now.Worst);
        }

        /// <summary>The PC, in Neon City: big flat yellow pieces in front of the driver, one over a third of the picture. They're the coins of the track's jackpot, that fly over the
        /// road where the karts come out of the casino. A camera at a kart's speed and height through them, in every lane, at every moment.</summary>
        [Test]
        public void TheDriverSeesPastTheCoins()
        {
            var track = KartTracks.Make("neon")!;
            var h = track.Hazards.Find(x => x.Id == "jackpot")!;
            var pile = SmuckoDome.Modes.Kart.Tracks.NeonView.PileAt(h);
            (double Near, double Most) Run(bool on)
            {
                NearFade.On = on;
                double near = 99.0, most = 0.0;
                for (float lane = -5f; lane <= 5f; lane += 1f)
                    for (int start = 0; start < 30; start++)
                        for (float z = -14f; z < 8f; z += 0.4f)   // (24 m/s, 60 pictures a second)
                        {
                            float now = start * 0.11f + (z + 14f) / 24f, part = 0f;
                            var eye = new Vector3(lane, 1.9f, z);
                            for (int k = 1; k <= SmuckoDome.Modes.Kart.Tracks.NeonView.Coins; k++)
                            {
                                var at = SmuckoDome.Modes.Kart.Tracks.NeonView.CoinAt(h, k, now);
                                float d = Vector3.Distance(at, eye), r = KartWeaponArt.CoinR * SmuckoDome.Modes.Kart.Tracks.NeonView.CoinSize(d);
                                if (at.z - eye.z < 0.1f || r < 0.02f || Mathf.Abs(at.x - eye.x) > (at.z - eye.z) * 1.1f)
                                    continue;
                                near = Math.Min(near, d);
                                float high = r / ((at.z - eye.z) * 0.62f) * 0.5f;   // (of the picture's height, a view of 64 degrees)
                                part += Mathf.Min(1f, Mathf.PI * high * high * 9f / 16f);
                            }
                            most = Math.Max(most, part);
                        }
                NearFade.On = true;
                return (near, most);
            }
            var was = Run(false);
            var now2 = Run(true);
            Debug.Log(FormattableString.Invariant($"PCLAB items_sharp coins: nearest {was.Near:0.0} -> {now2.Near:0.0} m, most of the picture {was.Most * 100.0:0} -> {now2.Most * 100.0:0} %; the pile at {pile.position}"));
            Assert.Greater(was.Most, 0.33, "(the fault)");
            Assert.Greater(now2.Near, 2.8);
            Assert.Less(now2.Most, 0.125);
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
                // (the other's kart carries the sticky, mine the ball)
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
                srv.Session.PreTick += () => Stage(R, tick++, new[] { other, other, mine });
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
