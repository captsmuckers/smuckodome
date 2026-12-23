using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;

namespace SmuckoDome.Modes.Bumper
{
    /// <summary>
    /// WRECKING BALL SUMO (Yoga Ball Sumo till 2026-12-23): how its things look. Drawing only: every collider, mass and place is the game's, and the
    /// plain shapes stay where nothing draws. The balls are iron, with bands of their rider's paint that roll as the ball rolls; the rider sits on a tyre and
    /// holds on to a chain. The floors, their edges and what gives way: SumoFloor. The rules' own words stay Godot's (port/golden): <see cref="Say"/>.
    /// </summary>
    public sealed partial class SumoLooks
    {
        static readonly (string Was, string Now)[] Words =
        {
            ("POOL COVER", "CRANE PLATE"), ("TRAMPOLINE", "SPRING BED"), ("PATIO DECK", "LOADING DECK"), ("SPRINKLER!", "SWEEPER!"), ("NET DOWN!", "FENCE DOWN!"),
        };

        /// <summary>A call, a banner or a results line in this game's words. Only whole calls and the arenas' names: people have names too.</summary>
        public static string Say(string s)
        {
            foreach (var (was, now) in Words)
                if (s == was || s.StartsWith("ROUND ", System.StringComparison.Ordinal) && s.EndsWith("  ·  " + was, System.StringComparison.Ordinal))
                    return s.Substring(0, s.Length - was.Length) + now;
            if (s.StartsWith("Arena", System.StringComparison.Ordinal))
                foreach (var (was, now) in Words)
                    s = s.Replace(was, now);
            return s;
        }

        static readonly Color Black = new Color(0.03f, 0.03f, 0.034f), Rubber = new Color(0.05f, 0.05f, 0.055f), Iron = new Color(0.2f, 0.205f, 0.22f), Steel = new Color(0.4f, 0.41f, 0.43f), Bright = new Color(0.7f, 0.71f, 0.74f),
            Rust = new Color(0.36f, 0.17f, 0.08f), Yellow = new Color(1f, 0.7f, 0.05f), Red = new Color(0.8f, 0.07f, 0.04f), White = new Color(0.8f, 0.78f, 0.73f);
        static readonly float[] Two = { -1f, 1f };
        const float BallR = (float)SmuckoDome.Core.Modes.Bumper.BumperBall.BallR;

        readonly Transform _mode;
        readonly HashSet<int> _seen = new HashSet<int>();
        bool _built;

        public SumoLooks(Transform mode) => _mode = mode;

        /// <summary>Every drawn frame.</summary>
        public void Frame(IGame g, float dt)
        {
            if (!Build.Draws)
                return;
            if (!_built)
            {
                _built = true;
                Heaps();
            }
            foreach (var kv in g.Entities)
            {
                if (!_seen.Add(kv.Key) || !(kv.Value is EntityBase e) || !e.Valid)
                    continue;
                if (e is VehicleBody v && v.VehicleKind == "ball")
                    DressBall(v);
                else if (e is KinematicBody k)
                    DressFloor(k);
                else if (e is PropBody p && p.Data.TryGetValue("look", out var l) && l is string kind)
                    Swap(p.transform, kind);
            }
            if (_seen.Count > 500)
                _seen.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
            FloorFrame(dt);
            BallFrame(g, dt);
        }

        // ------------------------------------------------------------------ a kind's mesh, made once

        static readonly Dictionary<string, Mesh> _made = new Dictionary<string, Mesh>();

        static Mesh? Kind(string kind, System.Action<SetMesh> make)
        {
            if (_made.TryGetValue(kind, out var have) && have != null)
                return have;
            var m = new SetMesh();
            make(m);
            if (m.Done(null!, "sumo " + kind) is not { } g)
                return null;
            Object.DontDestroyOnLoad(g);   // (the mesh goes with its object: kept, switched off)
            g.SetActive(false);
            return _made[kind] = g.GetComponent<MeshFilter>().sharedMesh;
        }

