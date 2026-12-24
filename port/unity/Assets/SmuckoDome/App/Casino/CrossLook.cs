using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Bld = SmuckoDome.Game.World.Build;
using Models = SmuckoDome.Game.World.Models;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The street crossing's looks (2026-12-23; the owner's new name: JAYWALK): eight lanes of a wet city street at night under the glass, lamps and shop light on the
    /// kerbs, traffic that never stops, and a man in a trench coat with a bottle, on his way home from the bar. The cars come out of an underpass at the top, dive
    /// under the edge at the bottom, and keep their distance; in the walker's lane they brake for him, or, when the house has decided he is
    /// hit, the next one coming doesn't: it reaches him exactly at <see cref="HitT"/>. No other lane's traffic ever knows anything.
    /// Works in the street's own frame: x across (+ the far kerb), y up off it, z up the board (away from the player).
    /// </summary>
    internal sealed class CrossLook
    {
        const int Lanes = 8;
        const float LaneW = CrossTable.LaneW, WalkW = CrossTable.WalkW, Half = CrossTable.Depth * 0.5f;
        /// <summary>The walker's line over the street (cross.gd: b = 0.12, nearer the player).</summary>
        const float WalkZ = -0.12f;
        public const float HitT = 0.35f;
        const float Loop = 1.12f, CarL = 0.136f, Stop = 0.135f, DeckH = 0.078f, ManH = 0.158f;
        /// <summary>How high the lane multipliers lie: on the underpass's deck.</summary>
        public const float TextH = DeckH + 0.004f;

        sealed class Car
        {
            public Transform T = null!;
            public GameObject? Lights;
            public int Lane;
            /// <summary>Along its lane (its own direction), 0 = level with the walker; and its speed.</summary>
            public float S, V;
        }

        readonly Transform _root;
        readonly List<Car> _cars = new List<Car>();
        readonly MiniFigure _man;
        readonly Transform _stars, _own;
        readonly Renderer _next;
        readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        int _lane = -1, _from = -1;
        float _go = 1f, _clock, _phase, _shrink = 1f, _hitV;
        Vector3 _pos, _start;
        Car? _hit;
        bool _made, _back;

        static float LaneX(int k) => k < 0 ? -(Lanes * LaneW + WalkW) * 0.5f : k >= Lanes ? (Lanes * LaneW + WalkW) * 0.5f : (k + 0.5f - Lanes * 0.5f) * LaneW;
        static float Dir(int lane) => lane % 2 == 0 ? -1f : 1f;   // (even lanes come down to the player)
        static float Cruise(int lane) => 0.24f + 0.045f * (lane * 5 % 4);
        static Vector3 Stand(int lane) => new Vector3(LaneX(lane), lane < 0 || lane >= Lanes ? 0.032f : 0.007f, WalkZ);

        public CrossLook(Transform m, Vector3 at, Quaternion rot)
        {
            _root = new GameObject("cross street").transform;
            _root.SetParent(m, false);
            _root.localPosition = at;
            _root.localRotation = rot;
            City();
            var models = new[] { "sentai/car_a", "sentai/car_b", "sentai/car_c" };
            var paint = new[] { new Color(0.45f, 0.03f, 0.04f), new Color(0.04f, 0.14f, 0.32f), new Color(0.70f, 0.42f, 0.04f), new Color(0.05f, 0.05f, 0.06f), new Color(0.55f, 0.55f, 0.52f) };
            for (int k = 0; k < Lanes; k++)
                for (int j = 0; j < 2; j++)
                {
                    int i = k * 2 + j;
                    var c = new Car { Lane = k, S = -Loop * 0.5f + j * Loop * 0.5f + k * 0.17f % (Loop * 0.5f), V = Cruise(k) };
                    c.T = MakeCar(models[(i * 5 + k) % 3], paint[(i * 3 + k) % 5]);
                    c.Lights = c.T.Find(LightsName)?.gameObject;
                    _cars.Add(c);
                    Place(c);
                }
            _man = new MiniFigure(_root, "cross walker", MiniFigure.Kind.Walker, ManH);
            _pos = _start = Stand(-1);
            // the light on the lane he'd step into next
            var pad = new WingPile();
            pad.Pool(WingMats.Glow, Vector3.zero, new Vector3(LaneW * 0.62f, 0, 0), new Vector3(0, 0, 0.13f), new Color(1f, 0.72f, 0.25f, 0.30f));
            _next = pad.Put(_root, "cross next").GetComponent<Renderer>();
            _next.gameObject.SetActive(false);
            var st = new WingPile();
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 0.4f;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.042f;
                for (int q = 0; q < 2; q++)
                {
                    var e = q == 0 ? Vector3.right : Vector3.forward;
                    st.Quad(WingMats.Lum, c - Vector3.up * 0.012f, c + e * 0.0045f, c + Vector3.up * 0.012f, c - e * 0.0045f, Vector3.Cross(e, Vector3.up), new Color(1.6f, 1.15f, 0.35f));
                    st.Quad(WingMats.Lum, c - Vector3.up * 0.012f, c + e * 0.0045f, c + Vector3.up * 0.012f, c - e * 0.0045f, -Vector3.Cross(e, Vector3.up), new Color(1.6f, 1.15f, 0.35f));
                }
            }
            // a street lamp's worth of light that goes with him, so one never loses him among the cars
            var own = new WingPile();
            own.Pool(WingMats.Glow, new Vector3(0, 0.003f, 0), new Vector3(0.085f, 0, 0), new Vector3(0, 0, 0.085f), new Color(1f, 0.85f, 0.6f, 0.40f));
            _own = own.Put(_root, "cross his light").transform;
            _stars = st.Put(_root, "cross stars").transform;
            _stars.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ the street

        void City()
        {
            var p = new WingPile();
            var paint = WingMats.Paint;
            var lum = WingMats.Lum;
            var glow = WingMats.Glow;
            float w = Lanes * LaneW, hw = w * 0.5f, full = hw + WalkW;
            var tar = SmuckoDome.Game.World.Mats.Lit(new Color(0.055f, 0.058f, 0.070f), "cross tarmac");
            tar.SetFloat("_Smoothness", 0.52f);   // (rain on it)
            p.Box(tar, new Vector3(w, 0.012f, Half * 2f + 0.10f), new Vector3(0, -0.006f, 0), Color.white, null, 0.001f);
            // lane lines (a double yellow in the middle), the crossing's bars
            for (int k = 1; k < Lanes; k++)
            {
                float x = -hw + k * LaneW;
                if (k == Lanes / 2)
                    foreach (float s in new[] { -0.006f, 0.006f })
                        Flat(p, x + s, 0.02f, 0.0045f, Half * 1.7f, new Color(0.62f, 0.42f, 0.08f));
                else
                    for (int j = 0; j < 6; j++)
                        Flat(p, x, -0.32f + j * 0.125f, 0.006f, 0.062f, new Color(0.26f, 0.255f, 0.235f));
            }
            for (int k = 0; k < Lanes * 3; k++)
                Flat(p, -hw + (k + 0.5f) * LaneW / 3f, WalkZ, 0.026f, 0.115f, new Color(0.22f, 0.215f, 0.20f));
            // the kerbs: paving in slabs, a stone edge, a gutter's shine
            for (int side = -1; side <= 1; side += 2)
            {
                float x0 = side * (hw + WalkW * 0.5f);
                p.Box(paint, new Vector3(0.016f, 0.034f, Half * 2f + 0.06f), new Vector3(side * (hw + 0.006f), 0.013f, 0), new Color(0.20f, 0.195f, 0.185f), null, 0.004f);
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 9; j++)
                    {
                        float shade = 0.105f + 0.03f * ((i * 3 + j * 5) % 4) / 3f;
                        p.Box(paint, new Vector3(0.089f, 0.030f, 0.088f), new Vector3(side * (hw + 0.060f + i * 0.092f), 0.013f, -0.364f + j * 0.091f), new Color(shade, shade * 0.98f, shade * 0.95f), null, 0.003f);
                    }
                p.Pool(glow, new Vector3(side * (hw - 0.02f), 0.002f, 0.05f), new Vector3(0.05f, 0, 0), new Vector3(0, 0, 0.36f), side < 0 ? new Color(0.15f, 0.5f, 0.6f, 0.22f) : new Color(0.8f, 0.2f, 0.35f, 0.25f));
            }
            // street lamps leaning over the road, their light on it
            foreach (var (x, z) in new[] { (-1f, 0.20f), (1f, 0.20f), (-1f, -0.27f), (1f, -0.27f) })
            {
                var foot = new Vector3(x * (hw + 0.035f), 0.028f, z);
                var top = foot + new Vector3(0, 0.205f, 0);
                var iron = new Color(0.07f, 0.10f, 0.09f);
                p.Lathe(paint, new[] { new V2(0.013f, 0), new V2(0.013f, 0.012f), new V2(0.006f, 0.03f), new V2(0.0042f, 0.20f) }, foot, iron, null, 10);
                p.Tube(paint, new[] { top - Vector3.up * 0.01f, top + new Vector3(-x * 0.006f, 0.012f, 0), top + new Vector3(-x * 0.03f, 0.020f, 0), top + new Vector3(-x * 0.062f, 0.014f, 0) }, 0.004f, iron, 6);
                var head = top + new Vector3(-x * 0.066f, 0.008f, 0);
                p.Lathe(paint, new[] { new V2(0.020f, 0), new V2(0.017f, 0.008f), new V2(0.006f, 0.014f), new V2(0, 0.015f) }, head, iron, null, 12);
                p.Ball(lum, 0.0125f, head, new Color(2.4f, 1.7f, 0.9f), new Vector3(1f, 0.5f, 1f), 10);
                p.Pool(glow, new Vector3(head.x, 0.0025f, z), new Vector3(0.21f, 0, 0), new Vector3(0, 0, 0.17f), new Color(1f, 0.62f, 0.26f, 0.30f));
                p.Pool(glow, new Vector3(foot.x + x * 0.04f, 0.0295f, z), new Vector3(0.09f, 0, 0), new Vector3(0, 0, 0.13f), new Color(1f, 0.66f, 0.30f, 0.35f));
            }
            // on the near kerb: a letter box, a hydrant; on the far one: a news stand and a bin
            float near = -hw - 0.13f, far = hw + 0.13f;
            p.Lathe(paint, new[] { new V2(0.020f, 0), new V2(0.020f, 0.05f), new V2(0.021f, 0.055f), new V2(0.014f, 0.066f), new V2(0, 0.069f) }, new Vector3(near, 0.028f, 0.09f), new Color(0.40f, 0.03f, 0.03f), null, 14);
            p.Lathe(paint, new[] { new V2(0.012f, 0), new V2(0.012f, 0.006f), new V2(0.009f, 0.008f), new V2(0.009f, 0.030f), new V2(0.011f, 0.032f), new V2(0.006f, 0.040f), new V2(0, 0.041f) }, new Vector3(near + 0.06f, 0.028f, -0.02f), new Color(0.65f, 0.35f, 0.03f), null, 12);
            p.Box(paint, new Vector3(0.10f, 0.075f, 0.12f), new Vector3(far + 0.012f, 0.066f, 0.06f), new Color(0.03f, 0.08f, 0.06f), null, 0.005f);
            p.Box(paint, new Vector3(0.135f, 0.010f, 0.145f), new Vector3(far + 0.002f, 0.108f, 0.06f), new Color(0.05f, 0.13f, 0.09f), Quaternion.Euler(0, 0, 6f), 0.003f);
            p.Quad(lum, new Vector3(far - 0.0395f, 0.052f, 0.015f), new Vector3(far - 0.0395f, 0.052f, 0.105f), new Vector3(far - 0.0395f, 0.094f, 0.105f), new Vector3(far - 0.0395f, 0.094f, 0.015f), Vector3.left, new Color(1.5f, 1.0f, 0.45f));
            p.Pool(glow, new Vector3(far - 0.06f, 0.0295f, 0.06f), new Vector3(0.07f, 0, 0), new Vector3(0, 0, 0.09f), new Color(1f, 0.7f, 0.3f, 0.5f));
            p.Lathe(paint, new[] { new V2(0.014f, 0), new V2(0.017f, 0.038f), new V2(0.018f, 0.040f), new V2(0.013f, 0.040f), new V2(0, 0.034f) }, new Vector3(far + 0.04f, 0.028f, -0.27f), new Color(0.12f, 0.14f, 0.13f), null, 12);
            // the underpass at the top: its deck carries the lanes' numbers, dark mouths below, a railing behind
            float z0 = 0.292f, z1 = Half + 0.05f;
            p.Box(paint, new Vector3(full * 2f, 0.016f, z1 - z0), new Vector3(0, DeckH - 0.008f, (z0 + z1) * 0.5f), new Color(0.13f, 0.13f, 0.15f), null, 0.004f);
            p.Box(WingMats.Brass, new Vector3(full * 2f, 0.006f, 0.006f), new Vector3(0, DeckH - 0.006f, z0 - 0.001f), Color.white, null, 0.002f);
            for (int k = 0; k <= Lanes; k++)
                p.Box(paint, new Vector3(0.012f, DeckH - 0.016f, 0.05f), new Vector3(-hw + k * LaneW, (DeckH - 0.016f) * 0.5f, z0 + 0.028f), new Color(0.20f, 0.19f, 0.19f), null, 0.003f);
            p.Quad(WingMats.Dark, new Vector3(-hw, 0, z0 + 0.075f), new Vector3(hw, 0, z0 + 0.075f), new Vector3(hw, DeckH, z0 + 0.075f), new Vector3(-hw, DeckH, z0 + 0.075f), Vector3.back, Color.white);
            // the edge at the bottom they dive under
            p.Box(WingMats.Wood, new Vector3(full * 2f + 0.10f, 0.075f, 0.055f), new Vector3(0, 0.020f, -Half - 0.035f), Color.white, null, 0.010f);
            p.Box(WingMats.Brass, new Vector3(full * 2f + 0.10f, 0.007f, 0.018f), new Vector3(0, 0.0585f, -Half - 0.028f), Color.white, null, 0.003f);
            Skyline(p, full, z1);
            p.Put(_root, "cross city");
            WingMats.Lamp(_root, new Vector3(-0.35f, 0.42f, -0.05f), new Color(0.75f, 0.82f, 1f), 0.10f, 0.85f);
            WingMats.Lamp(_root, new Vector3(0.40f, 0.40f, -0.12f), new Color(1f, 0.78f, 0.52f), 0.10f, 0.85f);
        }

        static void Flat(WingPile p, float x, float z, float w, float l, Color c)
        {
            const float y = 0.0012f;
            p.Quad(WingMats.Paint, new Vector3(x - w * 0.5f, y, z - l * 0.5f), new Vector3(x + w * 0.5f, y, z - l * 0.5f), new Vector3(x + w * 0.5f, y, z + l * 0.5f), new Vector3(x - w * 0.5f, y, z + l * 0.5f), Vector3.up, c);
        }

        /// <summary>The blocks behind the underpass, their windows lit here and there.</summary>
        static void Skyline(WingPile p, float full, float z)
        {
            var r = new System.Random(11);
            float x = -full;
            while (x < full - 0.05f)
            {
                float w = Mathf.Min(0.09f + (float)r.NextDouble() * 0.10f, full - x), h = 0.115f + (float)r.NextDouble() * 0.075f, d = 0.03f + (float)r.NextDouble() * 0.03f;
                float t = 0.05f + (float)r.NextDouble() * 0.04f;
                var c = new Color(t * 1.05f, t * 0.95f, t * 1.25f);
                p.Box(WingMats.Paint, new Vector3(w - 0.004f, h, d), new Vector3(x + w * 0.5f, h * 0.5f, z + 0.045f - d * 0.5f), c, null, 0.003f);
                p.Box(WingMats.Paint, new Vector3(w * 0.4f, 0.014f, d * 0.6f), new Vector3(x + w * 0.4f, h + 0.006f, z + 0.045f - d * 0.5f), c * 0.8f, null, 0.002f);
                int nx = Mathf.Max(2, (int)(w / 0.021f)), ny = (int)((h - DeckH - 0.012f) / 0.022f);
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < ny; j++)
                    {
                        double q = r.NextDouble();
                        if (q < 0.42)
                            continue;
                        var lc = q < 0.86 ? new Color(1.25f, 0.82f, 0.36f) : q < 0.95 ? new Color(0.55f, 0.85f, 1.1f) : new Color(1.2f, 0.35f, 0.5f);
                        lc *= 0.45f + 0.55f * (float)r.NextDouble();
                        lc.a = 1f;
                        float wx = x + (i + 0.5f) * w / nx, wy = DeckH + 0.018f + j * 0.022f, zz = z + 0.045f - d - 0.0008f;
                        p.Quad(WingMats.Lum, new Vector3(wx - 0.0052f, wy - 0.006f, zz), new Vector3(wx + 0.0052f, wy - 0.006f, zz), new Vector3(wx + 0.0052f, wy + 0.006f, zz), new Vector3(wx - 0.0052f, wy + 0.006f, zz), Vector3.back, lc);
                    }
                x += w;
            }
        }

        // ------------------------------------------------------------------ the cars

        /// <summary>A car CarL long pointing along +Z: the pack's, in one mesh; or ours. With its lights.</summary>
        Transform MakeCar(string model, Color col)
        {
            var t = new GameObject("cross car").transform;
            t.SetParent(_root, false);
            var g = Models.Place(t, model, Vector3.zero, Quaternion.identity, new Vector3(0, 0, CarL), false);
            float w = 0.068f, h = 0.05f;
            if (g != null)
            {
                foreach (var c in g.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.Destroy(c);
                var s = Models.SizeOf(model) * (CarL / Mathf.Max(0.01f, Models.SizeOf(model).z));
                w = s.x;
                h = s.y;
                One(g, model);
            }
            else
                Own(t, col);
            var p = new WingPile();
            foreach (float s in new[] { -1f, 1f })
            {
                p.Ball(WingMats.Lum, 0.0048f, new Vector3(s * w * 0.33f, h * 0.42f, CarL * 0.5f - 0.003f), new Color(1.9f, 1.7f, 1.2f), new Vector3(1.2f, 0.8f, 0.5f), 8);
                p.Ball(WingMats.Lum, 0.0052f, new Vector3(s * w * 0.35f, h * 0.45f, -CarL * 0.5f + 0.002f), new Color(1.7f, 0.05f, 0.04f), new Vector3(1.4f, 0.7f, 0.4f), 8);
            }
            Beam(p, w);
            p.Pool(WingMats.Glow, new Vector3(0, 0.0016f, -CarL * 0.5f - 0.004f), new Vector3(0.034f, 0, 0), new Vector3(0, 0, 0.026f), new Color(0.9f, 0.04f, 0.03f, 0.34f), 14);
            p.Put(t, LightsName);
            return t;
        }

        const string LightsName = "cross car lights";

        /// <summary>The headlights on the wet road: from the bumper out, widening, brightest at the car and gone at the far end and the sides.</summary>
        static void Beam(WingPile p, float w)
        {
            const int Nx = 8, Nz = 7;
            const float len = 0.105f;
            var id = new int[Nx + 1, Nz + 1];
            for (int i = 0; i <= Nx; i++)
                for (int j = 0; j <= Nz; j++)
                {
                    float u = i / (float)Nx * 2f - 1f, v = j / (float)Nz;
                    float half = Mathf.Lerp(w * 0.42f, 0.062f, v), two = 0.55f + 0.45f * Mathf.Cos((Mathf.Abs(u) - 0.45f) * 3.1f);   // (two lamps, one beam)
                    float a = 0.34f * Mathf.Pow(1f - v, 1.6f) * (1f - u * u) * two;
                    id[i, j] = p.Vert(new Vector3(u * half, 0.0016f, CarL * 0.5f - 0.004f + v * len), Vector3.up, new Color(1f, 0.86f, 0.56f, a));
                }
            for (int i = 0; i < Nx; i++)
                for (int j = 0; j < Nz; j++)
                {
                    p.Tri(WingMats.Glow, id[i, j], id[i, j + 1], id[i + 1, j + 1]);
                    p.Tri(WingMats.Glow, id[i, j], id[i + 1, j + 1], id[i + 1, j]);
                }
        }

        static readonly Dictionary<string, (Mesh M, Material[] Mats, Matrix4x4 At)> _one = new Dictionary<string, (Mesh, Material[], Matrix4x4)>();

        /// <summary>The model's body and wheels as one mesh (when they can be read; otherwise it stays as it is).</summary>
        static void One(GameObject g, string model)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = ShadowCastingMode.Off;
            if (!_one.TryGetValue(model, out var o) || o.M == null)
            {
                var by = new List<(Material M, List<CombineInstance> L)>();
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    var ms = mf.sharedMesh;
                    if (r == null || ms == null)
                        continue;
                    if (!ms.isReadable)
                        return;
                    for (int i = 0; i < ms.subMeshCount; i++)
                    {
                        var mat = r.sharedMaterials[Mathf.Min(i, r.sharedMaterials.Length - 1)];
                        int k = by.FindIndex(x => x.M == mat);
                        if (k < 0)
                        {
                            k = by.Count;
                            by.Add((mat, new List<CombineInstance>()));
                        }
                        by[k].L.Add(new CombineInstance { mesh = ms, subMeshIndex = i, transform = g.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                    }
                }
                if (by.Count == 0)
                    return;
                var parts = new CombineInstance[by.Count];
                var mats = new Material[by.Count];
                for (int i = 0; i < parts.Length; i++)
                {
                    var one = new Mesh { indexFormat = IndexFormat.UInt32 };
                    one.CombineMeshes(by[i].L.ToArray(), true, true);
                    parts[i] = new CombineInstance { mesh = one, transform = Matrix4x4.identity };
                    mats[i] = by[i].M;
                }
                var all = new Mesh { name = "cross " + model, indexFormat = IndexFormat.UInt32 };
                all.CombineMeshes(parts, false, false);
                foreach (var q in parts)
                    UnityEngine.Object.Destroy(q.mesh);
                _one[model] = o = (all, mats, Matrix4x4.identity);
            }
            for (int i = g.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(g.transform.GetChild(i).gameObject);
            var n = new GameObject("cross car body");
            n.transform.SetParent(g.transform, false);
            n.AddComponent<MeshFilter>().sharedMesh = o.M;
            var mr = n.AddComponent<MeshRenderer>();
            mr.sharedMaterials = o.Mats;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Without the pack: a saloon of our own.</summary>
        static void Own(Transform t, Color col)
        {
            var p = new WingPile();
            var m = WingMats.Paint;
            var glass = new Color(0.03f, 0.04f, 0.06f);
            p.Box(m, new Vector3(0.066f, 0.020f, CarL), new Vector3(0, 0.021f, 0), col, null, 0.007f);
            p.Box(m, new Vector3(0.056f, 0.018f, 0.075f), new Vector3(0, 0.038f, -0.008f), glass, null, 0.008f);
            p.Box(m, new Vector3(0.052f, 0.005f, 0.054f), new Vector3(0, 0.048f, -0.009f), col, null, 0.002f);
            foreach (float x in new[] { -0.031f, 0.031f })
                foreach (float z in new[] { -0.047f, 0.047f })
                    p.Rod(m, new Vector3(x - 0.005f, 0.0125f, z), new Vector3(x + 0.005f, 0.0125f, z), 0.0125f, 0.0125f, new Color(0.02f, 0.02f, 0.02f), 14);
            p.Put(t, "cross car body");
        }

        void Place(Car c)
        {
            float d = Dir(c.Lane), z = WalkZ + c.S * d, y = 0.001f, tip = 0f;
            float over = Mathf.Abs(z) - 0.285f;
            if (over > 0f)
            {
                y -= over * 1.25f;   // (down the ramp, under the road)
                tip = Mathf.Min(1f, over / 0.05f) * 46f * Mathf.Sign(z) * d;
            }
            bool on = Mathf.Abs(z) < 0.372f;   // (out of sight under the edge: the loop's far ends)
            if (c.T.gameObject.activeSelf != on)
                c.T.gameObject.SetActive(on);
            bool lit = Mathf.Abs(z) < 0.30f;   // (on the ramp they shine into the road)
            if (c.Lights != null && c.Lights.activeSelf != lit)
                c.Lights.SetActive(lit);
            c.T.localPosition = new Vector3(LaneX(c.Lane), y, z);
            c.T.localRotation = Quaternion.Euler(tip, d > 0 ? 0f : 180f, 0);
        }

        void Traffic(float dt, bool lying)
        {
            for (int i = 0; i < _cars.Count; i++)
            {
                var c = _cars[i];
                if (c == _hit)
                    continue;
                float want = Cruise(c.Lane);
                // the car ahead of it in the lane
                foreach (var o in _cars)
                    if (o != c && o.Lane == c.Lane)
                    {
                        float gap = Mathf.Repeat(o.S - c.S, Loop);
                        want = Mathf.Min(want, Mathf.Max(0f, (gap - CarL - 0.05f) * 5f));
                    }
                // and the man
                if (c.Lane == _lane || (_go < 1f && c.Lane == _from))
                {
                    if (c.S > -Stop + 0.02f && c.S < Stop)
                        want = 1.15f;   // (already on him: out of the way)
                    else if (c.S <= -Stop + 0.02f)
                        want = Mathf.Min(want, Mathf.Max(0f, (-Stop - c.S) * 5f));
                }
                c.V = want < c.V ? Mathf.Max(want, c.V - 9f * dt) : Mathf.Min(want, c.V + (want > 1f ? 14f : 0.5f) * dt);
                float s = c.S + c.V * dt;
                if ((c.Lane == _lane) && c.S <= -Stop + 0.02f && s > -Stop + 0.02f)
                    s = Mathf.Max(c.S, -Stop + 0.02f);
                c.S = s > Loop * 0.5f ? s - Loop : s;
                Place(c);
            }
        }

        // ------------------------------------------------------------------ a frame

        /// <summary>He made it: over to the far kerb (the table's own lane stays at the last one it was sent).</summary>
        public void Made() => _made = true;

        /// <summary>One drawn frame. lane: where he stands (-1 the near kerb); bonkT: seconds into being hit (-1: no); live: a round is on;
        /// next: the lane a STEP would cross.</summary>
        public void Tick(double dt, int lane, double bonkT, bool live, int next)
        {
            float d = Mathf.Min((float)dt, 0.1f);
            _clock += d;
            if (live)
                _made = false;
            else if (_made)
            {
                if (lane >= 0)
                    lane = Lanes;
                else
                    _made = false;
            }
            bool hit = bonkT >= 0.0;
            if (lane != _lane)
            {
                _from = _lane;
                _lane = lane;
                _start = _pos;
                _go = 0f;
                _back = lane < _from;   // (back to the start: not on foot through the traffic)
            }
            if (hit && _hit == null && bonkT < HitT)
            {
                // the next one coming doesn't brake: from where it is, at a steady speed, it's there at HitT
                foreach (var c in _cars)
                    if (c.Lane == _lane && c.S < -CarL * 0.75f && (_hit == null || c.S > _hit.S))
                        _hit = c;
                if (_hit == null)
                    foreach (var c in _cars)
                        if (c.Lane == _lane && (_hit == null || c.S > _hit.S))
                            _hit = c;
                if (_hit != null)
                {
                    if (_hit.S > -CarL * 0.75f)
                        _hit.S = -Loop * 0.5f;
                    _hitV = (-CarL * 0.5f - 0.012f - _hit.S) / Mathf.Max(0.02f, HitT - (float)bonkT);
                }
            }
            if (_hit != null)
            {
                if (!hit)
                {
                    _hit.V = 0.05f;
                    _hit = null;
                }
                else
                {
                    float end = -CarL * 0.5f - 0.012f;
                    if (bonkT < HitT)
                        _hit.S = Mathf.Min(end, end - _hitV * (HitT - (float)bonkT));
                    else
                        _hit.S = end + 0.055f * (1f - Mathf.Exp(-9f * ((float)bonkT - HitT)));   // (on the brakes)
                    Place(_hit);
                }
            }
            Traffic(d, hit);
            Man(d, hit ? (float)bonkT : -1f);
            bool show = live && !hit && next >= 0 && next < Lanes && _go >= 1f;
            if (_next.gameObject.activeSelf != show)
                _next.gameObject.SetActive(show);
            if (show)
            {
                _next.transform.localPosition = new Vector3(LaneX(next), 0.0022f, WalkZ);
                float k = SmuckoDome.Game.Feel.Flashing.Reduced ? 0.95f : 0.75f + 0.25f * Mathf.Sin(_clock * 3f);
                _mpb.SetColor("_BaseColor", new Color(k, k, k, 1f));
                _next.SetPropertyBlock(_mpb);
            }
        }

        void Man(float d, float bonk)
        {
            var to = Stand(_lane);
            var stand = MiniFigure.Tipsy(_clock);
            float yaw = 152f, size = 1f;
            var pose = stand;
            if (_go < 1f)
            {
                _go = Mathf.Min(1f, _go + d / 0.30f);
                if (_back)
                {
                    // he's gone here and back at the kerb there
                    size = Mathf.Abs(1f - 2f * _go);
                    _pos = _go < 0.5f ? _start : to;
                }
                else
                {
                    float e = Mathf.SmoothStep(0, 1, _go);
                    _phase = _go * 1.0f;
                    _pos = Vector3.Lerp(_start, to, e);
                    pose = MiniFigure.Pose.Mix(stand, MiniFigure.Walk(_phase), Mathf.Clamp01(Mathf.Min(_go, 1f - _go) * 5f));
                    yaw = Mathf.Lerp(152f, 90f, Mathf.Clamp01(Mathf.Min(_go, 1f - _go) * 6f));
                }
            }
            else
                _pos = to;
            _shrink = size;
            var rot = Quaternion.Euler(Mathf.Sin(_clock * 0.9f) * 2.5f, yaw, Mathf.Sin(_clock * 0.7f) * 3.5f);
            var at = _pos;
            bool stars = false;
            if (bonk >= HitT)
            {
                // thrown the way the car was going, one smooth arc, and down on his back
                float dir = Dir(Mathf.Clamp(_lane, 0, Lanes - 1)), t = bonk - HitT, u = Mathf.Clamp01(t / 0.62f);
                float reach = dir > 0 ? 0.20f : 0.17f;
                at = to + new Vector3(0, Mathf.Sin(u * Mathf.PI) * 0.15f + 0.012f * u, dir * reach * (1f - (1f - u) * (1f - u)));
                rot = Quaternion.Euler(0, Mathf.Lerp(90f, dir > 0 ? 14f : 166f, Mathf.SmoothStep(0, 1, u)), 0);
                rot = Quaternion.AngleAxis(-dir * 90f * Mathf.SmoothStep(0, 1, u), Vector3.right) * rot;
                // (his middle, not his feet, is what flies)
                at += new Vector3(0, 0.07f, 0) - rot * new Vector3(0, 0.07f, 0) + new Vector3(0, -0.061f * u, 0);
                pose = MiniFigure.Pose.Mix(MiniFigure.Falling, MiniFigure.Flat, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.35f) / 0.4f)));
                stars = t > 0.75f;
                if (stars)
                {
                    _stars.localPosition = at + rot * new Vector3(0, 0.142f, 0) + new Vector3(0, 0.040f, 0);
                    _stars.localRotation = Quaternion.Euler(0, _clock * 110f, 0);
                }
            }
            if (_stars.gameObject.activeSelf != stars)
                _stars.gameObject.SetActive(stars);
            _own.localPosition = new Vector3(at.x, _pos.y - 0.003f, at.z);
            _man.T.localPosition = at;
            _man.T.localRotation = rot;
            _man.T.localScale = Vector3.one * (ManH * Mathf.Max(0.001f, _shrink));
            _man.Set(pose);
        }
    }
}
