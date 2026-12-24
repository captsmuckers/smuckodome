using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The cable-car station at the top of the glacier: a vault of ribbed concrete across the road, the two great wheels, the rope
    /// over the karts' heads, and the cabin that swings through (its hazard); the rope down to the village and away to the far peak.</summary>
    public sealed partial class SnowView
    {
        const float RopeUp = 10.4f;
        readonly List<Transform> _wheels = new List<Transform>(), _cars = new List<Transform>();
        Transform? _cabin;
        Vector3 _ropeS, _ropeN, _ropeLow;
        readonly List<Vector3> _pylons = new List<Vector3>();

        void StationLooks()
        {
            var con = Plain("snow_concrete", new Color(0.62f, 0.63f, 0.66f), 0.15f);
            con.SetTexture("_BaseMap", ConcretePic());
            var v = _station;
            var m = new RockMesh();
            var glass = new RockMesh();
            var top = new RockMesh();
            const int Na = 30;
            int n = v.C.Count;
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < Na; k++)
                {
                    float a = (float)k / Na, b = (k + 1f) / Na;
                    Vector3 p = v.At(i, a), q = v.At(i + 1, a), r = v.At(i + 1, b), s = v.At(i, b), h = v.Heart(i) - (p + r) * 0.5f;
                    bool pane = i % 3 != 0 && (k >= 5 && k <= 8 || k >= 21 && k <= 24);
                    (pane ? glass : m).Quad(p, q, r, s, h, 6f);
                    if (i % 3 == 0)   // (ribs)
                    {
                        Vector3 p1 = v.At(i, a, -0.55f), s1 = v.At(i, b, -0.55f), q1 = Vector3.Lerp(p1, v.At(i + 1, a, -0.55f), 0.4f), r1 = Vector3.Lerp(s1, v.At(i + 1, b, -0.55f), 0.4f);
                        m.Quad(p1, q1, r1, s1, h, 6f);
                        m.Quad(p, p1, s1, s, v.Heart(0) - v.Heart(n - 1), 6f);
                        m.Quad(Vector3.Lerp(p, q, 0.4f), q1, r1, Vector3.Lerp(s, r, 0.4f), v.Heart(n - 1) - v.Heart(0), 6f);
                    }
                    Vector3 po = v.At(i, a, 1.3f), qo = v.At(i + 1, a, 1.3f), ro = v.At(i + 1, b, 1.3f), so = v.At(i, b, 1.3f);
                    m.Quad(po, qo, ro, so, -h, 6f);
                    if (k >= 6 && k < Na - 6)
                        top.Quad(v.At(i, a, 2.1f), v.At(i + 1, a, 2.1f), v.At(i + 1, b, 2.1f), v.At(i, b, 2.1f), -h, 8f);
                }
            for (int k = 0; k < Na; k++)
            {
                float a = (float)k / Na, b = (k + 1f) / Na;
                var way = v.Heart(n - 1) - v.Heart(n - 2);
                m.Quad(v.At(n - 1, a), v.At(n - 1, b), v.At(n - 1, b, 1.3f), v.At(n - 1, a, 1.3f), way, 6f);
                if (k >= 6 && k < Na - 6)
                    top.Quad(v.At(n - 1, a, 1.3f), v.At(n - 1, b, 1.3f), v.At(n - 1, b, 2.1f), v.At(n - 1, a, 2.1f), way, 8f);
            }
            var shell = m.Commit(Root, "station", con);
            if (shell != null)
                shell.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            top.Commit(Root, "station's snow", _berm, false);
            glass.Commit(Root, "station's glass", Mats.Glowing(new Color(0.5f, 0.62f, 0.75f), new Color(0.75f, 1.0f, 1.35f), "snow_station_glass"), false);
            // the rope, its wheels
            double s0 = Lap(11, 0.6), road = N.Land.ProfAt(s0);
            var d = Going(s0);
            _ropeS = U(By(s0, -9.4), road + RopeUp);
            _ropeN = U(By(s0, 9.4), road + RopeUp);
            var steel = new ToyMesh();
            foreach (var (o, sd) in new[] { (_ropeS, -1f), (_ropeN, 1f) })
            {
                var g = Node("great wheel");
                g.localPosition = o;
                var w = new ToyMesh().Lathe(Vector3.zero, C.Dark, new[] { (2.1f, -0.25f), (2.5f, -0.25f), (2.3f, 0f), (2.5f, 0.25f), (2.1f, 0.25f), (2.1f, -0.25f) }, 30).Lathe(new Vector3(0, -0.5f, 0), C.Yellow, new[] { (0f, 0f), (0.5f, 0f), (0.5f, 1f), (0f, 1f) }, 12);
                for (int k = 0; k < 6; k++)
                    w.Rod(Quaternion.Euler(0, k * 60f, 0) * Vector3.forward * 0.4f, Quaternion.Euler(0, k * 60f, 0) * Vector3.forward * 2.2f, 0.13f, C.Yellow);
                w.Put(g, "great wheel");
                _wheels.Add(g);
                steel.Rod(o + Vector3.up * 0.4f, o + Vector3.up * 2.6f, 0.4f, C.Dark, 10);
            }
            var way1 = (U(d) - U(Vec2.Zero)) * 2.35f;
            foreach (float q in new[] { -1f, 1f })
                steel.Rod(_ropeS + way1 * q, _ropeN + way1 * q, 0.05f, C.Black, 5);
            // down to the village on its pylons, and away to the peak across the valley
            _ropeLow = L(CableHut, 8.6);
            var outS = U(By(s0, -13.6), road + RopeUp);
            steel.Rod(_ropeS, outS, 0.06f, C.Black, 5);
            Vector3 from = outS;
            foreach (float f in new[] { 0.3f, 0.64f })
            {
                var p = Vec2.Lerp(CableIn, CableHut, f);
                var head = L(p, 17.0);
                _pylons.Add(head);
                foreach (float x in new[] { -1f, 1f })
                    foreach (float z in new[] { -1f, 1f })
                        steel.Rod(L(p, -1.0) + new Vector3(1.7f * x, 0, 1.7f * z), head + new Vector3(0.45f * x, 0, 0.45f * z), 0.16f, C.Grey, 6);
                for (int k = 1; k < 6; k++)
                    steel.Box(Vector3.Lerp(L(p), head, k / 6f), new Vector3(3.4f * (1f - k / 6f) + 0.9f, 0.12f, 3.4f * (1f - k / 6f) + 0.9f), C.Grey);
                steel.Box(head + Vector3.up * 0.1f, new Vector3(4.6f, 0.4f, 0.8f), C.Yellow);
            }
            _pylons.Add(_ropeLow);
            foreach (var p in _pylons)
            {
                Rope(steel, from, p);
                from = p;
            }
            var far = Mid + V(35, -330);
            Rope(steel, U(By(s0, 13.6), road + RopeUp), U(far, Far(far) + 4.0), 9f);
            steel.Rod(_ropeN, U(By(s0, 13.6), road + RopeUp), 0.06f, C.Black, 5);
            steel.Put(Root, "ropeway");
            _cabin = Cabin("cabin", RopeUp);
            _cars.Add(Cabin("car", 5.2f));
            _cars.Add(Cabin("car", 5.2f));
        }

        static void Rope(ToyMesh m, Vector3 a, Vector3 b, float sag = 1.8f)
        {
            const int N = 12;
            Vector3 P(int k) => Vector3.Lerp(a, b, (float)k / N) + Vector3.down * (sag * Mathf.Sin(Mathf.PI * k / N));
            for (int k = 0; k < N; k++)
                m.Rod(P(k), P(k + 1), 0.06f, C.Black, 4);
        }

        /// <summary>A cabin, its floor's middle at the origin, hung from a rope `up` over it: red below, windows all round, a snowy roof.</summary>
        Transform Cabin(string name, float up)
        {
            var g = Node(name);
            var m = new ToyMesh().Box(new Vector3(0, 0.55f, 0), new Vector3(2.7f, 0.9f, 2.7f), C.Red).Box(new Vector3(0, 0.98f, 0), new Vector3(2.8f, 0.1f, 2.8f), C.Cream).Box(new Vector3(0, 2.55f, 0), new Vector3(2.8f, 0.3f, 2.8f), C.Red).Box(new Vector3(0, 2.8f, 0), new Vector3(2.6f, 0.24f, 2.6f), C.White);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    m.Rod(new Vector3(1.28f * x, 0.9f, 1.28f * z), new Vector3(1.28f * x, 2.5f, 1.28f * z), 0.09f, C.Cream);
            m.Rod(new Vector3(0, 2.8f, 0), new Vector3(0, up - 0.25f, 0), 0.14f, C.Dark).Box(new Vector3(0, up, 0), new Vector3(1.9f, 0.4f, 0.5f), C.Yellow);
            foreach (float x in new[] { -0.7f, 0.7f })
                m.Lathe(new Vector3(x, up + 0.2f, -0.2f), C.Dark, new[] { (0f, 0f), (0.3f, 0f), (0.3f, 0.4f), (0f, 0.4f) }, 12, Quaternion.Euler(90, 0, 0));
            foreach (float x in new[] { -0.8f, 0.8f })
                m.Ball(new Vector3(x, 0.45f, -1.38f), 0.14f, C.Lamp).Ball(new Vector3(x, 0.45f, 1.38f), 0.14f, C.TailLamp);
            m.Put(g, name);
            return g;
        }

        void StationFrame(double t, float now)
        {
            if (_cabin == null)
                return;
            var h = T.Hazards.Find(x => x.Id == "cable_car")!;
            var (at, up, tilt) = SnowMotion.Cabin(h, t);
            var across = Vec2.Normalize(h.B - h.A);
            _cabin.localPosition = U(at, N.Land.ProfAt(Lap(11, 0.6)) + 0.25 + up);
            _cabin.localRotation = Quaternion.LookRotation(Vector3.Cross(U(across) - U(Vec2.Zero), Vector3.up)) * Quaternion.Euler(0, 0, -(float)tilt);
            foreach (var w in _wheels)
                w.localRotation = Quaternion.Euler(0, now * 46f, 0);
            for (int k = 0; k < _cars.Count; k++)   // (one up, one down)
            {
                float f = 0.5f - 0.5f * Mathf.Cos(now * 0.12f + k * Mathf.PI);
                var pts = new[] { U(By(Lap(11, 0.6), -14.4), N.Land.ProfAt(Lap(11, 0.6)) + RopeUp), _pylons[0], _pylons[1], _pylons[2] };
                float x = Mathf.Min(f * 3f, 2.999f), q = x - (int)x;
                Vector3 a = pts[(int)x], b = pts[(int)x + 1];
                _cars[k].localPosition = Vector3.Lerp(a, b, q) + Vector3.down * (1.8f * Mathf.Sin(Mathf.PI * q) + 5.2f) + Vector3.right * (k == 0 ? -1.9f : 1.9f);
                _cars[k].localRotation = Quaternion.LookRotation(new Vector3(b.x - a.x, 0, b.z - a.z)) * Quaternion.Euler(0, 90f, 4f * Mathf.Sin(now * 1.1f + k));
            }
            // (the loudspeakers thump; calm: they stand still)
            float beat = Calm.On ? 0f : Mathf.Pow(1f - Mathf.Repeat(now * 2.13f, 1f), 3f);
            foreach (var b in _beat)
                b.localScale = new Vector3(1f + 0.05f * beat, 1f + 0.09f * beat, 1f + 0.05f * beat);
            for (int k = 0; k < _fans.Count; k++)
            {
                var p = _fans[k].localPosition;
                p.y = (float)Lie(V(p.x, -p.z)) + 0.32f * Mathf.Max(0f, Mathf.Sin(now * (5f + 3f * Hs(k, 1, 8551)) + k * 1.7f)) * (k % 3 == 0 ? 1f : 0.35f);
                _fans[k].localPosition = p;
            }
        }

        static Texture2D ConcretePic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float g = 0.86f + 0.1f * (Hs(x / 3, y / 3, 8561) - 0.5f) + 0.05f * Mathf.Sin(y * Mathf.PI * 2f / 64f);
                        if (y % 64 < 2 || x % 128 < 2)
                            g *= 0.62f;
                        if (y % 64 is > 28 and < 35 && x % 64 is > 28 and < 35)
                            g *= 0.7f;
                        px[y * N + x] = new Color(g, g, g, 1f);
                    }
                });
            });
            return Picture_("snow_concrete", N, N, sheet);
        }
    }
}