        static MeshRenderer? Show(Transform t, string name, Mesh? mesh, Material mat, bool shadow = true)
        {
            if (mesh == null)
                return null;
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        static void Swap(Transform t, string kind)
        {
            System.Action<SetMesh>? make = kind switch
            {
                "grease" => Grease, "buoy" => m => Buoy(m, 0.75f), "smallbuoy" => m => Buoy(m, 0.45f), "tyre" => Tyre, "engine" => Engine, "toolbox" => Toolbox, "drum" => OilDrum, _ => null,
            };
            if (make == null)
                return;
            var old = t.GetComponentsInChildren<MeshRenderer>();
            if (Show(t, "look", Kind(kind, make), Mats.VertexLit()) == null)
                return;
            foreach (var r in old)
                r.enabled = false;
        }

        // ------------------------------------------------------------------ the ball and its rider

        sealed class Ride
        {
            public VehicleBody Ball = null!;
            public Transform Top = null!;      // (stays upright: the tyre, the chain)
            public Transform Tail = null!;
            public PlayerBody? Who;
            public Vector3 V, At, Swing, SwingV;
            public float Yaw;
        }
        readonly List<Ride> _rides = new List<Ride>();

        void DressBall(VehicleBody v)
        {
            var old = v.GetComponentsInChildren<MeshRenderer>();
            var c = new Color(0.9f, 0.4f, 0.6f);
            if (v.Data.TryGetValue("color", out var o) && o is System.Collections.IList l && l.Count >= 3)
                c = new Color((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]));
            if (Show(v.transform, "look", Bands(false), Mats.VertexLit()) == null)
                return;
            Show(v.transform, "look bolts", Kind("ball bolts", BallBolts), Mats.VertexLit());
            Color.RGBToHSV(c, out float h, out float s, out float b);
            var paint = Mats.Glowing(c, Color.HSVToRGB(h, s, b).linear * 0.12f, "sumo paint");   // (a little light of its own: whose it is, is read at night)
            paint.SetFloat("_Smoothness", 0.45f);
            Show(v.transform, "look paint", Bands(true), paint);
            foreach (var r in old)
                r.enabled = false;
            var top = new GameObject("rider's chain").transform;
            top.SetParent(_mode, false);
            Show(top, "tyre", Kind("saddle", Saddle), Mats.VertexLit());
            Show(top, "saddle paint", Kind("saddle paint", SaddlePaint), paint);
            Show(top, "chain", Kind("chain", Chain), Mats.VertexLit());
            var tail = new GameObject("chain's end").transform;
            tail.SetParent(top, false);
            tail.localPosition = Hold;
            Show(tail, "chain's end", Kind("chain end", ChainEnd), Mats.VertexLit());
            _rides.Add(new Ride { Ball = v, Top = top, Tail = tail, At = v.DrawnPose.position });
        }

        /// <summary>Where the hands hold the chain, from the ball's middle (upright, z ahead of the rider).</summary>
        static readonly Vector3 Hold = new Vector3(0, 1.72f, 0.4f), Foot = new Vector3(0, 0.76f, 0.3f);

        void BallFrame(IGame g, float dt)
        {
            for (int i = _rides.Count - 1; i >= 0; i--)
            {
                var r = _rides[i];
                if (r.Ball == null || !r.Ball.Valid)
                {
                    if (r.Top != null)
                        Object.Destroy(r.Top.gameObject);
                    _rides.RemoveAt(i);
                    continue;
                }
                var at = r.Ball.DrawnPose.position;
                r.Top.position = at;
                if (r.Who == null || !r.Who.Valid || !On(r.Who, at))
                {
                    r.Who = null;
                    float best = 2.2f;
                    foreach (var p in g.PlayersByPeer.Values())
                        if (p is PlayerBody b && b.Valid && On(b, at) && Vector3.Distance(b.transform.position, at) is float d && d < best)
                            (r.Who, best) = (b, d);
                    if (r.Who != null)
                    {
                        r.Yaw = r.Who.DrawnPose.rotation.eulerAngles.y;
                        var grip = r.Who.GetComponent<ChainGrip>();
                        if (grip == null)
                            grip = r.Who.gameObject.AddComponent<ChainGrip>();
                        grip.Body = r.Who;
                        grip.Chain = r.Top;
                    }
                }
                if (r.Who != null)
                    r.Yaw = r.Who.DrawnPose.rotation.eulerAngles.y;
                r.Top.rotation = Quaternion.Euler(0, r.Yaw, 0);
                // the loose end hangs, and lags behind what the ball does
                var v = dt > 1e-4f ? (at - r.At) / dt : r.V;
                r.At = at;
                if (v.sqrMagnitude > 900f)
                    v = Vector3.zero;
                float k = 1f - Mathf.Exp(-8f * dt);
                var smooth = Vector3.Lerp(r.V, v, k);
                var acc = dt > 1e-4f ? Vector3.ClampMagnitude((smooth - r.V) / dt, 14f) : Vector3.zero;
                r.V = smooth;
                float step = Mathf.Min(dt, 0.05f);
                r.SwingV += (-acc * 0.06f - r.Swing) * 30f * step;
                r.SwingV *= Mathf.Exp(-3f * step);
                r.Swing = Vector3.ClampMagnitude(r.Swing + r.SwingV * step, 0.9f);
                r.Tail.rotation = Quaternion.FromToRotation(Vector3.down, new Vector3(r.Swing.x, -1f, r.Swing.z)) * r.Top.rotation;
            }
        }

