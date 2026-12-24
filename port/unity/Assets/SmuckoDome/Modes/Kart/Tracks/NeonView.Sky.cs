using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>NEON CITY's air: a painted sky (low cloud lit pink from below, tower behind tower fading into the haze, right down to the
    /// ground all the way round), searchlights, and a light rain that stops at every doorway. Looks only.</summary>
    public sealed partial class NeonView
    {
        Transform? _skyDome;
        readonly List<(Transform T, float Phase)> _beams = new List<(Transform, float)>();
        readonly List<Transform> _rain = new List<Transform>();
        const float RainCell = 14f, RainFall = 15f;

        static float Fog2(float x, float y, int seed, int octaves)
        {
            float a = 0.5f, sum = 0f;
            for (int o = 0; o < octaves; o++, a *= 0.5f, x *= 2.03f, y *= 2.03f)
            {
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
                float fx = x - ix, fy = y - iy;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                sum += a * Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, seed + o), Hash(ix + 1, iy, seed + o), fx), Mathf.Lerp(Hash(ix, iy + 1, seed + o), Hash(ix + 1, iy + 1, seed + o), fx), fy);
            }
            return sum;
        }

        void SkyLook()
        {
            if (!Draws)
                return;
            const int NU = 2048, NV = 448;
            const float Low = -0.12f, Bend = 1.6f;
            var sheet = new Pics.Sheet<Color>(NU * NV, px =>
            {
                Color deep = new Color(0.03f, 0.018f, 0.085f), haze = new Color(0.72f, 0.2f, 0.56f), teal = new Color(0.16f, 0.45f, 0.62f);
                // the towers: rows from far (pale, tall) to near (dark), each a run of blocks round the horizon
                var rows = new (int N, float Low, float High, float Fade)[] { (46, 0.12f, 0.5f, 0.82f), (90, 0.1f, 0.34f, 0.6f), (130, 0.08f, 0.24f, 0.34f), (170, 0.05f, 0.15f, 0.12f) };
                // (nearly a second on one core)
                Pics.Rows(NV, j =>
                {
                    float up = Mathf.Lerp(Low, 1f, Mathf.Pow((float)j / (NV - 1), Bend));
                    for (int i = 0; i < NU; i++)
                    {
                        float az = (float)i / NU, side = az * Mathf.PI * 2f, ca = Mathf.Cos(side), sa = Mathf.Sin(side);
                        // (noise on a circle: no seam)
                        float cloud = Fog2(ca * 2.2f / (up + 0.35f) + 20f, sa * 2.2f / (up + 0.35f) + 20f, 7501, 5), hue = Fog2(ca * 1.3f + 7f, sa * 1.3f + 7f, 7511, 2);
                        var lit = Color.Lerp(haze, teal, Mathf.Clamp01((hue - 0.42f) * 5f));
                        var c = Color.Lerp(lit, deep, Mathf.Clamp01(Mathf.Pow(Mathf.Max(0f, up) * 1.15f, 0.8f)));
                        c += lit * (0.55f * Mathf.Clamp01((cloud - 0.42f) * 4f) * Mathf.Clamp01(1.1f - up * 1.1f) * Mathf.Clamp01(up * 6f));
                        for (int r = 0; r < rows.Length; r++)
                        {
                            var (n, lo, hi, fade) = rows[r];
                            float at = az * n + 0.37f * r;
                            int b = Mathf.FloorToInt(at);
                            float u = at - b;
                            b %= n;
                            float tall = Mathf.Lerp(lo, hi, Mathf.Pow(Hash(b, r, 7521), 2.2f)), pad = 0.02f + 0.16f * Hash(b, r, 7522);
                            if (Hash(b, r, 7523) < 0.4f && u > 0.32f && u < 0.68f)
                                tall *= 1.18f;   // (a step at the top)
                            if (Mathf.Abs(u - 0.5f) < 0.018f && Hash(b, r, 7524) < 0.5f)
                                tall *= 1.35f;   // (a mast)
                            if (u < pad || u > 1f - pad || up > tall)
                                continue;
                            var body = Color.Lerp(new Color(0.06f, 0.035f, 0.11f), lit * 0.85f, fade * (0.55f + 0.45f * Mathf.Clamp01(1f - up / tall)));
                            int wx = i / 3, wy = j / 3;
                            if (i % 3 != 0 && j % 3 != 0 && up < tall * 0.97f && Hash(wx, wy, 7530 + r) < 0.24f)
                            {
                                float w = Hash(wx, wy, 7540 + r);
                                body += (w < 0.6f ? new Color(1f, 0.6f, 0.28f) : w < 0.8f ? new Color(0.9f, 0.25f, 0.55f) : new Color(0.3f, 0.75f, 0.95f)) * (0.55f - 0.42f * fade);
                            }
                            if (Hash(b, r, 7525) < 0.22f && (u < pad + 0.05f || u > 1f - pad - 0.05f))
                                body += new Color(Neons[b % 6].R, Neons[b % 6].G, Neons[b % 6].B) * (0.7f - 0.6f * fade);
                            c = body;
                        }
                        c.a = 1f;
                        px[j * NU + i] = c;
                    }
                });
            });
            var tex = Pics.Of("neon_sky", sheet, () => new Texture2D(NU, NV, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 4 });
            var src = Resources.Load<Material>(Mats.Dir + "PaintedSky");
            var m = src != null ? new Material(src) : Mats.Unlit(Color.white, null, true);
            m.name = "neon_sky";
            m.SetColor("_Color", new Color(0.9f, 0.9f, 0.9f));
            m.SetTexture("_BaseMap", tex);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int Nu = 64, Nv = 32;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float tv = (float)j / Nv, up = Mathf.Lerp(Low, 1f, Mathf.Pow(tv, Bend)), a = (float)i / Nu * Mathf.PI * 2f, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    v.Add(new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat) * 60f);
                    uv.Add(new Vector2((float)i / Nu, tv));
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(new[] { q, q + 1, q + Nu + 2, q, q + Nu + 2, q + Nu + 1 });
                }
            var mesh = new Mesh { name = "neon sky" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            SmuckoDome.Game.World.MeshCheck.Heal(mesh);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f);
            _skyDome = RockMesh.Put(Root, "sky", mesh, m, false)!.transform;

            // searchlights from the roofs
            var beam = Mats.Unlit(new Color(0.6f, 0.75f, 1f, 0.3f), "neon_beam", true, true);
            beam.SetTexture("_BaseMap", Pic("neon_beam", 64, (x, y) =>
            {
                float across = Mathf.Abs((x + 0.5f) / 32f - 1f), along = (y + 0.5f) / 64f, wide = 0.12f + 0.88f * along;
                float k = Mathf.Clamp01(1f - across / wide);
                return new Color(1f, 1f, 1f, k * k * (1f - along) * Mathf.Clamp01(along * 30f));
            }));
            foreach (var (x, z) in new[] { (-48.0, -60.0), (75.0, -88.0), (178.0, -20.0), (82.0, 62.0), (-52.0, 60.0) })
            {
                var g = RockMesh.Put(Root, "searchlight", SoftPuff.Quad, beam, false);
                if (g == null)
                    continue;
                g.transform.localPosition = U(V(x, z), 30.0);
                _beams.Add((g.transform, _beams.Count * 1.7f));
            }

            // the rain: one cell of it, eight of them round the eye
            var drops = new RockMesh();
            for (int k = 0; k < 230; k++)
            {
                var p = new Vector3(Hash(k, 1, 7551), Hash(k, 2, 7551), Hash(k, 3, 7551)) * RainCell;
                float len = 0.35f + 0.35f * Hash(k, 4, 7551);
                foreach (var a in new[] { Vector3.right, Vector3.forward })
                    drops.Quad(p - a * 0.007f, p + a * 0.007f, p + a * 0.007f + Vector3.up * len, p - a * 0.007f + Vector3.up * len, Vector3.Cross(a, Vector3.up));
            }
            var one = drops.ToMesh("rain");
            var wet = Mats.Unlit(new Color(0.55f, 0.62f, 0.85f, 0.3f), "neon_rain", true, true);
            for (int k = 0; k < 8; k++)
                if (RockMesh.Put(Root, "rain", one, wet, false) is GameObject g)
                    _rain.Add(g.transform);
        }

        /// <summary>Is p (at height y over the street) under a roof?</summary>
        bool Indoors(Vec2 p, double y)
        {
            foreach (var r in T.Rooms)
                if (r.Floor.Grow(2.5f).HasPoint(p) && y < r.High)
                    return true;
            if (ByArcade(p, 1.0) && y < Arcade.High)
                return true;
            var (dip, s) = T.DipAt(p);
            if (dip != null && dip.RoofedAt(s) && y < 0.5)
                return true;
            var pts = T.Shortcuts[0].Pts;
            for (int i = 0; i < pts.Count - 1 && y < LoungeHigh; i++)
                if (Seg(p, pts[i], pts[i + 1]).D < LoungeHalf)
                    return true;
            return false;
        }

        void SkyFrame(double t)
        {
            var cam = Camera.main;
            if (cam == null || _skyDome == null)
                return;
            var eye = Root.InverseTransformPoint(cam.transform.position);
            _skyDome.localPosition = eye;
            foreach (var (b, ph) in _beams)
            {
                float a = (float)t * 0.16f + ph, lean = 0.42f + 0.2f * Mathf.Sin((float)t * 0.23f + ph * 2f);
                var way = new Vector3(Mathf.Cos(a) * lean, 1f, Mathf.Sin(a) * lean).normalized;
                var foot = b.parent.InverseTransformPoint(b.position);
                SoftPuff.Lay(b, Root.TransformDirection(way), 9f, 70f);
                b.localPosition = BeamFoot(b, foot) + way * 70f;
            }
            bool dry = Indoors(new Vec2(eye.x, -eye.z), eye.y);
            float fall = Mathf.Repeat((float)t * RainFall, RainCell);
            for (int k = 0; k < _rain.Count; k++)
            {
                var r = _rain[k];
                if (r.gameObject.activeSelf == dry)
                    r.gameObject.SetActive(!dry);
                float N(float x, int bit) => (Mathf.Round(x / RainCell) - ((k >> bit) & 1)) * RainCell;
                r.localPosition = new Vector3(N(eye.x, 0), N(eye.y + fall, 1) - fall, N(eye.z, 2));
            }
        }

        readonly Dictionary<Transform, Vector3> _beamFeet = new Dictionary<Transform, Vector3>();
        Vector3 BeamFoot(Transform b, Vector3 now)
        {
            if (!_beamFeet.TryGetValue(b, out var f))
                _beamFeet[b] = f = now;
            return f;
        }
    }
}
