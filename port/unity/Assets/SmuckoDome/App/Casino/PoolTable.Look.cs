using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using PS = SmuckoDome.Core.Casino.PoolTableShape;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What the pool table looks like in play: the pack's table (or a plain one of the same shape), sixteen balls of our own that turn as
    /// they roll and drop into the pockets, the troughs along the rails where each side's potted balls line up, the glass studs in
    /// the rails that burn down with the shooter's time, a faint ring of light under the balls you may hit, a short aiming line, the cue in
    /// the shooter's hands, and the little cue ball with a chalk mark where the tip will meet it.
    /// </summary>
    public sealed partial class PoolTable
    {
        readonly GameObject?[] _ball = new GameObject?[PoolSim.N];
        readonly Quaternion[] _turn = new Quaternion[PoolSim.N];
        readonly GameObject?[] _ring = new GameObject?[PoolSim.N];
        /// <summary>A potted ball on its way down: seconds since, from where, the pocket (-1: none).</summary>
        readonly (float T, Vector3 From, Vector3 V, int Pocket)[] _fall = new (float, Vector3, Vector3, int)[PoolSim.N];
        readonly List<int> _tray0 = new List<int>(), _tray1 = new List<int>();
        readonly List<(Renderer R, float At)> _studs = new List<(Renderer, float)>();
        Material? _studOn, _studOff, _studThem, _lineMat, _ringMat;
        readonly List<GameObject> _decor = new List<GameObject>();
        GameObject? _cue, _line, _line2, _ghost, _tip, _tipDot;
        GameObject? _lamp;
        readonly List<Renderer> _lampR = new List<Renderer>();
        AudioSource? _rolling;
        bool _rollTried;
        /// <summary>The cue as it lies now, tip and butt (world, Unity), and where the front hand makes its bridge (labs, the pose).</summary>
        public Vector3 CueTip, CueButt, Bridge;
        public bool CueShown;
        const float CueLen = 1.47f, LampAt = 1.78f;

        void BuildLook()
        {
            for (int i = 0; i < PoolSim.N; i++)
            {
                _turn[i] = UnityEngine.Random.rotationUniform;
                _fall[i].Pocket = -1;
            }
            // (a rack to look at until somebody plays)
            uint x = 7;
            C.Sim.Rack(() => { x = x * 1664525 + 1013904223; return (x >> 8) / 16777216.0; });
            if (!Bld.Draws)
                return;
            var mid = L.At(CasinoRoom.PoolAt);
            var outline = new List<GameObject?>();
            var table = TableModel();
            outline.Add(table);
            var tex = Resources.Load<Texture2D>("Lounge/pool_balls");
            var bm = Mats.Lit(Color.white, "pool balls");
            bm.mainTexture = tex;
            bm.SetFloat("_Smoothness", 0.93f);
            _ringMat = Mats.Unlit(new Color(1f, 0.8f, 0.45f, 0.4f), "pool ring", true, true);
            for (int i = 0; i < PoolSim.N; i++)
            {
                var g = new GameObject("poolball" + i);
                g.transform.SetParent(Root, false);
                g.transform.localScale = Vector3.one * (float)PS.R;
                g.AddComponent<MeshFilter>().sharedMesh = BallMesh(i);
                g.AddComponent<MeshRenderer>().sharedMaterial = bm;
                _ball[i] = g;
                if (i > 0)
                    _ring[i] = Flat("ring" + i, RingMesh(1.02f, 1.22f), _ringMat, (float)PS.R);
            }
            // the troughs under the long rails' outside: dark wood, a brass lip (west: place 0's balls, east: place 1's)
            foreach (float s in new[] { -1f, 1f })
            {
                var c = mid + new Vec3(s * (OutX + 0.038f), Cloth - 0.035f, 0.42f);
                CasinoRoom.Shade(CasinoRoom.VBox(Root, new Vec3(0.076f, 0.012f, 1.0f), c - Vec3.UnitY * 0.02f, new Rgba(0.13f, 0.05f, 0.03f)), 0.4f);
                CasinoRoom.Shade(CasinoRoom.VBox(Root, new Vec3(0.008f, 0.03f, 1.0f), c + new Vec3(s * 0.036f, -0.005f, 0), new Rgba(0.6f, 0.43f, 0.2f)), 0.3f, 0.85f);
                foreach (float e in new[] { -1f, 1f })
                    CasinoRoom.Shade(CasinoRoom.VBox(Root, new Vec3(0.076f, 0.03f, 0.008f), c + new Vec3(0, -0.005f, e * 0.5f), new Rgba(0.6f, 0.43f, 0.2f)), 0.3f, 0.85f);
            }
            // the clock: little glass studs let into the rails' tops
            _studOn = Mats.Glowing(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.42f, 0.1f) * 1.5f, "stud lit");
            _studThem = Mats.Glowing(new Color(0.55f, 0.07f, 0.06f), new Color(0.5f, 0.03f, 0.02f) * 1.0f, "stud theirs");
            _studOff = Mats.Lit(new Color(0.07f, 0.04f, 0.035f), "stud dark");
            _studOff.SetFloat("_Smoothness", 0.85f);
            void Stud(Vec3 at, float u)
            {
                var g = CasinoRoom.Ball(Root, 0.0062f, at, new Rgba(0.07f, 0.04f, 0.035f), 0.5f);
                if (g == null)
                    return;
                g.GetComponent<Renderer>().sharedMaterial = _studOff;
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                _studs.Add((g.GetComponent<Renderer>(), u));
            }
            const int Nl = 15, Ne = 7;
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < Nl; k++)
                    Stud(mid + new Vec3(s * (OutX - 0.018f), Cloth + RailUp, (k - (Nl - 1) * 0.5f) * 0.145f), (k + 0.5f) / Nl);
                for (int k = 0; k < Ne; k++)
                    Stud(mid + new Vec3((k - (Ne - 1) * 0.5f) * 0.145f, Cloth + RailUp, s * (OutY - 0.018f)), (k + 0.5f) / Ne);
            }
            _lineMat = Mats.Unlit(new Color(0.95f, 0.9f, 0.75f, 0.32f), "pool line", true);
            _line = Flat("aim", Quad(), _lineMat, 1f);
            _line2 = Flat("aim2", Quad(), _lineMat, 1f);
            _ghost = Flat("ghost", RingMesh(0.94f, 1f), _lineMat, (float)PS.R);
            _cue = CueMesh(Root, "cue_in_hand");
            _cue.SetActive(false);
            _tip = new GameObject("tip_picture");
            _tip.transform.SetParent(Root, false);
            var pm = Mats.Unlit(Color.white, "tip ball");
            pm.mainTexture = Shaded();
            var pic = Mats.Prim(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(pic.GetComponent<Collider>());
            pic.transform.SetParent(_tip.transform, false);
            Mats.SetCutout(pm = Cut(pm));
            pic.GetComponent<Renderer>().sharedMaterial = pm;
            _tipDot = Mats.Prim(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(_tipDot.GetComponent<Collider>());
            _tipDot.transform.SetParent(_tip.transform, false);
            var dm = Mats.UnlitCutout(Color.white, "tip chalk");
            dm.mainTexture = Dot(new Color(0.16f, 0.36f, 0.62f));
            _tipDot.GetComponent<Renderer>().sharedMaterial = dm;
            _tipDot.transform.localScale = Vector3.one * 0.17f;
            _tip.SetActive(false);
            Lamp();
            for (int p = 0; p < 2; p++)
                Btn.Glows[Id + "|" + Places[p]] = AimGlow.Make(Root, (mid + new Vec3(p == 0 ? -1.1f : 1.1f, 1.25f, 0)).ToUnity(), 0.5f, table);
        }

        static Material Cut(Material m)
        {
            var c = Mats.UnlitCutout(Color.white, m.name);
            c.mainTexture = m.mainTexture;
            return c;
        }

        /// <summary>The pack's table at the size the simulation knows (its own balls and cues are taken off while somebody plays: ours
        /// are in their place), or a plain one of the same shape.</summary>
        GameObject TableModel()
        {
            var mid = L.At(CasinoRoom.PoolAt);
            var holder = new GameObject("pool_table");
            holder.transform.SetParent(Root, false);
            var pf = Models.Load("bar/pool_table");
            if (pf != null)
            {
                var g = UnityEngine.Object.Instantiate(pf, holder.transform, false);
                Renderer? body = null;
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                    if (HasUp(r.transform, g.transform, "pooltable"))
                        body = r;
                    else if (HasUp(r.transform, g.transform, "billiard_ball"))
                        r.gameObject.SetActive(false);
                    else if (HasUp(r.transform, g.transform, "pool_cue"))
                        _decor.Add(r.gameObject);
                if (body != null)
                {
                    float k = OutY * 2f / Mathf.Max(body.bounds.size.x, body.bounds.size.z);
                    g.transform.localScale *= k;
                    var b = body.bounds;
                    g.transform.position += mid.ToUnity() - new Vector3(b.center.x, b.min.y, b.center.z);
                    foreach (var c in _decor)
                        c.transform.SetParent(holder.transform, true);
                    return holder;
                }
                UnityEngine.Object.DestroyImmediate(g);
                _decor.Clear();
            }
            var t = holder.transform;
            var cloth = new Rgba(0.07f, 0.27f, 0.17f);
            var wood = new Rgba(0.17f, 0.065f, 0.035f);
            GameObject? Wood(Vec3 size, Vec3 at) { var g = CasinoRoom.VBox(t, size, mid + at, wood); CasinoRoom.Shade(g, 0.35f); return g; }
            float hx = (float)PS.HalfW, hy = (float)PS.HalfL, bed = Cloth;
            CasinoRoom.Shade(CasinoRoom.VBox(t, new Vec3(hx * 2 + 0.12f, 0.03f, hy * 2 + 0.12f), mid + new Vec3(0, bed - 0.015f, 0), cloth), 0.95f);
            Wood(new Vec3(OutX * 2 - 0.02f, 0.16f, OutY * 2 - 0.02f), new Vec3(0, bed - 0.11f, 0));
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float e in new[] { -1f, 1f })
                {
                    Wood(new Vec3(OutX - hx - 0.045f, RailUp + 0.02f, hy - 0.11f), new Vec3(s * (OutX + hx + 0.045f) * 0.5f, bed + RailUp * 0.5f - 0.01f, e * (hy + 0.0f) * 0.5f));
                    Wood(new Vec3(0.13f, bed - 0.18f, 0.13f), new Vec3(s * (OutX - 0.16f), (bed - 0.18f) * 0.5f, e * (OutY - 0.2f)));
                }
                Wood(new Vec3(hx * 2 - 0.12f, RailUp + 0.02f, OutY - hy - 0.045f), new Vec3(0, bed + RailUp * 0.5f - 0.01f, s * (OutY + hy + 0.045f) * 0.5f));
            }
            // the cushions themselves, cloth over rubber
            foreach (var seg in PS.Cushions)
            {
                Vec3 a = W(seg.Ax, seg.Ay), b = W(seg.Bx, seg.By), m = (a + b) * 0.5f, d = b - a;
                float len = d.Length();
                var outw = Vec3.Normalize(new Vec3(MathF.Abs(d.Z) > MathF.Abs(d.X) ? m.X - mid.X : 0.0001f, 0, MathF.Abs(d.Z) > MathF.Abs(d.X) ? 0 : m.Z - mid.Z));
                var g = CasinoRoom.VBox(t, new Vec3(0.045f, 0.02f, len + 0.004f), m + outw * 0.0225f + Vec3.UnitY * (RailUp - 0.012f), cloth, new Vec3(0, MathF.Atan2(d.X, d.Z) * 180f / MathF.PI, 0));
                CasinoRoom.Shade(g, 0.95f);
            }
            foreach (var p in PS.Pockets)
                CasinoRoom.Shade(CasinoRoom.VCyl(t, 0.058f, 0.006f, W(p.X, p.Y, 0.001), new Rgba(0.008f, 0.006f, 0.006f)), 0.95f);
            return holder;
        }

        static bool HasUp(Transform t, Transform top, string name)
        {
            for (var x = t; x != null && x != top; x = x.parent)
                if (x.name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>The green-shaded lamp, high enough to see the table under it, on its two cables; its light on the cloth.</summary>
        void Lamp()
        {
            var mid = L.At(CasinoRoom.PoolAt);
            _lamp = Bld.Model(Root, "bar/pool_lamp", mid + new Vec3(0, LampAt, 0), new Vec3(0, 0.86f, 0), 0.0);
            if (_lamp != null)
            {
                _lampR.AddRange(_lamp.GetComponentsInChildren<Renderer>());
                var b = _lampR[0].bounds;
                foreach (var r in _lampR)
                    b.Encapsulate(r.bounds);
                float top = b.max.y - mid.Y;
                if (top < CasinoRoom.LoungeCeil - 0.05f)
                    foreach (float dz in new[] { -0.354f, 0.354f })
                    {
                        var cab = CasinoRoom.VBox(Root, new Vec3(0.012f, CasinoRoom.LoungeCeil - top, 0.012f), mid + new Vec3(0, (CasinoRoom.LoungeCeil + top) * 0.5f, dz), new Rgba(0.05f, 0.05f, 0.055f));
                        CasinoRoom.Shade(cab, 0.35f, 0.6f);
                        if (cab != null)
                            _lampR.Add(cab.GetComponent<Renderer>());
                    }
                CasinoRoom.PointLight(Root, mid + new Vec3(0, top + 0.3f, 0), new Rgba(1.0f, 0.82f, 0.55f), 0.35f, 1.6f, true);   // (spill on the shade's top)
            }
            // two bulbs down its length, so the balls carry two small highlights and short shadows
            foreach (float dz in new[] { -0.5f, 0.5f })
            {
                var g = new GameObject("pool_light");
                g.transform.SetParent(Root, false);
                g.transform.localPosition = (mid + new Vec3(0, LampAt + 0.06f, dz)).ToUnity();
                g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var l = g.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.83f, 0.6f);
                l.intensity = 3.2f;
                l.range = 2.6f;
                l.spotAngle = 105f;
                l.innerSpotAngle = 60f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.75f;
                l.cullingMask = ~(1 << PlanarMirror.HiddenLayer);
            }
        }

        // ------------------------------------------------------------------ meshes and textures of our own

        /// <summary>A ball: a sphere of radius 1 wearing its cell of the sheet once round.</summary>
        static Mesh BallMesh(int ball)
        {
            const int Nu = 40, Nv = 20;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float u0 = (ball % 4) / 4f, v0 = 1f - (ball / 4 + 1) / 4f;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float a = Mathf.PI * 2f * i / Nu, b = Mathf.PI * (j / (float)Nv - 0.5f);
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)));
                    uv.Add(new Vector2(u0 + (0.002f + 0.996f * i / Nu) / 4f, v0 + (0.004f + 0.992f * j / Nv) / 4f));
                    if (i < Nu && j < Nv)
                    {
                        int k = j * (Nu + 1) + i;
                        t.AddRange(new[] { k, k + Nu + 1, k + 1, k + 1, k + Nu + 1, k + Nu + 2 });
                    }
                }
            var m = new Mesh { name = "poolball" + ball };
            m.SetVertices(v);
            m.SetNormals(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat ring round the middle, facing up.</summary>
        internal static Mesh RingMesh(float r0, float r1)
        {
            const int N = 40;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.PI * 2f * i / N;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r0);
                v.Add(d * r1);
                if (i < N)
                    t.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            }
            var m = new Mesh { name = "ring" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A strip one long (z 0..1), one wide, lying flat.</summary>
        static Mesh Quad()
        {
            var m = new Mesh { name = "strip" };
            m.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(-0.5f, 0, 1), new Vector3(0.5f, 0, 1) });
            m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        GameObject Flat(string name, Mesh m, Material mat, float scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(Root, false);
            g.transform.localScale = Vector3.one * scale;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            g.SetActive(false);
            return g;
        }

        /// <summary>A two-piece cue, its tip at the origin, the butt down -z: leather, ferrule, maple, a dark butt with wine-red points and
        /// brass rings, linen wrap.</summary>
        public static GameObject CueMesh(Transform root, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            void Part(float z0, float z1, float r0, float r1, Color c, float smooth, float metal = 0f, bool grain = false)
            {
                const int N = 18;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var t = new List<int>();
                for (int i = 0; i <= N; i++)
                {
                    float a = Mathf.PI * 2f * i / N;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    v.Add(d * r0 + Vector3.back * z0); n.Add(d);
                    v.Add(d * r1 + Vector3.back * z1); n.Add(d);
                    if (i < N)
                        t.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
                }
                foreach (var (z, r, dir) in new[] { (z0, r0, Vector3.forward), (z1, r1, Vector3.back) })
                {
                    int c0 = v.Count;
                    v.Add(Vector3.back * z + dir * (r * 0.25f)); n.Add(dir);
                    for (int i = 0; i <= N; i++)
                    {
                        float a = Mathf.PI * 2f * i / N;
                        v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -z)); n.Add(dir);
                        if (i < N)
                            t.AddRange(dir.z > 0 ? new[] { c0, c0 + 2 + i, c0 + 1 + i } : new[] { c0, c0 + 1 + i, c0 + 2 + i });
                    }
                }
                var m = new Mesh { name = "cue" };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, v.ConvertAll(q => new Vector2(Mathf.Atan2(q.y, q.x) / (Mathf.PI * 2f), q.z * 1.6f)));
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                var p = new GameObject("part");
                p.transform.SetParent(g.transform, false);
                p.AddComponent<MeshFilter>().sharedMesh = m;
                var mt = Mats.Lit(c, "cue");
                mt.SetFloat("_Smoothness", smooth);
                mt.SetFloat("_Metallic", metal);
                mt.SetFloat("_Cull", (float)CullMode.Off);
                if (grain)
                    mt.mainTexture = Grain();
                p.AddComponent<MeshRenderer>().sharedMaterial = mt;
            }
            var brass = new Color(0.72f, 0.53f, 0.25f);
            Part(0f, 0.009f, 0.0054f, 0.0062f, new Color(0.03f, 0.13f, 0.27f), 0.02f);
            Part(0.009f, 0.035f, 0.0062f, 0.0064f, new Color(0.80f, 0.77f, 0.68f), 0.75f);
            Part(0.035f, 0.0375f, 0.0066f, 0.0066f, new Color(0.04f, 0.03f, 0.03f), 0.6f);
            Part(0.0375f, 0.73f, 0.0065f, 0.0105f, new Color(0.56f, 0.37f, 0.19f), 0.62f, 0f, true);
            Part(0.73f, 0.742f, 0.0108f, 0.0109f, brass, 0.8f, 0.9f);
            Part(0.742f, 0.80f, 0.0108f, 0.0111f, new Color(0.30f, 0.03f, 0.035f), 0.75f);
            Part(0.80f, 1.02f, 0.0111f, 0.0124f, new Color(0.10f, 0.045f, 0.03f), 0.75f);
            Part(1.02f, 1.028f, 0.0126f, 0.0126f, brass, 0.8f, 0.9f);
            Part(1.028f, 1.31f, 0.0125f, 0.0136f, new Color(0.09f, 0.085f, 0.085f), 0.12f);
            Part(1.31f, 1.318f, 0.0138f, 0.0138f, brass, 0.8f, 0.9f);
            Part(1.318f, 1.445f, 0.0137f, 0.0145f, new Color(0.30f, 0.03f, 0.035f), 0.75f);
            Part(1.445f, CueLen, 0.0145f, 0.0135f, new Color(0.02f, 0.02f, 0.02f), 0.3f);
            return g;
        }

        static Texture2D? _grain;

        /// <summary>Maple, along the cue: long thin streaks, a few darker flecks.</summary>
        static Texture2D Grain()
        {
            if (_grain != null)
                return _grain;
            const int W2 = 64, H2 = 512;
            var t = new Texture2D(W2, H2, TextureFormat.RGBA32, true) { name = "maple", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            for (int x = 0; x < W2; x++)
                for (int y = 0; y < H2; y++)
                {
                    float a = Mathf.PerlinNoise(x * 0.55f, y * 0.012f), b = Mathf.PerlinNoise(x * 1.7f + 40f, y * 0.03f), f = Mathf.PerlinNoise(x * 0.9f + 9f, y * 0.11f + 3f);
                    float k = 0.72f + 0.34f * a + 0.16f * (b - 0.5f) - (f > 0.74f ? 0.22f : 0f);
                    t.SetPixel(x, y, new Color(k, k * 0.97f, k * 0.92f, 1f));
                }
            t.Apply(true);
            return _grain = t;
        }

        /// <summary>A shaded ivory ball, for the picture of the tip.</summary>
        static Texture2D Shaded()
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "tip ball", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r2 = u * u + v * v;
                    if (r2 > 0.97f) { t.SetPixel(x, y, new Color(0.3f, 0.26f, 0.2f, r2 > 0.99f ? 0f : 1f)); continue; }
                    float w = Mathf.Sqrt(1f - r2), l = 0.34f + 0.66f * Mathf.Clamp01(u * -0.35f + v * 0.55f + w * 0.75f);
                    float o = Mathf.Sqrt(r2), mark = Mathf.Abs(o - 0.52f) < 0.008f ? 0.82f : 1f;   // (how far out the tip holds)
                    if (Mathf.Min(Mathf.Abs(u), Mathf.Abs(v)) < 0.006f && o < 0.52f) mark = 0.86f;
                    t.SetPixel(x, y, new Color(0.93f * l * mark, 0.88f * l * mark, 0.76f * l * mark, 1f));
                }
            t.Apply(true);
            return t;
        }

        static Texture2D Dot(Color c)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "tip chalk", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    t.SetPixel(x, y, new Color(c.r, c.g, c.b, r < 0.92f ? 1f : 0f));
                }
            t.Apply(true);
            return t;
        }

        // ------------------------------------------------------------------ the balls

        /// <summary>The balls turn as they really spin, a step at a time.</summary>
        void Turn3(double dt)
        {
            if (_ball[0] == null)
                return;
            var s = C.Sim;
            for (int i = 0; i < PoolSim.N; i++)
            {
                if (!s.On[i] || s.Vx[i] == 0 && s.Vy[i] == 0 && s.Wz[i] == 0)
                    continue;
                // the plane's (x, y, up) is the world's (-x, z, y); Unity's mirror turns the senses round
                var w = new Vector3((float)s.Wx[i], (float)-s.Wz[i], (float)s.Wy[i]);
                float a = w.magnitude;
                if (a > 1e-4f)
                    _turn[i] = Quaternion.AngleAxis(a * (float)dt * Mathf.Rad2Deg, w / a) * _turn[i];
            }
        }

        void Launched() { }

        void Dropped(int ball, int pocket, bool quiet)
        {
            if (ball > 0)
                Tray(ball).Add(ball);
            if (quiet || _ball[ball] == null)
                return;
            var v = _ball[ball]!.transform.position - _lastAt[ball];
            _fall[ball] = (0f, _ball[ball]!.transform.position, Vector3.ClampMagnitude(v / Mathf.Max(Time.deltaTime, 1e-3f), 2.5f), pocket);
        }
        readonly Vector3[] _lastAt = new Vector3[PoolSim.N];

        /// <summary>The trough a potted ball rolls to: its side's; while the table is open, the shooter's; alone, the west one.</summary>
        List<int> Tray(int ball)
        {
            if (C.Alone || ball == 8 || C.Group0 == 0)
                return C.Alone || CShooter == 0 ? _tray0 : _tray1;
            return PoolGame.KindOf(ball) == C.Group0 ? _tray0 : _tray1;
        }

        /// <summary>The table laid out afresh: what isn't on it is in the troughs, each on its own side.</summary>
        void Laid(string why)
        {
            var had = new List<int>(_tray0);
            had.AddRange(_tray1);
            var order = new List<int>();
            foreach (int b in had)
                if (!C.Sim.On[b])
                    order.Add(b);
            for (int i = 1; i < PoolSim.N; i++)
                if (!C.Sim.On[i] && !order.Contains(i))
                    order.Add(i);
            bool in0(int b) => _tray0.Contains(b);
            var a0 = new List<int>();
            var a1 = new List<int>();
            foreach (int b in order)
            {
                bool west = C.Alone || (C.Group0 != 0 && b != 8 ? PoolGame.KindOf(b) == C.Group0 : in0(b) || !_tray1.Contains(b));
                (west ? a0 : a1).Add(b);
            }
            _tray0.Clear(); _tray0.AddRange(a0);
            _tray1.Clear(); _tray1.AddRange(a1);
            if (why == "rack")
                for (int i = 0; i < PoolSim.N; i++)
                {
                    _turn[i] = UnityEngine.Random.rotationUniform;
                    _fall[i].Pocket = -1;
                }
        }

        static Vector3 TrayAt(int side, int n)
        {
            float s = side == 0 ? -1f : 1f, pitch = (float)PS.R * 2.02f;
            return (L.At(CasinoRoom.PoolAt) + new Vec3(s * (OutX + 0.036f), Cloth - 0.035f - 0.014f + (float)PS.R, 0.42f + 0.46f - n * pitch)).ToUnity();
        }

        void ShowBalls(float dt)
        {
            for (int i = 0; i < PoolSim.N; i++)
            {
                var g = _ball[i];
                if (g == null)
                    continue;
                _lastAt[i] = g.transform.position;
                Vector3 at;
                bool on = true;
                if (C.Sim.On[i])
                {
                    at = W(C.Sim.X[i], C.Sim.Y[i], PS.R + (i == 0 && _placing && MyShot ? 0.018 : 0)).ToUnity();
                    _fall[i].Pocket = -1;
                }
                else if (_fall[i].Pocket >= 0)
                {
                    // over the lip, toward the pocket's middle, down
                    ref var f = ref _fall[i];
                    f.T += dt;
                    var p = PS.Pockets[f.Pocket];
                    var hole = W(p.X, p.Y, PS.R).ToUnity();
                    float u = Mathf.Clamp01(f.T / 0.12f);
                    var flat = Vector3.Lerp(f.From + f.V * f.T * (1f - u), hole, u * u * 0.8f);
                    at = new Vector3(flat.x, f.From.y - 0.5f * 9.81f * Mathf.Max(0f, f.T - 0.02f) * Mathf.Max(0f, f.T - 0.02f), flat.z);
                    if (f.T > 0.3f)
                        f.Pocket = -1;
                }
                else
                {
                    int k = _tray0.IndexOf(i), k1 = _tray1.IndexOf(i);
                    on = k >= 0 || k1 >= 0;
                    at = k >= 0 ? TrayAt(0, k) : k1 >= 0 ? TrayAt(1, k1) : default;
                    if (on && g.activeSelf && Vector3.Distance(g.transform.position, at) < 1.2f && g.transform.position.y < at.y + 0.03f)
                    {
                        // (rolls down the trough to its place)
                        var to = Vector3.MoveTowards(g.transform.position, at, 0.9f * dt);
                        _turn[i] = Quaternion.AngleAxis((to.z - g.transform.position.z) / (float)PS.R * Mathf.Rad2Deg, Vector3.right) * _turn[i];
                        at = to;
                    }
                }
                if (g.activeSelf != on)
                    g.SetActive(on);
                g.transform.SetPositionAndRotation(at, _turn[i]);
            }
        }

        // ------------------------------------------------------------------ every frame

        void Show(float dt)
        {
            if (_ball[0] == null)
            {
                CuePlace(dt);   // (nothing drawn: labs still ask where the cue is)
                return;
            }
            ShowBalls(dt);
            bool playing = InGame || V.Stage == DuelStage.Over;
            foreach (var d in _decor)
                if (d != null && d.activeSelf == playing)
                    d.SetActive(!playing);
            bool mine = MyShot && !_placing;
            for (int i = 1; i < PoolSim.N; i++)
            {
                bool on = MyShot && !C.Break && V.Stage == DuelStage.Play && C.Legal(C.Turn, i);
                if (_ring[i]!.activeSelf != on)
                    _ring[i]!.SetActive(on);
                if (on)
                    _ring[i]!.transform.position = W(C.Sim.X[i], C.Sim.Y[i], 0.0012).ToUnity();
            }
            AimLine(mine);
            Studs();
            CuePlace(dt);
            _cue!.SetActive(CueShown);
            if (CueShown)
                _cue.transform.SetPositionAndRotation(CueTip, Quaternion.LookRotation(CueTip - CueButt, Vector3.up));
            TipPicture(mine);
            // the lamp hangs in the way of an eye over the table: off my screen while I look down from up there
            bool over = _camOn && Casino.CamBy == Id && _camAt.Y > L.At(CasinoRoom.PoolAt).Y + LampAt - 0.12f;
            foreach (var r in _lampR)
                if (r != null && r.enabled == over)
                    r.enabled = !over;
            Roll();
        }

        void AimLine(bool mine)
        {
            bool line = false, stub = false, ghost = false;
            if (mine && _line != null)
            {
                bool money = V.Stage == DuelStage.Play && V.Riding > 0;
                float most = money ? 0.32f : 0.95f;
                var (hit, x, y) = C.Sim.FirstAlong(_ax, _ay);
                var from = W(C.Sim.X[0], C.Sim.Y[0], 0.0016).ToUnity();
                var to = W(x, y, 0.0016).ToUnity();
                float len = Vector3.Distance(from, to);
                var d = Dir(_ax, _ay).ToUnity().normalized;
                float r = (float)PS.R, end = Mathf.Min(len - (len <= most ? r : 0f), most);
                line = end > r * 1.3f;
                if (line)
                    Strip(_line, from + d * (r * 1.25f), from + d * end, 0.0028f);
                ghost = len <= most && hit > 0;
                if (ghost)
                {
                    _ghost!.transform.position = to;
                    if (!money)
                    {
                        // where that ball would start off
                        var o = W(C.Sim.X[hit], C.Sim.Y[hit], 0.0016).ToUnity();
                        var n = (o - to).normalized;
                        stub = true;
                        Strip(_line2!, o + n * (r * 1.2f), o + n * (r * 1.2f + 0.11f), 0.0028f);
                    }
                }
            }
            _line!.SetActive(line);
            _line2!.SetActive(stub);
            _ghost!.SetActive(ghost);
        }

        static void Strip(GameObject g, Vector3 a, Vector3 b, float w)
        {
            g.transform.SetPositionAndRotation(a, Quaternion.LookRotation(b - a, Vector3.up));
            g.transform.localScale = new Vector3(w, 1f, Vector3.Distance(a, b));
        }

        /// <summary>The time left, round the table: warm while it's my shot (or while I only watch), dark red while it's theirs.</summary>
        void Studs()
        {
            bool on = V.Stage == DuelStage.Play && Seen;
            float left = (float)(C.Clock / PoolGame.ShotClock);
            var lit = Mine >= 0 && Mine != CShooter ? _studThem! : _studOn!;
            foreach (var (r, u) in _studs)
            {
                var m = on && (_playing || u < left) ? lit : _studOff!;
                if (r != null && r.sharedMaterial != m)
                    r.sharedMaterial = m;
            }
        }

        /// <summary>Where the cue is: behind the cue ball along the shot, drawn back, through it on the stroke, lifted away while the balls run.</summary>
        void CuePlace(float dt)
        {
            bool aiming = InGame && Seen && !_playing && C.Winner < 0 && C.Sim.On[0] && !(C.InHand && (AtIt && Mine == CShooter ? _placing : false));
            bool stroke = _playing && _sinceStrike < 0.75f;
            CueShown = (aiming || stroke) && V.Pid[CShooter] != 0 && !V.Away[CShooter];
            if (!CueShown)
                return;
            float R = (float)PS.R;
            var d = Dir(_ax, _ay).ToUnity();
            d = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
            double bx = aiming ? C.Sim.X[0] : _cueX, by = aiming ? C.Sim.Y[0] : _cueY;
            if (aiming)
            {
                _cueX = bx;
                _cueY = by;
            }
            var ball = W(bx, by, PS.R).ToUnity();
            float back;
            float rest = 0.014f + 0.004f * Mathf.Sin(Time.time * 1.7f);
            if (aiming)
                back = rest + 0.24f * (float)_pull;
            else
            {
                // (in, through where the ball was, and a held follow-through)
                float from = rest + 0.24f * (float)(_mineShot ? _strikeFrom : 0.5);
                float u = Mathf.Clamp01(_sinceStrike / (float)Stroke);
                back = u < 1f ? Mathf.Lerp(from, 0f, u * u) : -0.11f * (1f - Mathf.Exp(-(_sinceStrike - (float)Stroke) * 14f));
            }
            float off = Mathf.Sqrt(Mathf.Max(0f, 1f - (float)(_side * _side + _up * _up)));
            var right = Vector3.Cross(Vector3.up, d);
            var tip = ball + right * ((float)_side * R) + Vector3.up * ((float)_up * R) - d * (off * R + back);
            // over the rail behind it: how far back the cushion's nose and the rail's outside are
            double sx = -_ax, sy = -_ay, l = Math.Sqrt(sx * sx + sy * sy);
            double To(double hx, double hy)
            {
                double tx = sx > 1e-6 ? (hx - bx) / sx * l : sx < -1e-6 ? (-hx - bx) / sx * l : 99, ty = sy > 1e-6 ? (hy - by) / sy * l : sy < -1e-6 ? (-hy - by) / sy * l : 99;
                return Math.Max(0.03, Math.Min(tx, ty));
            }
            float need = Cloth + RailUp + 0.016f + L.C.Y - tip.y;
            float tan = 0.035f;
            foreach (double s in new[] { To(PS.HalfW, PS.HalfL), To(OutX, OutY) })
                tan = Mathf.Max(tan, need / Mathf.Max(0.03f, (float)s - (off * R + back)));
            float ang = Mathf.Min(Mathf.Atan(tan), 32f * Mathf.Deg2Rad);
            // and over any ball that lies under it: up to 15 degrees by the butt (more, and the hands would be over my head), the rest by meeting
            // the white higher up; eased, or it would jump as I aim past a ball
            if (aiming)
            {
                const float Most = 15f * Mathf.Deg2Rad;
                float over = 0f, hop = 0f;
                for (int i = 1; i < PoolSim.N; i++)
                {
                    if (!C.Sim.On[i])
                        continue;
                    var q = W(C.Sim.X[i], C.Sim.Y[i], PS.R).ToUnity() - ball;
                    float s = -Vector3.Dot(q, d) - (off * R + back), side = Mathf.Abs(Vector3.Dot(q, right) - (float)_side * R);
                    if (s <= 0.02f || s >= CueLen || side >= R + 0.013f)
                        continue;
                    float h = ball.y + R + 0.016f - tip.y, near = Mathf.Max(0.03f, s - R * 0.5f);
                    over = Mathf.Max(over, Mathf.Min(Mathf.Atan(h / near), Most));
                    hop = Mathf.Max(hop, Mathf.Clamp(h - near * Mathf.Tan(Mathf.Max(ang, Most)), 0f, R * 0.8f));
                }
                float k = 1f - Mathf.Exp(-9f * Time.deltaTime);
                _over = Mathf.Lerp(_over, over, k);
                _hop = Mathf.Lerp(_hop, hop, k);
            }
            ang = Mathf.Max(ang, _over);
            tip += Vector3.up * _hop;
            float lift = stroke && _sinceStrike > 0.45f ? (_sinceStrike - 0.45f) * 0.35f : 0f;
            var dir = (d * Mathf.Cos(ang) - Vector3.up * Mathf.Sin(ang)).normalized;
            CueTip = tip + Vector3.up * lift;
            CueButt = CueTip - dir * CueLen;
            Bridge = ball - d * (R + 0.165f);   // (the front hand stays put on the cloth while the cue slides through it)
            float along = Vector3.Dot(Bridge - CueTip, -dir);
            Bridge = CueTip - dir * Mathf.Max(0.12f, along);
            Pose();
        }
        double _cueX, _cueY;
        float _over, _hop;

        /// <summary>The little cue ball low on the right of my view, with the chalk mark where the tip will meet it.</summary>
        void TipPicture(bool on)
        {
            on &= Casino.CamBy == Id;
            if (_tip!.activeSelf != on)
                _tip.SetActive(on);
            var cam = Casino.Session.RigImpl?.Cam;
            if (!on || cam == null)
                return;
            float z = 0.24f, h = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * z, w = h * cam.aspect, s = h * 0.24f;   // (near enough to stay clear of the cloth with my eye at its lowest)
            _tip.transform.SetPositionAndRotation(cam.transform.TransformPoint(new Vector3(w - s * 0.85f, -h + s * 0.85f, z)), cam.transform.rotation);
            _tip.transform.localScale = Vector3.one * s;
            _tipDot!.transform.localPosition = new Vector3((float)_side * 0.5f, (float)_up * 0.5f, -0.02f);
        }

        /// <summary>The soft rumble of balls on cloth.</summary>
        void Roll()
        {
            if (!_rollTried)
            {
                _rollTried = true;
                var g = new GameObject("roll");
                g.transform.SetParent(Root, false);
                g.transform.position = W(0, 0).ToUnity();
                _rolling = SmuckoDome.Game.Audio.AudioSystem.LoopPlayer(g, "pl_roll");
            }
            if (_rolling == null)
                return;
            double e = 0;
            if (_playing)
                for (int i = 0; i < PoolSim.N; i++)
                    if (C.Sim.On[i])
                        e += Math.Sqrt(C.Sim.Vx[i] * C.Sim.Vx[i] + C.Sim.Vy[i] * C.Sim.Vy[i]);
            float want = Mathf.Min(0.16f, 0.035f * (float)Math.Sqrt(e)) * (float)SmuckoDome.Game.Audio.Volumes.Gain("SFX") * SmuckoDome.Game.Audio.AudioSystem.Through(W(0, 0));
            _rolling.volume = Mathf.Lerp(_rolling.volume, want, 0.2f);
        }

        bool _down;

        /// <summary>The shooter's body over the cue: the bridge on the cloth, the other hand at the butt.</summary>
        void Pose()
        {
            var p = Casino.PlayerOf((int)V.Pid[CShooter]) as PlayerBody;
            if (p == null || p.Rig == null)
                return;
            // (on the way round the table I walk: the hands take the cue once I'm there)
            if (!_playing && _sinceStrike >= 0.75f)
                _down = Vec3.Distance(Flat0(p.Position), Flat0(Stance(C.Sim.X[0], C.Sim.Y[0], _ax, _ay).Foot)) < (_down ? 0.6f : 0.35f);
            if (_down)
                PlayPose.On(p).Cue(CueTip, CueButt, Bridge, _sinceStrike < 0.75f);
        }

        public override void Teardown()
        {
            base.Teardown();
            foreach (var r in _lampR)
                if (r != null)
                    r.enabled = true;
        }
    }
}