        static bool On(PlayerBody p, Vector3 ball) => (p.NetFlags & 16) != 0 && (p.transform.position - ball).sqrMagnitude < 2.2f * 2.2f;

        /// <summary>Bands of paint on the iron: a broad one round the middle, a narrow one near either pole (degrees of latitude).</summary>
        static bool Painted(float lat) => Mathf.Abs(lat) < 16f || Mathf.Abs(lat) > 46f && Mathf.Abs(lat) < 57f;

        /// <summary>The ball itself, round and smooth: its bare iron (blotched with rust and wear), or its bands of paint, a few millimetres proud. Never wider than the rules' ball.</summary>
        static Mesh Bands(bool paint)
        {
            string key = paint ? "ball paint" : "ball iron";
            if (_made.TryGetValue(key, out var have) && have != null)
                return have;
            const int lon = 48;
            var cut = new[] { -90f, -80f, -69f, -57f, -46f, -36f, -26f, -16f, -8f, 0f, 8f, 16f, 26f, 36f, 46f, 57f, 69f, 80f, 90f };
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            for (int i = 0; i + 1 < cut.Length; i++)
            {
                bool here = Painted((cut[i] + cut[i + 1]) * 0.5f);
                if (paint && !here)
                    continue;
                float r = paint ? BallR : BallR - 0.006f;
                int at = v.Count;
                foreach (float lat in new[] { cut[i], cut[i + 1] })
                    for (int k = 0; k <= lon; k++)
                    {
                        float a = k % lon * Mathf.PI * 2f / lon, b = lat * Mathf.Deg2Rad;
                        var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                        v.Add(d * r);
                        n.Add(d);
                        float worn = Mathf.PerlinNoise(d.x * 2.3f + 7f, d.y * 2.3f + d.z * 1.9f + 3f), rust = Mathf.PerlinNoise(d.z * 3.1f + 21f, d.y * 2.7f - d.x * 1.7f + 11f);
                        c.Add(paint ? Color.white : Color.Lerp(Color.Lerp(Iron * 0.8f, Steel, worn * 0.8f), Rust, Mathf.InverseLerp(0.58f, 0.8f, rust) * 0.7f).linear);
                    }
                for (int k = 0; k < lon; k++)
                {
                    int a = at + k, b = at + lon + 1 + k;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            var m = new Mesh { name = "sumo " + key };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return _made[key] = m;
        }

        static void BallBolts(SetMesh m)
        {
            // cast in two halves: a seam over the poles; bolts of steel sunk in the bare rings; an eye's socket at either pole
            for (int half = 0; half < 2; half++)
                for (int i = 0; i < 40; i++)
                {
                    float a = i * Mathf.PI * 2f / 40f;
                    var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    if (half == 0 && !Painted(Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg))
                        m.Box(n * (BallR - 0.012f), new Vector3(0.028f, 0.13f, 0.03f), Steel * 0.8f, 0.006f, Quaternion.FromToRotation(Vector3.right, n));
                }
            foreach (float s in Two)
            {
                for (int i = 0; i < 10; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / 10f, b = s * 31f * Mathf.Deg2Rad;
                    var n = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                    var keep = m.M;
                    m.M = keep * Matrix4x4.TRS(n * (BallR - 0.028f), Quaternion.FromToRotation(Vector3.up, n), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (0.06f, 0f, Bright), (0.055f, 0.027f, Bright), (0.03f, 0.03f, Black), (0f, 0.03f, Black) }, 6);
                    m.M = keep;
                }
                var was = m.M;
                m.M = was * Matrix4x4.TRS(new Vector3(0, s * (BallR - 0.03f), 0), Quaternion.Euler(s > 0 ? 0 : 180f, 0, 0), Vector3.one);
                m.Turn(Vector3.zero, new[] { (0.17f, 0f, Bright), (0.16f, 0.024f, Bright), (0.12f, 0.026f, Bright), (0.1f, 0.012f, Black), (0f, 0.012f, Black) }, 16);
                m.Box(new Vector3(0, 0.02f, 0), new Vector3(0.2f, 0.014f, 0.045f), Steel, 0.004f);
                m.M = was;
            }
        }

        /// <summary>A worn tyre to sit on, chained down over the ball: it slides on the iron and stays level.</summary>
        static void Saddle(SetMesh m)
        {
            m.Turn(new Vector3(0, 0.71f, -0.04f), new[]
            {
                (0.24f, 0.07f, Black), (0.26f, 0.0f, Rubber), (0.37f, 0.0f, Rubber), (0.43f, 0.05f, Rubber), (0.44f, 0.09f, Rubber), (0.44f, 0.14f, Rubber), (0.42f, 0.19f, Rubber), (0.36f, 0.225f, Rubber * 1.5f), (0.27f, 0.215f, Rubber * 1.5f), (0.24f, 0.17f, Black),
            }, 24);
            for (int i = 0; i < 16; i++)
            {
                var q = Quaternion.Euler(0, i * 22.5f, 0);
                m.Box(q * new Vector3(0.44f, 0, 0) + new Vector3(0, 0.825f, -0.04f), new Vector3(0.025f, 0.15f, 0.06f), Rubber * 1.7f, 0.006f, q);
            }
            m.Box(new Vector3(0, 0.92f, -0.1f), new Vector3(0.44f, 0.05f, 0.4f), new Color(0.2f, 0.1f, 0.05f), 0.02f);   // (a bit of leather over it)
            // the shackle in front that the chain is made fast to
            m.Box(Foot + new Vector3(0, -0.02f, 0.06f), new Vector3(0.16f, 0.05f, 0.18f), Steel, 0.015f, Quaternion.Euler(22f, 0, 0));
            foreach (float s in Two)
                m.Bar(Foot + new Vector3(s * 0.055f, 0f, 0.05f), Foot + new Vector3(s * 0.05f, 0.13f, 0.03f), 0.035f, Bright, 0.008f);
            m.Bar(Foot + new Vector3(-0.075f, 0.13f, 0.03f), Foot + new Vector3(0.075f, 0.13f, 0.03f), 0.04f, Bright, 0.008f);
        }

        static void SaddlePaint(SetMesh m)
            => m.Turn(new Vector3(0, 0.71f, -0.04f), new[] { (0.428f, 0.18f, Color.white), (0.4f, 0.214f, Color.white), (0.366f, 0.232f, Color.white) }, 24);

        /// <summary>Links from a down to b, every second one turned.</summary>
        static void Links(SetMesh m, Vector3 a, Vector3 b, float each, float wide, float thick, int from = 0)
        {
            var d = b - a;
            int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / each));
            var along = Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            float len = d.magnitude / n;
            for (int i = 0; i < n; i++)
            {
                var keep = m.M;
                m.M = keep * Matrix4x4.TRS(Vector3.Lerp(a, b, (i + 0.5f) / n), along * Quaternion.Euler(0, 0, (i + from) % 2 * 90f), Vector3.one);
                float l = len * 0.62f, w = wide * 0.5f - thick * 0.5f;
                foreach (float s in Two)
                {
                    m.Box(new Vector3(s * w, 0, 0), new Vector3(thick, thick, l * 1.5f), i % 3 == 0 ? Bright : Steel * 1.15f, thick * 0.3f);
                    m.Box(new Vector3(0, 0, s * l), new Vector3(wide * 0.8f, thick, thick), Steel, thick * 0.3f);
                }
                m.M = keep;
            }
        }

