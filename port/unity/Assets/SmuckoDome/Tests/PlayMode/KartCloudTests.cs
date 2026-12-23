using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.Kart.Tracks;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// What a track itself puts in front of a driver (2026-12-23, after the coins of Neon City and the explosions): the real view of every track is built and run without
    /// a picture, a camera goes round the driving line at a kart's speed in several lanes and at several moments of the race, and everything on it that moves is
    /// measured: how near the lens, how much of the picture.
    /// </summary>
    public class KartCloudTests
    {
        sealed class Row { public double Near = 99.0, Most, Secs, S, T; public bool Puff; public int Frames; }

        static readonly int BaseId = Shader.PropertyToID("_BaseColor");

        static Dictionary<string, Row> Measure(string track, int laps, double from = 0.0, double to = 1.0)
        {
            KartRaceMode.LabOverride = "kart_track_" + track;
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var rows = new Dictionary<string, Row>();
            GameObject? camGo = null;
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            var m = (KartRaceMode)srv.Session.Mode!;
            var root = new HashSet<Transform>();
            foreach (Transform c in m.transform)
                root.Add(c);
            try
            {
                Build.Forced = TrackView.AtOnce = true;
                var T = KartTracks.Make(track)!;
                T.ApplyRows(m.BoxSeed);
                var view = TrackView.Make(track)!;
                view.Attach(m, T);
                view.Build_();
                foreach (var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(p);   // (without a graphics card the editor falls over them in the next frame)
                camGo = new GameObject("eye") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 66f;
                cam.aspect = 16f / 9f;
                var all = m.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>() is { } f && f.sharedMesh != null).ToArray();
                // what moves, turns up or grows: looked for at a few moments of the race
                var was = new (Vector3 P, Vector3 S, bool On)[all.Length];
                var moves = new HashSet<int>();
                for (int k = 0; k < 40; k++)
                {
                    double t = 20.0 + k * 1.37;
                    camGo.transform.position = (T.S3(T.AtLap(T.LapLen * (k % 40) / 40.0)) + System.Numerics.Vector3.UnitY * 2f).ToUnity();
                    SoftPuff.LookAgain();
                    view.Frame(t, 1.0 / 30.0);
                    for (int i = 0; i < all.Length; i++)
                    {
                        var now = (all[i].transform.position, all[i].transform.lossyScale, all[i].enabled && all[i].gameObject.activeInHierarchy);
                        if (k > 0 && ((now.position - was[i].P).sqrMagnitude > 1e-4f || (now.lossyScale - was[i].S).sqrMagnitude > 1e-4f || now.Item3 != was[i].On))
                            moves.Add(i);
                        was[i] = now;
                    }
                }
                var mpb = new MaterialPropertyBlock();
                var part = new Dictionary<string, double>();
                var spots = new Dictionary<string, bool[]>();   // (puffs lie over each other: 32 x 18 spots of the picture, hidden or not)
                for (int lap = 0; lap < laps; lap++)
                {
                    double lane = new[] { 0.0, -3.5, 3.5, -1.8, 1.8, 5.0, -5.0, 0.0 }[lap % 8], t = 20.0 + lap * 9.7;
                    for (double s = T.LapLen * from; s < T.LapLen * to; s += 24.0 / 30.0, t += 1.0 / 30.0)
                    {
                        Vec2 At(double q)
                        {
                            var a = T.AtLap(q % T.LapLen);
                            var b = T.AtLap((q + 0.5) % T.LapLen);
                            var d = Vec2.Normalize(b - a);
                            return a + new Vec2(-d.Y, d.X) * (float)lane;
                        }
                        Vec2 at = At(s), ahead = At(s + 7.0);
                        var eye = (T.S3(at) + System.Numerics.Vector3.UnitY * 2.1f).ToUnity();
                        camGo.transform.SetPositionAndRotation(eye, Quaternion.LookRotation((T.S3(ahead) + System.Numerics.Vector3.UnitY * 0.9f).ToUnity() - eye));
                        SoftPuff.LookAgain();
                        view.Frame(t, 1.0 / 30.0);
                        part.Clear();
                        spots.Clear();
                        foreach (int i in moves)
                        {
                            var r = all[i];
                            if (!r.enabled || !r.gameObject.activeInHierarchy || (r.transform.position - eye).sqrMagnitude > 60f * 60f)
                                continue;
                            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                            bool puff = mesh == SoftPuff.Quad;
                            string name = r.sharedMaterial != null && puff ? r.sharedMaterial.name + " (" + Name(r.transform, m.transform) + ")" : Name(r.transform, m.transform);
                            double area, near;
                            var ls = r.transform.lossyScale;
                            if (puff)
                            {
                                r.GetPropertyBlock(mpb);
                                float a = mpb.isEmpty ? r.sharedMaterial!.HasProperty(BaseId) ? r.sharedMaterial.GetColor(BaseId).a : 1f : mpb.GetColor(BaseId).a;
                                if (a < 0.12f)
                                    continue;
                                var v = cam.WorldToViewportPoint(r.transform.position);
                                near = Vector3.Distance(r.transform.position, eye);
                                if (v.z < 0.1f || near > 14f)
                                    continue;
                                float h = 1f / (v.z * 2f * Mathf.Tan(33f * Mathf.Deg2Rad)), hy = Mathf.Abs(ls.y) * 0.8f * h, hx = Mathf.Abs(ls.x) * 0.8f * h * 9f / 16f;
                                area = Clip(v.x - hx, v.x + hx) * Clip(v.y - hy, v.y + hy) * 0.785;
                                if (Mathf.Abs(Vector3.Dot(r.transform.forward, (r.transform.position - eye).normalized)) < 0.35f)
                                    continue;   // (light lying on a floor, seen flat)
                                if (Mathf.Abs(ls.x) < 0.03f)
                                    continue;
                                if (!spots.TryGetValue(name, out var over))
                                    spots[name] = over = new bool[32 * 18];
                                int before = over.Count(x => x);
                                float cs = Mathf.Cos(r.transform.eulerAngles.z * Mathf.Deg2Rad), sn = Mathf.Sin(r.transform.eulerAngles.z * Mathf.Deg2Rad);
                                for (int c = 0; c < over.Length; c++)
                                {
                                    float x = (c % 32 + 0.5f) / 32f - v.x, y = (c / 32 + 0.5f) / 18f - v.y;
                                    float px = x * 16f / 9f, qx = (px * cs + y * sn) / (Mathf.Abs(ls.x) * 0.8f * h), qy = (y * cs - px * sn) / (Mathf.Abs(ls.y) * 0.8f * h);
                                    over[c] |= qx * qx + qy * qy < 1f;
                                }
                                area = Math.Max(area > 0.002 ? 0.0021 : 0.0, (over.Count(x => x) - before) / (double)over.Length);
                            }
                            else
                            {
                                var b = r.bounds;
                                near = Mathf.Sqrt(b.SqrDistance(eye));
                                if (near > 8f || near < 0.05f)   // (the lens in it: that's its inside, not drawn)
                                    continue;
                                float x0 = 9f, x1 = -9f, y0 = 9f, y1 = -9f;
                                for (int c = 0; c < 8; c++)
                                {
                                    var v = cam.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)));
                                    if (v.z < 0.2f)
                                        continue;
                                    (x0, x1, y0, y1) = (Mathf.Min(x0, v.x), Mathf.Max(x1, v.x), Mathf.Min(y0, v.y), Mathf.Max(y1, v.y));
                                }
                                area = x1 < x0 ? 0.0 : Clip(x0, x1) * Clip(y0, y1) * 0.6;
                            }
                            if (area < 0.002)
                                continue;
                            if (!rows.TryGetValue(name, out var row))
                                rows[name] = row = new Row { Puff = puff };
                            row.Near = Math.Min(row.Near, near);
                            part[name] = (part.TryGetValue(name, out double p) ? p : 0.0) + area;
                        }
                        foreach (var kv in part)
                        {
                            var row = rows[kv.Key];
                            row.Frames++;
                            if (kv.Value > 0.125)
                                row.Secs += 1.0 / 30.0;
                            if (kv.Value > row.Most)
                                (row.Most, row.S, row.T) = (kv.Value, s, t);
                        }
                    }
                }
                foreach (var kv in rows)
                    kv.Value.Secs /= laps;
                view.Gone();
                return rows;
            }
            finally
            {
                Build.Forced = TrackView.AtOnce = false;
                if (camGo != null)
                    UnityEngine.Object.DestroyImmediate(camGo);
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
                KartRaceMode.CupState = null;
            }
        }

        /// <summary>Drifts, boosts, landings and dust, of the kart the camera's behind and of the fifteen round it: a race of sixteen, driven by the CPUs, the camera behind one in
        /// the thick of it.</summary>
        [UnityTest]
        public IEnumerator NothingOfADriftInTheLens()
        {
            (double Near, double Most, double Secs, int Puffs) Run()
            {
                KartRaceMode.LabOverride = "kart16";
                KartRaceMode.TrackArg = "court";
                KartRaceMode.CupState = null;
                GameObject? rigGo = null;
                try
                {
                    using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    srv.Session.ServerLoadMode("kart");
                    var m = (KartRaceMode)srv.Session.Mode!;
                    for (int i = 0; i < 60 * 15 && m.Race!.State != "race"; i++)
                        srv.Session.Tick();
                    m.Race!.Hooks.Clear();
                    m.Race.HooksRev++;
                    var rig = SmuckoDome.Game.Camera.CameraRig.Create(srv.Session, null);
                    rigGo = rig.gameObject;
                    rig.enabled = false;
                    srv.Session.RigImpl = rig;
                    rig.ResetFor(m);
                    rig.Cam.aspect = 16f / 9f;
                    var fx = new List<(KartRaceMode.Racer R, KartLook L, KartFx F)>();
                    foreach (var r in m.Racers)
                    {
                        var l = KartLook.On(r.Kart, m);
                        l.enabled = false;
                        r.Kart.GetComponent<KartLookBack>().enabled = false;
                        fx.Add((r, l, new KartFx(m.transform, r.Kart)));
                    }
                    var made = m.GetComponentsInChildren<ParticleSystem>().Where(p => p.transform.parent != null && p.transform.parent.name == "kart fx").ToArray();
                    double near = 99.0, most = 0.0, secs = 0.0;
                    int seen = 0;
                    var buf = new ParticleSystem.Particle[400];
                    for (int f = 0; f < 60 * 60; f++)
                    {
                        foreach (var x in fx)
                            x.L.Undo();
                        srv.Session.Tick();
                        foreach (var x in fx)
                            x.L.Seat();
                        rig.Frame(1.0 / 60.0, false);
                        var over = new bool[32 * 18];
                        foreach (var (r, l, k) in fx)
                        {
                            l.Draw(1f / 60f);
                            k.Frame(1f / 60f, r.Kart.NetFlags, m.Tune, false, l, r.R.Pid == 1);
                        }
                        {
                            foreach (var ps in made)
                            {
                                ps.Simulate(1f / 60f, false, false, false);
                                int n = ps.GetParticles(buf);
                                for (int i = 0; i < n; i++)
                                {
                                    float r = buf[i].GetCurrentSize(ps) * 0.4f, d = Vector3.Distance(buf[i].position, rig.Cam.transform.position);
                                    var v = rig.Cam.WorldToViewportPoint(buf[i].position);
                                    if (v.z < 0.1f || r < 0.02f || buf[i].GetCurrentColor(ps).a < 20 || v.x < -0.2f || v.x > 1.2f || v.y < -0.2f || v.y > 1.2f)
                                        continue;
                                    seen++;
                                    near = Math.Min(near, d);
                                    float h = r / (v.z * 2f * Mathf.Tan(rig.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
                                    for (int c = 0; c < over.Length; c++)
                                    {
                                        float x = ((c % 32 + 0.5f) / 32f - v.x) * 16f / 9f, y = (c / 32 + 0.5f) / 18f - v.y;
                                        over[c] |= x * x + y * y < h * h;
                                    }
                                }
                            }
                        }
                        double part = over.Count(x => x) / (double)over.Length;
                        most = Math.Max(most, part);
                        secs += part > 0.125 ? 1.0 / 60.0 : 0.0;
                    }
                    foreach (var x in fx)
                        x.F.Dispose();
                    return (near, most, secs, seen);
                }
                finally
                {
                    if (rigGo != null)
                        UnityEngine.Object.DestroyImmediate(rigGo);
                    KartRaceMode.LabOverride = "";
                    KartRaceMode.TrackArg = "";
                    KartRaceMode.CupState = null;
                }
            }
            yield return null;
            var now = Run();
            Debug.Log(FormattableString.Invariant($"PCLAB clouds drift: a minute in a race of 16: nearest {now.Near:0.0} m, at most {now.Most * 100.0:0} % of the picture; {now.Puffs} puffs seen"));
            Assert.Greater(now.Puffs, 1000);
            Assert.Less(now.Most, 0.125, "thin and low as they are, they need no more");
        }

        /// <summary>The owner's rule for every game: nobody shakes. Everything on a track that turns, watched for 40 seconds late in a race with sixteen karts going by: how
        /// often it turns back the other way in a second, by more than 2 degrees each time. (A wing may.)</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator NobodyShakes([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "space", "neon", "beach")] string track)
        {
            Time.captureDeltaTime = 1f / 60f;   // (all of it happens in one frame of Unity's: this long)
            yield return null;
            yield return null;
            bool off = Environment.GetEnvironmentVariable("LENS_OFF") == "1";   // (as it was, to compare)
            KartRaceMode.LabOverride = "kart16";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            GameObject? camGo = null;
            var bad = new List<string>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 15 && m.Race!.State != "race"; i++)
                    srv.Session.Tick();
                Build.Forced = TrackView.AtOnce = true;
                TrackView.Steady = !off;
                var old = new HashSet<Transform>(m.GetComponentsInChildren<Transform>(true));
                var T = KartTracks.Make(track)!;
                T.ApplyRows(m.BoxSeed);
                var view = TrackView.Make(track)!;
                view.Attach(m, T);
                view.Build_();
                foreach (var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(p);
                Build.Forced = false;
                camGo = new GameObject("eye") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                var all = m.GetComponentsInChildren<Transform>(true).Where(t => !old.Contains(t)).ToArray();
                var was = new Quaternion[all.Length];
                var dir = new Vector3[all.Length];
                var sum = new float[all.Length];
                var turns = new Dictionary<int, List<int>>();
                double t0 = 170.0;
                for (int f = 0; f < 60 * 40; f++)
                {
                    srv.Session.Tick();
                    var k = m.Racers[0].Kart.transform;
                    camGo.transform.SetPositionAndRotation(k.position - k.forward * 4.6f + Vector3.up * 1.7f, k.rotation);
                    SoftPuff.LookAgain();
                    Build.Forced = true;   // (only for the view: it isn't moved where nothing draws)
                    view.Frame(t0 + f / 60.0, 1.0 / 60.0);
                    Build.Forced = false;
                    for (int i = 0; i < all.Length; i++)
                    {
                        var q = all[i].localRotation;
                        if (f == 0)
                            was[i] = q;
                        else if (q != was[i])   // (== lets a sixth of a degree pass: it's measured from where it last was more than that)
                        {
                            (q * Quaternion.Inverse(was[i])).ToAngleAxis(out float a, out var ax);
                            if (a > 180f)
                                (a, ax) = (360f - a, -ax);
                            if (a > 0.02f && !float.IsInfinity(ax.x))
                            {
                                if (Vector3.Dot(ax, dir[i]) < 0f)
                                {
                                    if (sum[i] > 2f)
                                    {
                                        if (!turns.TryGetValue(i, out var l))
                                            turns[i] = l = new List<int>();
                                        l.Add(f);
                                    }
                                    sum[i] = 0f;
                                }
                                sum[i] += a;
                                dir[i] = ax;
                                was[i] = q;
                            }
                        }
                    }
                }
                view.Gone();
                // the busiest second of each, by name
                var by = new Dictionary<string, (int N, int F)>();
                foreach (var kv in turns)
                {
                    string n = Name(all[kv.Key], m.transform);
                    for (int a = 0, b = 0; b < kv.Value.Count; b++)
                    {
                        while (kv.Value[b] - kv.Value[a] >= 60)
                            a++;
                        if (!by.TryGetValue(n, out var w) || b - a + 1 > w.N)
                            by[n] = (b - a + 1, kv.Value[b]);
                    }
                }
                foreach (var kv in by.OrderByDescending(x => x.Value.N).Where(x => x.Value.N > 5).Take(20))
                    Debug.Log(FormattableString.Invariant($"PCLAB clouds shakes {track} {kv.Key}: turns back {kv.Value.N} times in a second, at {t0 + kv.Value.F / 60.0:0.0} s"));
                // (a lamp that shudders before it falls, a coffin that rattles before it goes, puffs, wings, a parrot that flies after whoever's nearest: not somebody shaking)
                if (!off)
                    foreach (var kv in by.Where(x => !x.Key.Contains("puff") && !x.Key.Contains("wing") && !x.Key.Contains("chandelier") && !x.Key.Contains("coffin") && !x.Key.Contains("cart") && !x.Key.Contains("parrot")))
                        Assert.LessOrEqual(kv.Value.N, 8, kv.Key + " shakes");
                Debug.Log("PCLAB clouds shakes " + track + ": " + turns.Count + " of " + all.Length + " swing at all");
            }
            finally
            {
                Build.Forced = TrackView.AtOnce = false;
                TrackView.Steady = true;
                Time.captureDeltaTime = 0f;
                if (camGo != null)
                    UnityEngine.Object.DestroyImmediate(camGo);
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
                KartRaceMode.CupState = null;
            }
        }

        /// <summary>Neon City's jackpot machine stands on the pavement: off the road, and in nobody's wall.</summary>
        [UnityTest]
        public IEnumerator TheJackpotMachineHasRoom()
        {
            yield return null;   // (the port of the test before is free again)
            KartRaceMode.LabOverride = "kart_track_neon";
            KartRaceMode.TrackArg = "neon";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var T = ((KartRaceMode)srv.Session.Mode!).T!;
                Physics.SyncTransforms();
                var pile = NeonView.PileAt(T.Hazards.Find(x => x.Id == "jackpot")!);
                Vector3 mid = pile.position + pile.rotation * (NeonView.Mouth + new Vector3(0.85f, 0.85f, 0f));
                var hits = new Collider[16];
                int n = srv.Session.PhysicsScene.OverlapBox(mid, new Vector3(0.75f, 1.4f, 1.15f), hits, pile.rotation, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore);
                Assert.AreEqual(0, n, "nothing where it stands: " + string.Join(", ", hits.Take(n).Select(h => h.name + " " + h.bounds)));
                foreach (float z in new[] { -1.2f, 0f, 1.2f })
                {
                    var g = (pile.position + pile.rotation * (NeonView.Mouth + new Vector3(-0.25f, 0f, z))).ToGd();
                    Assert.Greater(T.RoadDist(new Vec2(g.X, g.Z)).D, T.W * 0.5 + 1.5, "off the road");
                }
            }
            finally
            {
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
                KartRaceMode.CupState = null;
            }
        }

        static double Clip(float a, float b) => Math.Max(0.0, Mathf.Min(1f, b) - Mathf.Max(0f, a));

        static string Name(Transform t, Transform top)
        {
            string n = t.name;
            for (var p = t.parent; p != null && p != top; p = p.parent)
                n = p.name + "/" + n;
            return n;
        }

        /// <summary>The list, worst first (LENS_OFF=1: without NearFade, to compare).</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator NothingOfTheTrackInTheLens([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "space", "neon", "beach")] string track)
        {
            yield return null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool off = Environment.GetEnvironmentVariable("LENS_OFF") == "1";   // (as it was, to compare)
            NearFade.On = !off;
            Dictionary<string, Row> rows;
            try { rows = Measure(track, 6); }
            finally { NearFade.On = true; }
            Debug.Log(FormattableString.Invariant($"PCLAB clouds {track}: {rows.Count} moving things came near in 6 laps, {sw.Elapsed.TotalSeconds:0} s of work"));
            foreach (var kv in rows.OrderByDescending(x => x.Value.Most).Where(x => x.Value.Most > 0.06 || x.Value.Puff && x.Value.Near < 2.5).Take(40))
                Debug.Log(FormattableString.Invariant($"PCLAB clouds {track} {(kv.Value.Puff ? "puff" : "solid")} {kv.Key}: {kv.Value.Most * 100.0:0} % of the picture, {kv.Value.Near:0.0} m; over an eighth for {kv.Value.Secs:0.00} s a lap; at {kv.Value.S:0} m, {kv.Value.T:0.0} s"));
            if (off)
                yield break;
            // (the avalanche is meant to swallow you; light on a floor and the curtain of light round the dance floor hide nothing)
            foreach (var kv in rows.Where(x => x.Value.Puff && !x.Key.StartsWith("snow_avalanche") && !x.Key.StartsWith("neon_club_spot") && !x.Key.StartsWith("neon_floor_wall")))
            {
                Assert.Less(kv.Value.Most, 0.33, kv.Key + ": most of the picture");
                Assert.Less(kv.Value.Secs, 0.25, kv.Key + ": over an eighth of it, seconds a lap");
            }
        }
    }
}
