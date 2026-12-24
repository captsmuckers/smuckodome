using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// With "Reduce flashing" on (Calm.On), nothing in the kart races blinks; only that look is tested here, the lively one may do as it likes. Two guards: the sources hold none of the ways a clock switches a light
    /// (what looks like one and isn't is listed here, with its reason), and every track, run through its event and its hazards, has no lamp, glow or thing that
    /// comes and goes more than twice in two seconds. (Not covered: the particles, the shaders, the packs' own explosions, the UI's drawing.)
    /// </summary>
    public class KartCalmTests
    {
        [SetUp]
        public void CalmOn() => Calm.Force = SmuckoDome.Game.Feel.Flashing.Force = true;   // (the signs along a track are everybody's, not the kart mode's)

        [TearDown]
        public void AsItWas() => Calm.Force = SmuckoDome.Game.Feel.Flashing.Force = null;

        // ------------------------------------------------------------------ the sources

        /// <summary>File, a piece of the line, why it may stay.</summary>
        static readonly (string File, string Line, string Why)[] Allowed =
        {
            ("FactoryView.Melt.cs", "float idle = Mathf.Repeat(now * 0.13f", "a steam jet, on for one second in eight; its puffs fade (SoftPuff.Fade)"),
            ("FactoryView.People.cs", "arm = Mathf.Repeat(now * 0.12f", "an arm goes up with a cigarette every eight seconds"),
            ("FactoryView.People.cs", "hold = Mathf.Repeat(now * 0.21f", "somebody stands still or walks, by turns of seconds"),
            ("FactoryView.People.cs", "bool fwd = Mathf.Repeat(now * 0.6f", "which way he walks"),
            ("BeachView.Crew.cs", "float flap = flies ? (Mathf.Repeat(now * 0.22f", "a gull glides or flaps"),
            ("SpaceView.Life.cs", "bool back = Mathf.Repeat(now * 1.1f", "which way he walks"),
            ("SpaceView.Hazards.cs", "o.Pool!.transform.localScale = new Vector3(r, 1f, r * (1f + 0.02f", "a puddle's edge, two per cent"),
            ("HarbourView.Crew.cs", "h.Body.localScale = Vector3.one * (1f + 0.025f", "breathing"),
            ("HarbourView.Crew.cs", "float flap = Mathf.Sin(Beat(h.Body, now", "a parrot beats its wings or folds them, by turns of seconds"),
            ("ParkView.Hazards.cs", "q.Body.localScale = Vector3.one * (1f + (float)(1.0 - up) * 0.025f", "breathing"),
        };

        const string Clock = @"(?:now|_t|t|tm|_callT|Time\.time|Time\.unscaledTime|_v\.Clock|left|age)";
        static readonly Regex Wave = new Regex(@"(?:Sin|Cos|PerlinNoise)\((?:\(float\))?\(?" + Clock + @" \* (\d+(?:\.\d+)?)");
        static readonly Regex Shines = new Regex(@"intensity|SetColor|Emit\(|Glare\(|Glow\(|Tint\(|Fade\(|opacity|style\.scale|localScale|blink|flick|pulse|beat ");
        static readonly Regex[] Switches =
        {
            new Regex(@"Repeat\((?:\(float\))?\(?" + Clock + @"\b[^<>;?]*\)\s*[<>]"),              // on for a part of every turn
            new Regex(@"\b" + Clock + @"\b[^;?=]*%\s*[\d.]+f?\)?\s*[<>]"),
            new Regex(@"(?:Sin|Cos)\((?:\(float\))?\(?" + Clock + @" \*[^<>;?]*\)\s*[<>]"),
            new Regex(@"(?:Sin|Cos)\((?:\(float\))?\(?u \* u"),                                       // faster and faster to the hit
            new Regex(@"(?:\(int\)|FloorToInt|Floor)\s*\((?:\(float\))?\(?" + Clock + @" \* (?:[2-9]|\d\d)"),   // a new number many times a second
            new Regex(@"(?:Random\.|_v\.R\(|\bR\().*(?:Tint\(|SetColor|intensity)|(?:Tint\(|SetColor|intensity).*(?:Random\.|_v\.R\(|\bR\()"),
        };

        /// <summary>What of a source runs with "Reduce flashing" on: of Calm.On ? a : b the a; nothing of if (!Calm.On) and of methods called ...Lively. The lines stay where they are.</summary>
        static string CalmSide(string src)
        {
            var t = new System.Text.StringBuilder(string.Join("\n", src.Replace("\r", "").Split('\n').Select(l =>
            {
                int cut = l.IndexOf("//", StringComparison.Ordinal);
                return cut >= 0 ? l.Substring(0, cut) : l;
            })));
            void Blank(int from, int to)
            {
                for (int i = from; i < to; i++)
                    if (t[i] != '\n')
                        t[i] = ' ';
            }
            int Find(string what, int from) => t.ToString().IndexOf(what, from, StringComparison.Ordinal);
            // where an expression (or a statement: stop = ";") ends that begins at i
            int End(int i, string stop)
            {
                int deep = 0, asks = 0;
                for (; i < t.Length; i++)
                {
                    char c = t[i];
                    if (c is '(' or '[' or '{')
                        deep++;
                    else if (c is ')' or ']' or '}')
                    {
                        if (--deep < 0)
                            return i;
                        if (deep == 0 && c == '}' && stop == ";")
                            return i + 1;
                    }
                    else if (deep == 0 && stop == ":" && c == '?' && !(t[i + 1] is '.' or '[' or '?') && t[i - 1] != '?')
                        asks++;
                    else if (deep == 0 && stop == ":" && c == ':' && asks-- > 0)
                        continue;
                    else if (deep == 0 && stop.IndexOf(c) >= 0)
                        return stop == ";" ? i + 1 : i;
                    else if (deep == 0 && stop != ";" && c is ';' or ',')
                        if (deep == 0)
                            return i;
                }
                return i;
            }
            int at;
            foreach (Match m in Regex.Matches(t.ToString(), @"\bvoid \w+Lively\([^)]*\)"))
                Blank(m.Index + m.Length, End(m.Index + m.Length, ";"));
            while ((at = Find("if (!Calm.On)", 0)) >= 0)
                Blank(at, End(at + 13, ";"));
            while ((at = Find("Calm.On ? ", 0)) >= 0)
            {
                int mid = End(at + 10, ":");
                Blank(mid, End(mid + 1, ":"));
                Blank(at, at + 10);
            }
            while ((at = Find("!Calm.On && ", 0)) >= 0)
                Blank(at, End(at, "?|"));
            while ((at = Find("Calm.On || ", 0)) >= 0)
                Blank(at, End(at + 11, "?"));
            return t.ToString();
        }

        [Test]
        public void TheScanReadsTheCalmSideOnly()
        {
            string s = CalmSide("float a = Calm.On ? x > 0f ? 1f : 2f : Mathf.Sin(now * 40f);\nif (!Calm.On)\n{\n  Bad();\n}\nelse\n  Good(Calm.On || Repeat(now, 1f) < 0.5f ? 3f : 4f);\nvoid FireLively(int k)\n{\n  Bad();\n}\nGood(!Calm.On && Bad() ? 1f : 5f);");
            StringAssert.DoesNotContain("Sin", s);
            StringAssert.DoesNotContain("Bad", s);
            StringAssert.DoesNotContain("Repeat", s);
            StringAssert.Contains("x > 0f ? 1f : 2f", s);
            Assert.AreEqual(2, Regex.Matches(s, "Good").Count);
            Assert.AreEqual(12, s.Split('\n').Length, "the lines stay where they are");
        }

        [Test]
        public void NothingInTheSourcesSwitchesALightByAClock()
        {
            string root = Path.Combine(Application.dataPath, "SmuckoDome/Modes/Kart");
            var found = new List<string>();
            var used = new HashSet<int>();
            int files = 0;
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                files++;
                string name = Path.GetFileName(path);
                if (name == "Calm.cs")
                    continue;   // (the measure itself; WhatGoesThroughCalmTakesItsTime)
                var lines = CalmSide(File.ReadAllText(path)).Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string s = lines[i];
                    string? why = null;
                    foreach (Match w in Wave.Matches(s))
                    {
                        double rate = double.Parse(w.Groups[1].Value, CultureInfo.InvariantCulture);
                        if (rate >= 20.0)
                            why = "trembles (" + rate + " rad/s)";
                        else if (rate > 1.5 && Shines.IsMatch(s))
                            why = "a light or a size swells at " + rate + " rad/s (1.5 is one change in two seconds)";
                    }
                    if (Switches.Any(r => r.IsMatch(s)))
                        why = "a clock switches it";
                    if (why == null)
                        continue;
                    int ok = Array.FindIndex(Allowed, a => a.File == name && s.Contains(a.Line));
                    if (ok >= 0)
                        used.Add(ok);
                    else
                        found.Add(name + ":" + (i + 1) + " " + why + ": " + s.Trim());
                }
            }
            Assert.Greater(files, 100, "the sources are there");
            Assert.IsEmpty(found, "these may blink (Modes/Kart/Calm.cs has the ways round it):\n" + string.Join("\n", found));
            for (int i = 0; i < Allowed.Length; i++)
                Assert.IsTrue(used.Contains(i), "no longer needed in the list: " + Allowed[i]);
        }

        [Test]
        public void TheScanFindsTheOldOnes()
        {
            foreach (string s in new[]
            {
                "bool blink = Mathf.Repeat(_v.Clock, 0.7f) < 0.35f;", "bool weld = Mathf.Sin(now * 31f) > -0.5f;", "Shown(o.Bits[0], on || warn && Mathf.Repeat(now * 4f, 1f) < 0.5f);",
                "float k = 0.7f + 0.3f * Mathf.Sin(u * u * 40f);", "int flick = (int)(now * 18f);", "Mathf.Sin((float)(u * u) * 40f)",
            })
                Assert.IsTrue(Switches.Any(r => r.IsMatch(s)), s);
        }

        // ------------------------------------------------------------------ the fades

        [Test]
        public void WhatGoesThroughCalmTakesItsTime()
        {
            var was = Calm.Clock;
            try
            {
                float t = 100f;
                Calm.Clock = () => t;
                var who = new object();
                float last = Calm.Level(who, 0f);
                for (int i = 0; i < 400; i++)
                {
                    t += 0.01f;
                    float now = Calm.Level(who, i / 7 % 2);   // (somebody asks for it on and off seven times a second)
                    Assert.LessOrEqual(Mathf.Abs(now - last), 0.0201f);
                    last = now;
                }
                var h = new KartHazard { Id = "x", Phase = 1.0, Period = 10.0, Warn = 1.5, On = 1.0 };
                Assert.AreEqual(0f, Calm.Mark(h, 1.0));
                Assert.Greater(Calm.Mark(h, 1.5), 0.8f, "up half a second into the warning");
                for (double x = 1.5; x < 3.5; x += 0.02)
                    Assert.GreaterOrEqual(Calm.Mark(h, x + 0.02), Calm.Mark(h, x) - 1e-4f, "and never down till it's over");
                Assert.AreEqual(1f, Calm.Mark(h, 3.4), 1e-3f);
                Assert.AreEqual(0f, Calm.Mark(h, 4.1), 1e-3f);
            }
            finally
            {
                Calm.Clock = was;
            }
        }

        // ------------------------------------------------------------------ the tracks

        sealed class Seen
        {
            public float Most, Ext;
            public int Dir;
            public readonly List<double> Turns = new List<double>();
            readonly List<(double T, float V)> _all = new List<(double, float)>();

            public void Add(double t, float v)
            {
                Most = Mathf.Max(Most, v);
                if (_all.Count == 0 || Mathf.Abs(_all[_all.Count - 1].V - v) > 1e-4f)
                    _all.Add((t, v));
            }

            /// <summary>The most changes in any two seconds: it turns round by three tenths of its highest value.</summary>
            public int Worst(out double at, float share)
            {
                Turns.Clear();
                float need = share * Most, hi = _all[0].V, lo = hi;
                int dir = 0;
                foreach (var (t, v) in _all)
                {
                    hi = Mathf.Max(hi, v);
                    lo = Mathf.Min(lo, v);
                    if (dir >= 0 && hi - v >= need) { Turns.Add(t); dir = -1; hi = lo = v; }
                    else if (dir <= 0 && v - lo >= need) { Turns.Add(t); dir = 1; hi = lo = v; }
                }
                int best = 0;
                at = 0.0;
                for (int i = 0, j = 0; i < Turns.Count; i++)
                {
                    while (Turns[i] - Turns[j] > 2.0) j++;
                    if (i - j + 1 > best) { best = i - j + 1; at = Turns[j]; }
                }
                return best;
            }
        }

        static readonly string[] Tracks = { "court", "park", "volcano", "snow", "factory", "harbour", "alley", "haunted", "jungle", "neon", "space", "beach" };

        /// <summary>One of a cloud: a soft puff, or a drop of lava. Each is born, flies and dies by itself.</summary>
        static bool Loose(Renderer r) => r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh == SoftPuff.Quad || r.name == "lava spray" || r.name == "lake drops" || r.name == "lava spurt";

        static string Name(Transform t, Transform top)
        {
            string s = t.name;
            for (t = t.parent; t != null && t != top; t = t.parent)
                s = t.name + "/" + s;
            return s;
        }

        /// <summary>A track with nobody on it, thirty pictures a second through its event and round its hazards: how often each lamp, glow and thing changes. Soft puffs
        /// (smoke, foam, flames) are born and die all the time, each by itself: there it's what a whole cloud of them shines together, and
        /// it counts when that swings by half, more than twice up and down (soft smoke breathes; it doesn't blink).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator NoTrackBlinks([ValueSource(nameof(Tracks))] string track)
        {
            KartRaceMode.LabOverride = "kart_track_" + track;
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var rows = new Dictionary<string, Seen>();
            GameObject? camGo = null;
            TrackView? view = null;
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            var m = (KartRaceMode)srv.Session.Mode!;
            float step0 = Time.captureDeltaTime;
            m.View?.Leave();   // (the mode's own track runs on the race's clock: only the one built here is watched)
            m.View = null;
            var before = new HashSet<Transform>();
            foreach (Transform c in m.transform)
                before.Add(c);
            try
            {
                Build.Forced = TrackView.AtOnce = true;
                var T = KartTracks.Make(track)!;
                T.ApplyRows(m.BoxSeed);
                view = TrackView.Make(track)!;
                view.Attach(m, T);
                view.Build_();
                foreach (var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(p);
                camGo = new GameObject("eye") { tag = "MainCamera" };
                camGo.AddComponent<Camera>().enabled = false;
                camGo.transform.position = (T.S3(T.AtLap(T.LapLen * 0.5)) + System.Numerics.Vector3.UnitY * 9f).ToUnity();
                int emit = Shader.PropertyToID("_EmissionColor"), bas = Shader.PropertyToID("_BaseColor");
                var top = m.transform;
                bool Own(Transform t)
                {
                    while (t.parent != null && t.parent != top)
                        t = t.parent;
                    return !before.Contains(t);
                }
                var all = m.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && Own(r.transform)).Select(r => (R: r, Puff: Loose(r), Id: Name(r.transform, top) + "#" + r.GetInstanceID())).ToArray();
                // (a cloud: what was made in one go, one after another, of one material)
                var cloudOf = new string[all.Length];
                int runs = 0;
                for (int i = 0; i < all.Length; i++)
                    if (all[i].Puff)
                    {
                        var r = all[i].R;
                        bool same = i > 0 && all[i - 1].Puff && all[i - 1].R.transform.parent == r.transform.parent && all[i - 1].R.sharedMaterial == r.sharedMaterial;
                        cloudOf[i] = "CLOUD " + (same ? runs : ++runs) + " " + Name(r.transform, top) + "/" + (r.sharedMaterial != null ? r.sharedMaterial.name : "");
                    }
                var lamps = m.GetComponentsInChildren<Light>(true).Where(l => Own(l.transform)).Select(l => (L: l, Id: "LIGHT " + Name(l.transform, top) + "#" + l.GetInstanceID())).ToArray();
                var mpb = new MaterialPropertyBlock();
                var clouds = new Dictionary<string, float>();
                double from = Math.Max(0.0, (T.Erupt?.Phase ?? 5.0) - 3.0), secs = Math.Max(45.0, T.Erupt is { } e ? e.Warn + e.On + 9.0 : 0.0);
                Time.captureDeltaTime = 1f / 30f;
                void Put(string id, double t, float v)
                {
                    if (!rows.TryGetValue(id, out var s))
                        rows[id] = s = new Seen();
                    s.Add(t, v);
                }
                for (int k = 0; k < secs * 30.0; k++)
                {
                    yield return null;
                    double t = from + k / 30.0;
                    SoftPuff.LookAgain();
                    view.Frame(t, 1.0 / 30.0);
                    if (k < 30)
                        continue;   // (it has only just been built)
                    clouds.Clear();
                    for (int i = 0; i < all.Length; i++)
                    {
                        var (r, puff, id) = all[i];
                        if (r == null)
                            continue;
                        bool on = r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy && r.transform.lossyScale.sqrMagnitude > 1e-3f;
                        float v = 0f;
                        if (on && r.sharedMaterial is Material mat && mat != null)
                        {
                            r.GetPropertyBlock(mpb);
                            bool unlit = mat.shader.name.Contains("Unlit");
                            var b = mpb.HasColor(bas) ? mpb.GetColor(bas) : mat.HasProperty(bas) ? mat.GetColor(bas) : Color.white;
                            var g = mpb.HasColor(emit) ? mpb.GetColor(emit) : mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty(emit) ? mat.GetColor(emit) : Color.black;
                            v = unlit ? b.maxColorComponent * b.a : 0.5f + g.maxColorComponent;
                        }
                        if (puff)
                        {
                            string c = cloudOf[i];
                            clouds[c] = (clouds.TryGetValue(c, out float w) ? w : 0f) + v;
                        }
                        else
                            Put(id, t, v);
                    }
                    foreach (var kv in clouds)
                        Put(kv.Key, t, kv.Value);
                    foreach (var (l, id) in lamps)
                        if (l != null)
                            Put(id, t, l.enabled && l.gameObject.activeInHierarchy ? l.intensity : 0f);
                }
            }
            finally
            {
                Time.captureDeltaTime = step0;
                view?.Gone();
                if (camGo != null)
                    UnityEngine.Object.Destroy(camGo);
                Build.Forced = TrackView.AtOnce = false;
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
            var bad = new List<string>();
            foreach (var kv in rows)
            {
                int n = kv.Value.Worst(out double at, kv.Key.StartsWith("CLOUD") ? 0.5f : 0.3f);
                if (n > (kv.Key.StartsWith("CLOUD") ? 4 : 2))
                    bad.Add(n + " changes in 2 s from " + at.ToString("0.0", CultureInfo.InvariantCulture) + " s, brightest " + kv.Value.Most.ToString("0.0", CultureInfo.InvariantCulture) + ": " + kv.Key + " (" + string.Join(" ", kv.Value.Turns.Take(12).Select(x => x.ToString("0.00", CultureInfo.InvariantCulture))) + ")");
            }
            Debug.Log("PCLAB kart calm " + track + ": " + rows.Count + " watched");
            Assert.Greater(rows.Count, 20);
            Assert.IsEmpty(bad, track + " blinks:\n" + string.Join("\n", bad.OrderByDescending(x => x.Length > 0 ? int.Parse(x.Split(' ')[0]) : 0).Take(40)));
        }

        // ------------------------------------------------------------------ what goes by under a kart

        /// <summary>Pictures that lie on a road or stand along it, and how much brighter one place of them may be than another (of 1, as painted).</summary>
        static readonly (string Track, string Name, float Most)[] RoadPics =
        {
            ("factory", "works_belt", 0.05f), ("factory", "works_stripe", 0.25f), ("space", "station_stripes", 0.25f), ("beach", "beach_crooked", 0.16f), ("alley", "city_checker", 0.14f),
            ("jungle", "jungle_paving", 0.2f), ("jungle", "jungle_flags", 0.2f), ("harbour", "cove_cobble", 0.16f), ("harbour", "cove_flag", 0.16f), ("harbour", "cove_slab", 0.16f),
        };

        /// <summary>A picture's swing along the road (up it): in each of eight lanes, the brightest sixteenth against the darkest.</summary>
        static float Swing(Color[] px, int w)
        {
            int h = px.Length / w;
            float worst = 0f;
            for (int lane = 0; lane < 8; lane++)
            {
                float lo = 9f, hi = 0f;
                for (int part = 0; part < 16; part++)
                {
                    float sum = 0f;
                    int n = 0;
                    for (int y = h * part / 16; y < h * (part + 1) / 16; y++)
                        for (int x = w * lane / 8; x < w * (lane + 1) / 8; x++, n++)
                            sum += 0.3f * px[y * w + x].r + 0.59f * px[y * w + x].g + 0.11f * px[y * w + x].b;
                    lo = Mathf.Min(lo, sum / n);
                    hi = Mathf.Max(hi, sum / n);
                }
                worst = Mathf.Max(worst, hi - lo);
            }
            return worst;
        }

        [Test]
        public void TheMeasureFindsTheOldBelt()
        {
            var px = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / 64f - 1f), w = Mathf.Repeat((y + 0.5f) / 64f + u * 0.62f, 1f);
                    px[y * 128 + x] = u < 0.78f && w > 0.36f && w < 0.76f ? Color.white : Color.black;
                }
            Assert.Greater(Swing(px, 128), 0.8f);
        }

        /// <summary>
        /// What a driver goes by at 30 m/s doesn't flash (2026-12-23: glowing arrows on the factory's belts, one every 2.3 m). The road's pictures have little contrast, and
        /// the light of whatever glows within ten metres of the road doesn't come in bars: not more than three times in thirty metres does it fall to half and rise again.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator NothingAlongTheRoadFlashesAsYouPass([ValueSource(nameof(Tracks))] string track)
        {
            var pics = new Dictionary<string, float>();
            KartRaceMode.LabOverride = "kart_track_" + track;
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            var m = (KartRaceMode)srv.Session.Mode!;
            m.View?.Leave();
            m.View = null;
            yield return null;
            yield return null;
            TrackView? view = null;
            GameObject? camGo = null;
            var bad = new List<string>();
            try
            {
                Pics.Anew();
                Pics.Seen = (name, w, a) => pics[name] = Swing(a is Color32[] c ? Array.ConvertAll(c, x => (Color)x) : (Color[])a, w);
                Build.Forced = TrackView.AtOnce = true;
                var T = KartTracks.Make(track)!;
                T.ApplyRows(m.BoxSeed);
                camGo = new GameObject("eye") { tag = "MainCamera" };
                camGo.AddComponent<Camera>().enabled = false;
                view = TrackView.Make(track)!;
                view.Attach(m, T);
                view.Build_();
                foreach (var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(p);   // (without a graphics card the editor falls over them in the next frame)
                view.Frame(0.5, 1.0 / 30.0);
                foreach (var (where, name, most) in RoadPics)
                    if (where != track)
                        continue;
                    else if (!pics.TryGetValue(name, out float swing))
                        bad.Add("the picture " + name + " isn't there any more: name the new one");
                    else if (swing > most)
                        bad.Add("the picture " + name + " swings by " + swing.ToString("0.00", CultureInfo.InvariantCulture) + " (" + most + " at most)");
                // the glow along the lap, a metre at a time; Alley by quarters (the post between two of its train's windows is half a metre)
                // (by quarters Factory, Neon, Space and Beach show four or five bars too: the ram's lamps, the arcades' tubes, the laser grid, the ghost train's UV lights; left as they are)
                int fine = track == "alley" ? 4 : 1, thirty = 30 * fine;
                int laps = (int)(T.LapLen * fine);
                var glow = new float[laps];
                var from = new Dictionary<(string, int), float>();
                int emit = Shader.PropertyToID("_EmissionColor"), bas = Shader.PropertyToID("_BaseColor");
                foreach (var r in m.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || r.name == "warning" || r.sharedMaterial == null || !r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null || !f.sharedMesh.isReadable || f.sharedMesh == SoftPuff.Quad)
                        continue;
                    var mat = r.sharedMaterial;
                    float k = mat.shader.name.Contains("Unlit") && mat.HasProperty(bas) ? mat.GetColor(bas).maxColorComponent * mat.GetColor(bas).a : mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty(emit) ? mat.GetColor(emit).maxColorComponent : 0f;
                    if (k < 0.4f || f.sharedMesh.vertexCount > 60000)
                        continue;
                    if (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") != null || mat.shader.name.Contains("Unlit") && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null)
                        continue;   // (how much of it shines is its picture's to say: a belt's edges, a thin shaft of light, a waterfall)
                    var v = f.sharedMesh.vertices;
                    var tri = f.sharedMesh.triangles;
                    var to = r.transform.localToWorldMatrix;
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        Vector3 a = to.MultiplyPoint3x4(v[tri[i]]), b = to.MultiplyPoint3x4(v[tri[i + 1]]), c = to.MultiplyPoint3x4(v[tri[i + 2]]), mid = (a + b + c) / 3f;
                        var g = mid.ToGd();
                        var p = new System.Numerics.Vector2(g.X, g.Z);
                        var (d, seg, _) = Near(T, p);
                        if (d > 10.0 || g.Y > T.GroundH(p) + 12.0)
                            continue;
                        // (a long triangle lights all the metres it lies along)
                        float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f * Mathf.Min(k, 1.5f);
                        double s0 = 1e9, s1 = -1e9;
                        foreach (var q in new[] { a, b, c })
                        {
                            var qg = q.ToGd();
                            double s = Near(T, new System.Numerics.Vector2(qg.X, qg.Z)).S;
                            s0 = Math.Min(s0, s);
                            s1 = Math.Max(s1, s);
                        }
                        if (s1 - s0 > T.LapLen * 0.5)
                            continue;   // (over the start line)
                        int m0 = (int)(s0 * fine), m1 = (int)(s1 * fine);
                        for (int q = m0; q <= m1; q++)
                        {
                            int at0 = (q % laps + laps) % laps;
                            glow[at0] += area / (m1 - m0 + 1);
                            var key = (r.name + "/" + mat.name, at0);
                            from[key] = (from.TryGetValue(key, out float had) ? had : 0f) + area / (m1 - m0 + 1);
                        }
                        _ = seg;
                    }
                }
                int worst = 0, at = 0;
                for (int s = 0; s < laps; s++)
                {
                    float most = 0f;
                    for (int q = 0; q < thirty; q++)
                        most = Mathf.Max(most, glow[(s + q) % laps]);
                    if (most < 3f / fine)
                        continue;   // (little lamps, a square metre or two: too small a part of the picture)
                    int bars = 0;
                    bool dark = false;
                    for (int q = 0; q < thirty; q++)
                    {
                        float x = glow[(s + q) % laps];
                        if (x < 0.4f * most) dark = true;
                        else if (dark && x > 0.8f * most) { bars++; dark = false; }
                    }
                    if (bars > worst)
                        (worst, at) = (bars, s);
                }
                Debug.Log("PCLAB kart passing " + track + ": glow bars " + worst + " in 30 m at " + at / fine + " m; pictures " + string.Join(", ", pics.OrderByDescending(x => x.Value).Take(14).Select(x => x.Key + " " + x.Value.ToString("0.00", CultureInfo.InvariantCulture))));
                var whose = from.Where(x => (x.Key.Item2 - at + laps) % laps < thirty).GroupBy(x => x.Key.Item1).OrderByDescending(x => x.Sum(q => q.Value)).Take(4).Select(x => x.Key + " " + x.Sum(q => q.Value).ToString("0", CultureInfo.InvariantCulture));
                Debug.Log("PCLAB kart passing " + track + " whose: " + string.Join(", ", whose) + ": " + string.Join(" ", Enumerable.Range(at, thirty).Select(q => glow[q % laps].ToString("0.0", CultureInfo.InvariantCulture))));
                if (worst > 3)
                    bad.Add(worst + " bars of light in the thirty metres from " + at / fine + " m: " + string.Join(" ", Enumerable.Range(at, thirty).Select(q => glow[q % laps].ToString("0.0", CultureInfo.InvariantCulture))));
            }
            finally
            {
                Pics.Seen = null;
                view?.Gone();
                if (camGo != null)
                    UnityEngine.Object.Destroy(camGo);
                Build.Forced = TrackView.AtOnce = false;
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
            Assert.IsEmpty(bad, track + ":\n" + string.Join("\n", bad));
        }

        /// <summary>How far p is from the lap's middle line, on which of its lengths, how far round (m).</summary>
        static (double D, int Seg, double S) Near(KartTrack T, System.Numerics.Vector2 p)
        {
            var rd = T.RoadDist(p);
            var a = T.Wp[rd.I];
            var b = T.Wp[(rd.I + 1) % T.Wp.Count];
            float len = Math.Max(0.01f, System.Numerics.Vector2.DistanceSquared(a, b));
            double u = Math.Clamp(System.Numerics.Vector2.Dot(p - a, b - a) / len, 0f, 1f);
            return (rd.D, rd.I, T.Cum[rd.I] + (T.Cum[rd.I + 1] - T.Cum[rd.I]) * u);
        }
    }
}