        static void Chain(SetMesh m)
        {
            Links(m, Foot + new Vector3(0, 0.12f, 0.03f), Hold + new Vector3(0, 0.12f, 0.01f), 0.085f, 0.085f, 0.024f);
            m.Bar(Hold + new Vector3(-0.17f, 0.1f, 0.01f), Hold + new Vector3(0.17f, 0.1f, 0.01f), 0.045f, Rubber, 0.012f);   // (a handle through it)
            foreach (float s in Two)
                m.Bar(Hold + new Vector3(s * 0.17f, 0.1f, 0.01f), Hold + new Vector3(s * 0.2f, 0.1f, 0.01f), 0.055f, Bright, 0.012f);
        }

        /// <summary>From the hands down over the rider's knee: its own space, the hold at zero.</summary>
        static void ChainEnd(SetMesh m)
        {
            Links(m, new Vector3(0, 0.08f, 0.05f), new Vector3(0, -0.5f, 0.1f), 0.085f, 0.075f, 0.022f, 1);
            m.Turn(new Vector3(0, -0.62f, 0.1f), new[] { (0f, 0f, Iron), (0.05f, 0.01f, Iron), (0.075f, 0.05f, Iron), (0.075f, 0.075f, Iron), (0.05f, 0.115f, Iron), (0f, 0.125f, Iron) }, 10);
        }

