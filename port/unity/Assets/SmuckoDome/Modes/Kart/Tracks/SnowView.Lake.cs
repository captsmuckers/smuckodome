using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The frozen lake: clear black ice a few centimetres over deep blue water, cracks in it, snow blown to its edges; and what
    /// swims under the road (a stand-in: slot lake_beast).</summary>
    public sealed partial class SnowView
    {
        Transform? _beast;
        readonly List<Transform> _spine = new List<Transform>();

        void LakeLooks()
        {
            Vec2 On(double a, double r) => SnowTrack.Lake + V(Math.Cos(a) * SnowTrack.LakeR.X * r, Math.Sin(a) * SnowTrack.LakeR.Y * r);
            const int Na = 72;
            // the deep: down and dark from the shore
            var bed = new RockMesh();
            for (int k = 0; k < Na; k++)
                for (int j = 0; j < 5; j++)
                {
                    double a = k * Math.PI * 2 / Na, b = (k + 1) * Math.PI * 2 / Na, r = j / 5.0, q = (j + 1) / 5.0;
                    double Y(double x) => -7.0 * (1.0 - Math.Pow(x, 5.0)) - 0.05;
                    bed.Quad(U(On(a, r), Y(r)), U(On(b, r), Y(r)), U(On(b, q), Y(q)), U(On(a, q), Y(q)), Vector3.up, 20f);
                }
            bed.Commit(Root, "lake bed", Mats.Glowing(new Color(0.03f, 0.16f, 0.24f), new Color(0.0f, 0.12f, 0.17f), "snow_deep"), false);
            // the beast, between the bed and the ice
            var skin = Plain("snow_beast", new Color(0.004f, 0.01f, 0.018f), 0.1f);
            _beast = Node("lake beast");
            for (int k = 0; k < 16; k++)
            {
                float f = k / 15f, w = 2.7f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(f * 0.86f + 0.12f, 0f, 1f)), 0.8f) + 0.12f;
                var m = new RockMesh();
                m.Blob(Vector3.zero, 1f);
                if (k == 4 || k == 9)
                    foreach (float s in new[] { -1f, 1f })   // (its flippers)
                        m.Tri(new Vector3(0.6f * s, 0, 0.7f), new Vector3(0.6f * s, 0, -0.7f), new Vector3(2.2f * s, 0, -1.9f), Vector3.up);
                if (k == 15)
                    m.Tri(new Vector3(0, 0, 0.6f), new Vector3(9f, 0, -2.6f), new Vector3(-9f, 0, -2.6f), Vector3.up);   // (its flukes)
                var part = m.Commit(_beast, "part", skin, false)!.transform;
                part.localScale = new Vector3(w, w * 0.5f, 1.5f);
                _spine.Add(part);
            }
            // the ice
            var ice = new RockMesh();
            for (int k = 0; k < Na; k++)
                for (int j = 0; j < 8; j++)
                {
                    double a = k * Math.PI * 2 / Na, b = (k + 1) * Math.PI * 2 / Na, r = j / 8.0, q = (j + 1) / 8.0;
                    int v = ice.Vertex(U(On(a, r), 0.035), Vector3.up, Uv(On(a, r)), 1f);
                    ice.Vertex(U(On(b, r), 0.035), Vector3.up, Uv(On(b, r)), 1f);
                    ice.Vertex(U(On(b, q), 0.035), Vector3.up, Uv(On(b, q)), 1f);
                    ice.Vertex(U(On(a, q), 0.035), Vector3.up, Uv(On(a, q)), 1f);
                    ice.Index(v, v + 2, v + 1); ice.Index(v, v + 3, v + 2);
                }
            static Vector2 Uv(Vec2 p) => new Vector2(p.X, p.Y) / 26f;
            var mat = Mats.Lit(new Color(0.75f, 0.9f, 1f, 0.99f), "snow_lake_ice");
            mat.SetTexture("_BaseMap", BlackIce());
            mat.SetFloat("_Smoothness", 0.93f);
            ice.Commit(Root, "lake ice", mat, false);
            // blown snow: long low drifts, thicker toward the shore, none on the road
            var drift = new Blocks();
            for (int k = 0; k < 150; k++)
            {
                double a = k * 2.39996, r = 0.25 + 0.75 * Math.Sqrt(Hs(k, 1, 8201));
                var p = On(a, r);
                float size = 1.2f + 2.6f * Hs(k, 2, 8201) * (float)r;
                if (RoadDist(p) < W * 0.5 + 0.8 + size * 1.7)
                    continue;
                drift.At(p).Add(new WildMesh().Blob(Vector3.zero, new Vector3(size * 1.7f, 0.05f + 0.045f * size, size * 0.5f), S.Snow, k, 0.2f, 0.7f, 1f, null, 9, 4), Matrix4x4.TRS(U(p, 0.02), Quaternion.Euler(0, 24f + 14f * Hs(k, 3, 8201), 0), Vector3.one));
            }
            drift.Commit(Root, "drifts", false);
        }

        /// <summary>Black ice you can see down through: alpha is how white it is, in cracks and frost and strings of bubbles.</summary>
        static Texture2D BlackIce()
        {
            const int N = 1024, C = 7;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float a = 0.2f;
                        foreach (var (c, wide, much, seed) in new[] { (C, 0.02f, 0.85f, 8211), (C * 3, 0.03f, 0.35f, 8221) })
                        {
                            float fx = x * (float)c / N, fy = y * (float)c / N, d1 = 9f, d2 = 9f;
                            int cx = (int)fx, cy = (int)fy;
                            for (int j = -2; j <= 2; j++)
                                for (int i = -2; i <= 2; i++)
                                {
                                    int gx = (cx + i + c) % c, gy = (cy + j + c) % c;
                                    float dx = cx + i + Hs(gx, gy, seed) - fx, dy = cy + j + Hs(gx, gy, seed + 1) - fy, d = Mathf.Sqrt(dx * dx + dy * dy);
                                    if (d < d1) { d2 = d1; d1 = d; }
                                    else if (d < d2) d2 = d;
                                }
                            float e = d2 - d1;
                            a = Mathf.Max(a, much * Mathf.Clamp01(1f - e / wide));
                            a = Mathf.Max(a, 0.2f + 0.22f * much * Mathf.Pow(Mathf.Clamp01(1f - e / 0.3f), 2f));
                        }
                        float bx = x % 16 - 8f, by = y % 16 - 8f, br = 2f + 4f * Hs(x / 16, y / 16, 8232);
                        if (Hs(x / 16, y / 16, 8231) > 0.95f && bx * bx + by * by < br * br)
                            a = Mathf.Max(a, 0.5f);
                        float w = Mathf.Clamp01((a - 0.2f) * 1.6f);
                        px[y * N + x] = new Color(Mathf.Lerp(0.1f, 0.9f, w), Mathf.Lerp(0.24f, 0.97f, w), Mathf.Lerp(0.36f, 1f, w), a);
                    }
                });
            });
            return Picture_("snow_black_ice", N, N, sheet);
        }

        double _beastS, _beastLat, _beastWay = 1.0;
        Vec2 _beastAt;

        /// <summary>It hunts: under whoever is on this screen, sliding from one side of them to the other and a little ahead; when nobody's near,
        /// up and down under the road where it can be seen from the piste. For its hazard it goes to its spot and circles.</summary>
        void LakeFrame(double t, float now)
        {
            if (_beast == null)
                return;
            double s0 = Lap(SnowTrack.IceOn, -0.25), s1 = Lap(SnowTrack.IceOff, 0.1), dt = Math.Min(0.1, Time.deltaTime);
            double want = s0 + (s1 - s0) * (0.32 + 0.3 * Math.Sin(now * 0.33)), side = 3.4 * Math.Sin(now * 0.5);
            var cam = Camera.main;
            if (cam != null)
            {
                var c = Root.InverseTransformPoint(cam.transform.position);
                var q = V(c.x, -c.z);
                double s = LapNear(q);
                if (s > s0 - 45.0 && s < s1 + 4.0 && c.y < 16f)
                    (want, side) = (Math.Clamp(s + 17.0 + 7.0 * Math.Sin(now * 0.45), s0 + 8.0, s1 - 6.0), 6.2 * Math.Sin(now * 0.62));
            }
            var h = T.Hazards.Find(x => x.Id == "lake_beast")!;
            double out_ = ManorMotion.Out(h, t, h.Warn, 1.6);
            double step = Math.Clamp(want - _beastS, -26.0 * dt, 26.0 * dt);
            if (Math.Abs(want - _beastS) > 120.0)
                step = want - _beastS;
            _beastS += step;
            _beastLat += (side - _beastLat) * (1.0 - Math.Exp(-2.0 * dt));
            if (Math.Abs(step) > 0.5 * dt)
                _beastWay += (Math.Sign(step) - _beastWay) * (1.0 - Math.Exp(-2.5 * dt));
            for (int k = 0; k < _spine.Count; k++)
            {
                double back = k * 1.35 * (_beastWay >= 0.0 ? 1.0 : -1.0), s = _beastS - back;
                double Side(double x) => _beastLat + 1.1 * Math.Sin(x * 0.22 - now * 1.8);
                Vec2 p = By(s, Side(s)), ahead = By(s + 0.6, Side(s + 0.6));
                var way = Vec2.Normalize(ahead - p) * (_beastWay >= 0.0 ? 1f : -1f);
                if (out_ > 0.0)
                {
                    double a = now * 2.6 - k * 0.27;   // (round and round under its spot)
                    var ring = h.A + V(Math.Cos(a), Math.Sin(a)) * 4.6f;
                    p = Vec2.Lerp(p, ring, (float)out_);
                    way = Vec2.Normalize(Vec2.Lerp(way, V(-Math.Sin(a), Math.Cos(a)), (float)out_) + V(0.001, 0));
                }
                if (k == 0)
                    _beastAt = p;
                _spine[k].localPosition = U(p, -1.35);
                _spine[k].localRotation = Along(way);
            }
        }
    }
}
