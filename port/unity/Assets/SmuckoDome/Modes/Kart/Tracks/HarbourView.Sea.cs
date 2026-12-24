using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The sea round Pirate Cove (Sea.shader; it moves, it foams on whatever stands in it), the sky over it: a low sun, gold
    /// clouds, a storm walking in from the south-east with its lightning; islands far out; and the light of all that.</summary>
    public sealed partial class HarbourView
    {
        const double SeaY = HarbourTrack.WaterY;
        /// <summary>Toward the sun and toward the storm (Godot ground directions).</summary>
        static readonly Vec2 SunTo = Vec2.Normalize(V(-0.9, 0.44)), StormTo = Vec2.Normalize(V(0.42, 1.0));
        const float SunUp = 0.6f;   // (its height over its distance)

        Material _sea = null!;
        static readonly int FlashId = Shader.PropertyToID("_Flash"), FlashAtId = Shader.PropertyToID("_FlashAt"), LampsId = Shader.PropertyToID("_SeaLamps");

        /// <summary>How far p is from the nearest thing standing in the water (0 = touching it).</summary>
        double Standing(Vec2 p)
        {
            double d = 1e9;
            // the shore, felt for in rings
            if (Inside(p, 9.0))
                foreach (double r in new[] { 0.0, 1.6, 3.2, 5.0, 7.0 })
                {
                    bool land = false;
                    for (int k = 0; k < 10 && !land; k++)
                        land = High(p + V(Math.Cos(k * 0.6283), Math.Sin(k * 0.6283)) * (float)r) > SeaY - 0.12;
                    if (land)
                    {
                        d = r;
                        break;
                    }
                }
            else
                for (double r = 0.0; r < 30.0; r += 10.0)
                    if (High(p + V(0, -r)) > SeaY)
                    {
                        d = r;
                        break;
                    }
            foreach (bool enemy in new[] { false, true })
            {
                var (a, dir, len) = Hull(enemy);
                float z = Vec2.Dot(p - a, dir), x = Math.Abs(Vec2.Dot(p - a, new Vec2(-dir.Y, dir.X))), f = Mathf.Clamp01(z / len);
                double half = enemy ? Beam(f, 9.6f, 0.4f) : Beam(f, 7.2f);
                d = Math.Min(d, Math.Sqrt(Math.Pow(Math.Max(0.0, x - half), 2) + Math.Pow(Math.Max(0f, Math.Max(-z, z - len)), 2)));
            }
            d = Math.Min(d, Seg(p, V(-124, -8), V(-124, 76)).D - 14.2);
            d = Math.Min(d, Vec2.Distance(p, HarbourTrack.Kraken) - 7.0);
            foreach (var h in T.Hazards)
                if (h.Id == "tentacle")
                    d = Math.Min(d, Vec2.Distance(p, ArmRoot(h)) - 1.0);
            // (the other arms' roots)
            var (sa, sd, sl) = Hull(false);
            foreach (var q in new[] { sa + sd * (sl + 1f) + new Vec2(-sd.Y, sd.X) * 13f, HarbourTrack.Kraken + V(-17, 3), HarbourTrack.Kraken + V(15, 5) })
                d = Math.Min(d, Vec2.Distance(p, q) - 1.3);
            return Math.Max(0.0, d);
        }

        void Sea()
        {
            var src = Resources.Load<Material>(Mats.Dir + "Sea");
            _sea = src != null ? new Material(src) : Plain("cove_sea", new Color(0.03f, 0.28f, 0.32f), 0.8f);
            _sea.name = "cove_sea";
            if (src != null)
            {
                _sea.SetFloat("_High", 0.95f);
                var s = Way(SunTo) + Vector3.up * SunUp;
                _sea.SetVector("_SunDir", s.normalized);
                _sea.SetColor(FlashId, Color.black);
            }
            var cave = Shell("cave");
            Color Tint(Vec2 p)
            {
                double d = Standing(p);
                bool roof = false;
                for (double s = cave.S0 + 2.0; s <= cave.S1 - 1.0 && !roof; s += 3.0)
                    roof = Vec2.Distance(T.AtLap(s), p) < 17.0;
                bool bay = p.X > -114 && p.X < 0 && p.Y < 112;
                float open = Soft(2.0, 26.0, d) * (bay ? 0.3f : Mathf.Lerp(0.45f, 1f, Soft(130, 210, p.Y)));
                return new Color(1f - (float)Math.Min(1.0, d / 6.5), Soft(0.0, 24.0, d), roof ? 1f : 0f, open);
            }
            const double Fine = 2.0;
            const int B = 24;
            for (int bz = 0; bz < 6; bz++)
                for (int bx = 0; bx < 6; bx++)
                {
                    int x0 = -200 + bx * (int)(B * Fine), z0 = -72 + bz * (int)(B * Fine);
                    SeaSheet(B + 1, B + 1, (i, j) => V(x0 + i * Fine, z0 + j * Fine), Tint, p => !Inside(p) || Lie(p) < 0.35);
                }
            // out to the horizon, in ever bigger squares
            const double FX0 = -200, FX1 = -200 + 6 * B * Fine, FZ0 = -72, FZ1 = -72 + 6 * B * Fine;
            foreach (var (grow, cell) in new[] { (96.0, 8.0), (384.0, 32.0), (1600.0, 128.0) })
            {
                double inner = grow == 96.0 ? 0.0 : grow == 384.0 ? 96.0 : 384.0;
                int nx = (int)Math.Round((FX1 - FX0 + 2 * grow) / cell), nz = (int)Math.Round((FZ1 - FZ0 + 2 * grow) / cell);
                double cx = (FX1 - FX0 + 2 * grow) / nx, cz = (FZ1 - FZ0 + 2 * grow) / nz;
                SeaSheet(nx + 1, nz + 1, (i, j) => V(FX0 - grow + i * cx, FZ0 - grow + j * cz), p => grow > 100.0 ? new Color(0f, 1f, 0f, grow > 400.0 ? 0.25f : 0.8f) : Tint(p),
                    p => p.Y > 60 && !(p.X > FX0 - inner && p.X < FX1 + inner && p.Y > FZ0 - inner && p.Y < FZ1 + inner), true);
            }
            // (and its bed, so no crack in it ever shows the sky)
            var bed = new RockMesh();
            bed.Quad(U(V(-1900, 100), -6.5), U(V(1800, 100), -6.5), U(V(1800, 2000), -6.5), U(V(-1900, 2000), -6.5), Vector3.up, 60f);
            bed.Commit(Root, "sea bed", Mats.Unlit(new Color(0.05f, 0.2f, 0.24f), "cove_bed"), false);
            Islands();
        }

        void SeaSheet(int nu, int nv, Func<int, int, Vec2> at, Func<Vec2, Color> tint, Func<Vec2, bool> wet, bool mid = false)
        {
            Elsewhere(() =>
            {
                var v = new List<Vector3>();
                var c = new List<Color>();
                var w = new bool[nu * nv];
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        var p = at(i, j);
                        w[j * nu + i] = wet(p);
                        v.Add(U(p, SeaY));
                        c.Add(w[j * nu + i] ? tint(p) : new Color(1f, 0f, 0f, 0f));
                    }
                var t = new List<int>();
                for (int j = 0; j < nv - 1; j++)
                    for (int i = 0; i < nu - 1; i++)
                    {
                        int a = j * nu + i, b = a + 1, d = a + nu, e = d + 1;
                        bool on = mid ? wet((at(i, j) + at(i + 1, j + 1)) * 0.5f) : w[a] || w[b] || w[d] || w[e];
                        if (on)
                            t.AddRange(new[] { a, b, e, a, e, d });
                    }
                if (t.Count == 0)
                    return;
                Away.Post(() =>
                {
                    var m = new Mesh { name = "sea" };
                    m.SetVertices(v);
                    m.SetColors(c);
                    m.SetTriangles(t, 0);
                    m.RecalculateBounds();
                    var bb = m.bounds;
                    bb.Expand(new Vector3(0, 3f, 0));
                    m.bounds = bb;
                    RockMesh.Put(Root, "sea", m, _sea, false);
                });
            });
        }

        /// <summary>Stacks and islands out at sea, a sail or two on the horizon.</summary>
        void Islands()
        {
            var m = new WildMesh();
            void Isle(Vec2 c, float r, float h, int seed)
            {
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 1.05f + seed, f = k == 0 ? 0f : 0.55f, q = r * (k == 0 ? 0.75f : 0.35f + 0.25f * Hs(k, 1, seed));
                    var p = c + V(Math.Cos(a), Math.Sin(a)) * (r * f);
                    float hh = h * (k == 0 ? 1f : 0.35f + 0.4f * Hs(k, 2, seed));
                    m.Crag(U(p, -3), q, q * 0.8f, hh + 3f, k * 50f, seed + k, S.Tan, 9, 0.55f, 0.1f, 0.75f);
                    m.Blob(U(p, hh + r * 0.02f), new Vector3(q * 0.72f, q * 0.3f, q * 0.66f), S.Fir, seed + k, 0.35f, 0f, 0.9f, null, 9, 4);
                }
            }
            Isle(V(-330, 300), 46, 38, 1);
            Isle(V(-250, 420), 26, 50, 2);
            Isle(V(120, 420), 34, 30, 3);
            Isle(V(-60, 560), 60, 34, 4);
            Isle(V(250, 330), 40, 44, 5);
            Isle(V(-180, 262), 11, 24, 6);
            Isle(V(74, 232), 9, 19, 7);
            for (int k = 0; k < 3; k++)
            {
                var c = U(V(-160 + 150 * k, 700 + 60 * (k % 2)), -1);
                m.Box(c + Vector3.up * 3f, new Vector3(34f, 6f, 8f), S.Tar);
                for (int q = 0; q < 3; q++)
                    for (int j = 0; j < 2; j++)
                        m.Quad(c + new Vector3(-11 + 11 * q - 5 + j, 8 + 11 * j, 0), c + new Vector3(-11 + 11 * q + 5 - j, 8 + 11 * j, 0), c + new Vector3(-11 + 11 * q + 4 - j, 18 + 10 * j, 0), c + new Vector3(-11 + 11 * q - 4 + j, 18 + 10 * j, 0), Vector3.forward, S.Sail, 0.3f, 0.7f);
            }
            m.Commit(Root, "islands", false);
        }

        // ------------------------------------------------------------------ the sky

        Transform? _sky;
        Renderer? _bolt;

        /// <summary>Tiling-free noise for the clouds.</summary>
        static float Fbm(float x, float y, int seed, int octaves)
        {
            float a = 0.5f, o = 0f;
            for (int k = 0; k < octaves; k++)
            {
                o += a * Noise(new Vec2(x, y), 1f, seed + k);
                x = x * 2.03f + 7.1f;
                y = y * 2.03f + 3.7f;
                a *= 0.5f;
            }
            return o / (1f - a * 2f);
        }

        /// <summary>One painted dome that goes with the camera: gold round the sun, blue overhead, long bright-edged clouds, and the storm.</summary>
        void Sky()
        {
            const int NU = 1024, NV = 320;
            float sunA = Mathf.Atan2(SunTo.Y, SunTo.X), stormA = Mathf.Atan2(StormTo.Y, StormTo.X), sunE = Mathf.Atan(SunUp);
            var sheet = new Pics.Sheet<Color>(NU * NV, px =>
            {
                var haze = new Color(0.8f, 0.7f, 0.62f);
                Pics.Rows(NV, j =>
                {
                    float up = Mathf.Lerp(-0.1f, 1f, Mathf.Pow((float)j / (NV - 1), 1.7f)), e = Mathf.Asin(up);
                    for (int i = 0; i < NU; i++)
                    {
                        float az = (i + 0.5f) / NU * Mathf.PI * 2f - Mathf.PI, flat = Mathf.Cos(e);
                        float dx = Mathf.Cos(az) * flat, dz = Mathf.Sin(az) * flat;
                        float ds = Mathf.DeltaAngle(az * 57.3f, sunA * 57.3f) / 57.3f, sun = Mathf.Exp(-(ds * ds + (e - sunE) * (e - sunE) * 1.6f) * 1.5f);
                        // the clear sky
                        float hi = Mathf.Clamp01(up);
                        var c = Color.Lerp(new Color(0.92f, 0.7f, 0.5f), new Color(0.42f, 0.66f, 0.78f), Mathf.SmoothStep(0f, 1f, hi / 0.3f));
                        c = Color.Lerp(c, new Color(0.13f, 0.36f, 0.66f), Mathf.SmoothStep(0f, 1f, (hi - 0.18f) / 0.65f));
                        c = Color.Lerp(c, new Color(1f, 0.77f, 0.56f), sun * 0.92f);
                        // fair clouds, in long flat flocks
                        if (up > 0.01f)
                        {
                            float qx = dx / (up + 0.16f) * 1.15f, qy = dz / (up + 0.16f) * 1.15f;
                            float f = Fbm(qx * 0.9f + 11f, qy * 1.5f + 5f, 9801, 5), g = Fbm((qx + SunTo.X * 0.16f) * 0.9f + 11f, (qy + SunTo.Y * 0.16f) * 1.5f + 5f, 9801, 4);
                            float cover = Mathf.SmoothStep(0f, 1f, (f - 0.5f) / 0.1f) * Mathf.Clamp01(up / 0.05f), lit = Mathf.Clamp01(0.5f + (f - g) * 5.5f);
                            lit = lit < 0.38f ? 0.12f : lit < 0.62f ? 0.55f : 1f;   // (three flat tones, like paint)
                            var cl = Color.Lerp(new Color(0.56f, 0.48f, 0.56f), new Color(1f, 0.88f, 0.7f), lit);
                            c = Color.Lerp(c, Color.Lerp(cl, new Color(1f, 0.86f, 0.66f), sun * 0.7f), cover * 0.92f);
                        }
                        // the storm: a wall of heaped cloud, gilt where the sun gets at its edge, rain hanging under it
                        float da = Mathf.DeltaAngle(az * 57.3f, stormA * 57.3f) / 57.3f, lump = Fbm(az * 5f + 40f, e * 7f + 3f, 9811, 5);
                        float top = 0.6f * Mathf.Exp(-da * da * 1.15f) * (0.72f + 0.62f * Fbm(az * 2.6f + 9f, 0.5f, 9812, 4)), into = (top - e) / 0.09f + (lump - 0.5f) * 3.2f;
                        if (into > 0f && top > 0.06f)
                        {
                            float bulge = Fbm(az * 9f + 20f, e * 14f, 9813, 4), side = Fbm((az + 0.05f * Mathf.Sign(ds)) * 9f + 20f, (e + 0.03f) * 14f, 9813, 4), li = 0.5f + (bulge - side) * 4f;
                            li = li < 0.35f ? 0f : li < 0.6f ? 0.45f : 1f;
                            var st = Color.Lerp(new Color(0.23f, 0.26f, 0.36f), new Color(0.46f, 0.48f, 0.58f), li);
                            st = Color.Lerp(st, new Color(0.96f, 0.7f, 0.46f), Mathf.Clamp01(1.15f - into * 0.42f) * (0.35f + 0.65f * li) * Mathf.Clamp01(1f - Mathf.Abs(da) * 0.18f));
                            c = Color.Lerp(c, st, Mathf.Clamp01(into * 2.4f) * Mathf.Clamp01(top * 6f));
                        }
                        if (e < 0.2f && Mathf.Abs(da) < 0.8f)
                        {
                            float slant = Hs(Mathf.FloorToInt((az + e * 0.35f) * 90f), 1, 9814) * 0.5f + Hs(Mathf.FloorToInt((az + e * 0.35f) * 34f), 2, 9814) * 0.5f;
                            c = Color.Lerp(c, new Color(0.3f, 0.33f, 0.42f), Mathf.Clamp01(1.2f - Mathf.Abs(da) * 1.5f) * (0.45f + 0.5f * slant) * Mathf.Clamp01((e + 0.01f) / 0.05f) * Mathf.SmoothStep(0f, 1f, (0.2f - e) / 0.12f));
                        }
                        c = Color.Lerp(haze * (1f - 0.24f * Mathf.Exp(-da * da * 2f)), c, Mathf.SmoothStep(0f, 1f, (up + 0.004f) / 0.06f));
                        c.a = 1f;
                        px[j * NU + i] = c;
                    }
                });
            });
            var m = Painted("cove_sky", new Color(1.06f, 1.06f, 1.06f));
            m.SetTexture("_BaseMap", Picture_("cove_sky", NU, NV, sheet, true));
            m.SetVector("_SunDir", Way(SunTo) + Vector3.up * SunUp);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int Nu = 64, Nv = 40;
            const float R = 60f;   // (inside the fog's start; drawn first)
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float tv = (float)j / Nv, up = Mathf.Lerp(-0.1f, 1f, Mathf.Pow(tv, 1.7f)), az = (float)i / Nu * Mathf.PI * 2f - Mathf.PI, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    v.Add(U(V(Math.Cos(az), Math.Sin(az)) * (flat * R), up * R));
                    uv.Add(new Vector2(Mathf.Lerp(0.5f / NU, 1f - 0.5f / NU, (float)i / Nu), tv));
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(new[] { q, q + 1, q + Nu + 2, q, q + Nu + 2, q + Nu + 1 });
                }
            var mesh = new Mesh { name = "cove sky" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            SmuckoDome.Game.World.MeshCheck.Heal(mesh);
            _sky = RockMesh.Put(Root, "sky", mesh, m, false)!.transform;
            // the storm's lightning
            var bolt = new RockMesh();
            Vector3 P(float a, float e) => U(V(Math.Cos(a), Math.Sin(a)) * (Mathf.Cos(e) * 57f), Mathf.Sin(e) * 57f);
            void Zig(float a, float e, float to, float w, int seed)
            {
                for (int k = 0; e > to && k < 14; k++)
                {
                    float a2 = a + 0.05f * (Hs(k, 1, seed) - 0.5f), e2 = e - 0.03f - 0.02f * Hs(k, 2, seed), w2 = w * 0.9f;
                    bolt.Quad(P(a - w, e), P(a + w, e), P(a2 + w2, e2), P(a2 - w2, e2), -P(a, e));
                    if (k == 3 || k == 5)
                        Zig(a2, e2, to + 0.05f, w2 * 0.5f, seed + k * 7);
                    (a, e, w) = (a2, e2, w2);
                }
            }
            Zig(stormA - 0.12f, 0.27f, 0.0f, 0.004f, 9821);
            var flash = Painted("cove_bolt", new Color(3f, 3.2f, 4.2f));
            flash.renderQueue += 1;
            _bolt = bolt.Commit(_sky, "lightning", flash, false)?.GetComponent<Renderer>();
            Shown(_bolt, false);
        }

        /// <summary>Drawn on the sky (PaintedSky.shader); without it, nothing over the game's own.</summary>
        static Material Painted(string name, Color c)
        {
            var src = Resources.Load<Material>(Mats.Dir + "PaintedSky");
            var m = src != null ? new Material(src) : Mats.Unlit(c, null, true);
            m.name = name;
            m.SetColor("_Color", c);
            return m;
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Light? _sun;
        float _sunI, _dark;
        Color _fog;
        readonly List<Vector4> _seaLamps = new List<Vector4>();

        /// <summary>In the cave and the galleon it's darker; the storm flickers; the guns light the water.</summary>
        void LightFrame(float now, double t)
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                var a = new Vector4[8];
                for (int k = 0; k < 8 && k < _seaLamps.Count; k++)
                    a[k] = _seaLamps[k];
                Shader.SetGlobalVectorArray(LampsId, a);
            }
            var cam = Camera.main;
            float dark = 0f;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = V(at.x, at.z * Mathf.Sign(Way(V(0, 1)).z));
                foreach (var sh in T.Shells)
                    for (double s = sh.S0; s <= sh.S1; s += 3.0)
                        if (Vec2.Distance(T.AtLap(s), q) < sh.HalfW + 1.0 && at.y < GroundH(T.AtLap(s)) + sh.High)
                            dark = Mathf.Max(dark, (sh.Id == "cave" ? 1f : 0.7f) * Soft(0.0, 9.0, Math.Min(s - sh.S0, sh.S1 - s) + 3.0));
            }
            _dark = Mathf.MoveTowards(_dark, dark, Time.deltaTime * (Calm.On ? 1.2f : 2.2f));
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                    }
            if (_sun != null)
                RenderSettings.fogColor = Color.Lerp(_fog, _fog * 0.6f, _dark);
            // LARGE: lightning, two or three quick flickers every eight seconds or so. Calm: sheet lightning, far off in the clouds: every eight seconds or so they brighten slowly and darken again (no bolt, no flicker)
            float n = Mathf.Floor(now / 8.3f), u = now - n * 8.3f - 3f * Hs((int)n, 1, 9831), li = (Calm.On ? 0.4f * Calm.Swell(u, 1.5f, 2.5f) : u > 0f && u < 0.45f ? (u < 0.09f || u > 0.16f && u < 0.22f || u > 0.3f ? 1f : 0.15f) * (1f - u) : 0f);
            Shown(_bolt, (Calm.On ? false : li > 0.5f));
            if (_bolt != null)
                _bolt.transform.localRotation = Quaternion.Euler(0, (Hs((int)n, 2, 9831) - 0.5f) * 38f, 0);
            float k2 = Mathf.Lerp(1f, 0.62f, _dark), z = li * 0.16f * (1f - _dark);
            RenderSettings.ambientSkyColor = new Color(0.78f + z, 0.86f + z, 1.12f + z * 1.4f) * k2;
            RenderSettings.ambientEquatorColor = new Color(1.0f, 0.82f, 0.7f) * k2;
            RenderSettings.ambientGroundColor = new Color(0.7f, 0.54f, 0.42f) * k2;
            if (_sky != null && cam != null)
                _sky.position = cam.transform.position;
        }

        public override void Gone()
        {
            if (_hasAmbient)
                RenderSettings.ambientMode = _ambientMode;
            _hasAmbient = false;
            if (_sun != null)
                RenderSettings.fogColor = _fog;
            _sun = null;
        }
    }
}