        // ------------------------------------------------------------------ what's thrown and what rolls in (the prop's own axes, Unity's)

        /// <summary>A pan of old grease, 0.56 across, 0.1 high.</summary>
        static void Grease(SetMesh m)
        {
            m.Turn(new Vector3(0, -0.05f, 0), new[] { (0f, 0f, Steel), (0.23f, 0f, Steel), (0.25f, 0.015f, Steel), (0.27f, 0.085f, Bright), (0.28f, 0.1f, Bright), (0.262f, 0.1f, Bright), (0.255f, 0.082f, Black) }, 22);
            m.Turn(new Vector3(0, -0.05f, 0), new[] { (0.256f, 0.08f, new Color(0.3f, 0.2f, 0.05f)), (0.17f, 0.095f, new Color(0.42f, 0.29f, 0.07f)), (0.1f, 0.09f, new Color(0.5f, 0.36f, 0.1f)), (0f, 0.105f, new Color(0.5f, 0.36f, 0.1f)) }, 14);
            foreach (float s in Two)
                m.Box(new Vector3(s * 0.285f, 0.035f, 0), new Vector3(0.05f, 0.015f, 0.1f), Steel, 0.004f);
        }

        static void Buoy(SetMesh m, float r)
        {
            var orange = new Color(1f, 0.33f, 0.03f);
            var p = new List<(float, float, Color)>();
            for (int i = 0; i <= 18; i++)
            {
                float a = Mathf.PI * i / 18f - Mathf.PI * 0.5f, lat = Mathf.Abs(a) * Mathf.Rad2Deg;
                p.Add((Mathf.Max(0f, r * Mathf.Cos(a)), r * Mathf.Sin(a), lat < 14f || lat > 44f && lat < 62f ? White : orange));
            }
            m.Turn(Vector3.zero, p, 26);
            foreach (float s in Two)
            {
                m.M = Matrix4x4.TRS(new Vector3(0, s * r * 0.985f, 0), Quaternion.Euler(s > 0 ? 0f : 180f, 0, 0), Vector3.one);
                m.Turn(Vector3.zero, new[] { (r * 0.2f, -0.02f, Black), (r * 0.19f, 0.012f, Black), (r * 0.08f, 0.012f, Steel), (0f, 0.012f, Steel) }, 14);
            }
            m.M = Matrix4x4.identity;
        }

        /// <summary>0.9 across, 0.3 thick, its axle along z (as the rules' own cylinder lies).</summary>
        static void Tyre(SetMesh m)
        {
            m.M = Matrix4x4.Rotate(Quaternion.Euler(90f, 0, 0));
            m.Turn(new Vector3(0, -0.15f, 0), new[]
            {
                (0.24f, 0.09f, Black), (0.25f, 0.02f, Rubber), (0.29f, 0f, White), (0.38f, 0.004f, White), (0.4f, 0.012f, Rubber), (0.435f, 0.04f, Rubber), (0.445f, 0.08f, Rubber), (0.445f, 0.22f, Rubber), (0.435f, 0.26f, Rubber),
                (0.4f, 0.288f, Rubber), (0.38f, 0.296f, White), (0.29f, 0.3f, White), (0.25f, 0.28f, Rubber), (0.24f, 0.21f, Black), (0.23f, 0.15f, Black), (0.24f, 0.09f, Black),
            }, 26);
            for (int i = 0; i < 18; i++)
            {
                var q = Quaternion.Euler(0, i * 20f, 0);
                m.Box(q * new Vector3(0.44f, 0, 0), new Vector3(0.025f, 0.24f, 0.07f), i % 3 == 0 ? White : Rubber * 1.7f, 0.006f, q);
            }
            m.M = Matrix4x4.identity;
        }

        /// <summary>A motor out of something big: 0.8 wide, 1 high, 0.6 deep.</summary>
        static void Engine(SetMesh m)
        {
            var block = new Color(0.32f, 0.33f, 0.35f);
            m.Box(new Vector3(0, -0.05f, 0), new Vector3(0.7f, 0.56f, 0.42f), block, 0.03f);
            m.Box(new Vector3(0, -0.41f, 0), new Vector3(0.62f, 0.18f, 0.34f), Black, 0.04f);
            m.Box(new Vector3(0, 0.29f, 0), new Vector3(0.74f, 0.14f, 0.44f), Steel, 0.02f);
            m.Box(new Vector3(0, 0.41f, 0), new Vector3(0.68f, 0.12f, 0.26f), Red, 0.04f);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.25f + i * 0.17f;
                m.Turn(new Vector3(x, 0.46f, 0), new[] { (0.035f, 0f, Black), (0.03f, 0.04f, Bright), (0f, 0.04f, Bright) }, 8);
                m.Bar(new Vector3(x, 0.24f, 0.21f), new Vector3(x - 0.03f, 0.02f, 0.26f), 0.075f, Rust, 0.02f);
                m.Box(new Vector3(x, -0.08f, -0.22f), new Vector3(0.12f, 0.12f, 0.03f), Steel, 0.01f);
            }
            m.Bar(new Vector3(-0.36f, 0.0f, 0.255f), new Vector3(0.3f, 0.0f, 0.255f), 0.09f, Rust, 0.02f);
            m.M = Matrix4x4.TRS(new Vector3(0.35f, 0, 0), Quaternion.Euler(0, 0, -90f), Vector3.one);
            foreach (var (y, z, r) in new[] { (-0.22f, 0f, 0.17f), (0.12f, 0.08f, 0.11f), (0.12f, -0.14f, 0.09f) })
                m.Turn(new Vector3(-y, 0, z), new[] { (r, 0f, Black), (r, 0.015f, Bright), (r * 0.8f, 0.025f, Black), (r, 0.035f, Bright), (r, 0.048f, Bright), (r * 0.35f, 0.05f, Yellow), (0f, 0.05f, Yellow) }, 16);
            m.M = Matrix4x4.identity;
        }

        /// <summary>A mechanic's steel chest: 0.9 by 0.55 by 0.55.</summary>
        static void Toolbox(SetMesh m)
        {
            m.Box(new Vector3(0, -0.02f, 0), new Vector3(0.88f, 0.49f, 0.53f), Red * 0.85f, 0.02f);
            m.Box(new Vector3(0, 0.245f, 0), new Vector3(0.9f, 0.06f, 0.55f), Red, 0.02f);
            foreach (float s in Two)
            {
                for (int i = 0; i < 3; i++)
                {
                    m.Box(new Vector3(0, 0.13f - i * 0.15f, s * 0.266f), new Vector3(0.8f, 0.135f, 0.014f), Red * 0.7f, 0.006f);
                    m.Bar(new Vector3(-0.3f, 0.16f - i * 0.15f, s * 0.274f), new Vector3(0.3f, 0.16f - i * 0.15f, s * 0.274f), 0.02f, Bright, 0.005f);
                }
                m.Bar(new Vector3(s * 0.447f, 0.05f, -0.12f), new Vector3(s * 0.447f, 0.05f, 0.12f), 0.03f, Bright, 0.008f);
                m.Box(new Vector3(s * 0.4f, -0.265f, 0), new Vector3(0.09f, 0.02f, 0.53f), Black, 0.005f);
            }
        }

        /// <summary>0.7 across, 0.9 long, its axle along z.</summary>
        static void OilDrum(SetMesh m)
        {
            m.M = Matrix4x4.Rotate(Quaternion.Euler(90f, 0, 0));
            var c = new Color(0.05f, 0.26f, 0.68f);
            var p = new List<(float, float, Color)> { (0f, -0.42f, Rust), (0.31f, -0.42f, Rust), (0.32f, -0.45f, Steel), (0.35f, -0.45f, Steel), (0.35f, -0.42f, Steel), (0.338f, -0.41f, c) };
            foreach (var (y, k) in new[] { (-0.17f, c), (-0.09f, Yellow), (0.09f, Yellow), (0.17f, c) })
                p.AddRange(new[] { (0.338f, y - 0.015f, k == Yellow && y > 0 ? Yellow : c), (0.35f, y, k), (0.338f, y + 0.015f, k == Yellow && y < 0 ? Yellow : c) });
            p.AddRange(new[] { (0.338f, 0.41f, c), (0.35f, 0.42f, Steel), (0.35f, 0.45f, Steel), (0.32f, 0.45f, Steel), (0.31f, 0.42f, Rust), (0f, 0.42f, Rust) });
            m.Turn(Vector3.zero, p, 22);
            for (int i = 0; i < 3; i++)
                m.Box(Quaternion.Euler(0, i * 120f, 0) * new Vector3(0.342f, 0, 0), new Vector3(0.014f, 0.14f, 0.18f), Black, 0.003f, Quaternion.Euler(0, i * 120f, 0));
            m.M = Matrix4x4.identity;
        }
    }

    /// <summary>A rider's hands on the chain (drawing peers only): after the avatar has its pose, both arms reach for the handle.</summary>
    [DefaultExecutionOrder(905)]   // (after AvatarSkin, before what's worn follows the bones)
    public sealed class ChainGrip : MonoBehaviour
    {
        public PlayerBody? Body;
        /// <summary>The ball's upright half (SumoLooks); gone with the ball.</summary>
        public Transform? Chain;
        float _w;

        void LateUpdate()
        {
            if (Body == null || Body.Rig == null || Chain == null || (Body.NetFlags & 16) == 0)
            {
                _w = 0f;
                return;
            }
            _w = Mathf.MoveTowards(_w, 1f, Time.deltaTime * 3f);
            var rig = Body.Rig;
            var skin = rig.Skin;
            var hold = SumoLooks.HandsAt;
            foreach (float s in new[] { -1f, 1f })
            {
                bool l = s < 0;
                var a = skin != null ? skin.Bone(l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm) : rig.Bone(l ? "LeftArm" : "RightArm");
                var b = skin != null ? skin.Bone(l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm) : rig.Bone(l ? "LeftForeArm" : "RightForeArm");
                var c = skin != null ? skin.Bone(l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : rig.Bone(l ? "LeftHand" : "RightHand");
                if (a == null || b == null || c == null)
                    continue;
                var qa = a.rotation;
                var qb = b.rotation;
                RigIk.IkWorld(a, b, c, Chain.TransformPoint(hold + new Vector3(s * 0.1f, 0, -0.07f)), Chain.TransformDirection(new Vector3(s * 0.7f, -1f, -0.2f)), 0.02f, 0.999f);
                if (_w < 1f)
                {
                    var tb = b.rotation;
                    a.rotation = Quaternion.Slerp(qa, a.rotation, _w);
                    b.rotation = Quaternion.Slerp(qb, tb, _w);
                }
            }
        }
    }

    public sealed partial class SumoLooks
    {
        /// <summary>The handle, from the ball's middle.</summary>
        public static Vector3 HandsAt => Hold + new Vector3(0, 0.1f, 0.01f);
    }
}
