using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The sea off Sunny Boardwalk on the last hot evening (Sea.shader, in rose and gold), the sky over it (PictureSky.shader), the light: a low sun
    /// behind the big wheel, long warm shadows, everything facing the water gone the colour of a peach. Indoors it's by the lamps.</summary>
    public sealed partial class BeachView
    {
        /// <summary>Toward the sun (Godot ground direction), and how high it is (degrees).</summary>
        static readonly Vec2 SunTo = Vec2.Normalize(V(0.62, 0.78));
        const double SunDeg = 19.0, SunDrawn = 9.0;

        Material _sea = null!;

        /// <summary>How far p is from the nearest thing standing in the water (0 = touching it): the shore, the pier's legs, the wheel's.</summary>
        double Standing(Vec2 p)
        {
            double d = Math.Max(0.0, Out(p) - 1.2);
            foreach (var q in _legs)
                d = Math.Min(d, Vec2.Distance(p, q) - 0.5);
            return Math.Max(0.0, d);
        }

        readonly List<Vec2> _legs = new List<Vec2>();

        void PlanLegs()
        {
            for (double s = SPier + 6; s < SPierEnd; s += 7.2)
                foreach (double lat in new[] { -8.6, -3.0, 3.0, 8.6 })
                    if (Out(LineAt(s, lat)) > -1.0)
                        _legs.Add(LineAt(s, lat));
        }

        void Sea()
        {
            PlanLegs();
            var src = Resources.Load<Material>(Mats.Dir + "Sea");
            _sea = src != null ? new Material(src) : Plain("sea", new Color(0.16f, 0.3f, 0.36f), 0.85f);
            _sea.name = "beach_sea";
            if (src != null)
            {
                _sea.SetColor("_Deep", new Color(0.07f, 0.13f, 0.24f));
                _sea.SetColor("_Mid", new Color(0.12f, 0.32f, 0.38f));
                _sea.SetColor("_Shoal", new Color(0.4f, 0.55f, 0.5f));
                _sea.SetColor("_Sky", new Color(0.72f, 0.5f, 0.6f));
                _sea.SetColor("_SkySun", new Color(1.25f, 0.68f, 0.42f));
                _sea.SetColor("_Foam", new Color(1f, 0.87f, 0.78f));
                _sea.SetColor("_Sun", new Color(3f, 1.5f, 0.7f));
                _sea.SetFloat("_High", 0.28f);
                _sea.SetVector("_SunDir", Way(SunTo) + Vector3.up * Mathf.Tan((float)SunDrawn * Mathf.Deg2Rad));
                _sea.SetColor("_Flash", Color.black);
            }
            Color Tint(Vec2 p)
            {
                double d = Standing(p), o = Out(p);
                return new Color(1f - (float)Math.Min(1.0, d / 4.2), Soft(0.0, 30.0, o), 0f, Soft(6.0, 40.0, o));
            }
            const double Fine = 2.0;
            const int Cells = 24;
            for (int bz = 0; bz < 6; bz++)
                for (int bx = 0; bx < 5; bx++)
                {
                    double x0 = -20 + bx * Cells * Fine, z0 = -164 + bz * Cells * Fine;
                    Sheet(Cells + 1, Cells + 1, (i, j) => V(x0 + i * Fine, z0 + j * Fine), Tint, p => Out(p) > -1.5);
                }
            // out to the horizon, in ever bigger squares
            const double X0 = -20, X1 = 220, Z0 = -164, Z1 = 124;
            foreach (var (grow, cell, inner) in new[] { (96.0, 8.0, 0.0), (384.0, 32.0, 96.0), (1920.0, 128.0, 384.0) })
            {
                int nx = (int)Math.Round((X1 - X0 + 2 * grow) / cell), nz = (int)Math.Round((Z1 - Z0 + 2 * grow) / cell);
                double cx = (X1 - X0 + 2 * grow) / nx, cz = (Z1 - Z0 + 2 * grow) / nz;
                for (int half = 0; half < 2; half++)
                {
                    int from = half * (nx / 2), n = half == 0 ? nx / 2 : nx - nx / 2;
                    Sheet(n + 1, nz + 1, (i, j) => V(X0 - grow + (from + i) * cx, Z0 - grow + j * cz), p => grow > 100.0 ? new Color(0f, 1f, 0f, grow > 400.0 ? 0.25f : 0.8f) : Tint(p),
                        p => Out(p) > -cell && !(p.X > X0 - inner && p.X < X1 + inner && p.Y > Z0 - inner && p.Y < Z1 + inner), true);
                }
            }
            var bed = new RockMesh();
            bed.Quad(U(V(-2000, 60), -12), U(V(2100, 60), -12), U(V(2100, 2100), -12), U(V(-2000, 2100), -12), Vector3.up, 60f);
            bed.Quad(U(V(110, -2100), -12), U(V(2100, -2100), -12), U(V(2100, 60), -12), U(V(110, 60), -12), Vector3.up, 60f);
            bed.Commit(Root, "sea bed", Mats.Unlit(new Color(0.16f, 0.18f, 0.27f), "beach_bed"), false);
            Offshore();
        }

        void Sheet(int nu, int nv, Func<int, int, Vec2> at, Func<Vec2, Color> tint, Func<Vec2, bool> wet, bool mid = false)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var w = new bool[nu * nv];
            bool any = false;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                    any |= w[j * nu + i] = wet(at(i, j));
            if (!any && !mid)
                return;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    var p = at(i, j);
                    v.Add(U(p, BeachTrack.WaterY));
                    c.Add(w[j * nu + i] || mid ? tint(p) : new Color(1f, 0f, 0f, 0f));
                }
            var t = new List<int>();
            for (int j = 0; j < nv - 1; j++)
                for (int i = 0; i < nu - 1; i++)
                {
                    int a = j * nu + i, b = a + 1, d = a + nu, e = d + 1;
                    if (mid ? wet((at(i, j) + at(i + 1, j + 1)) * 0.5f) : w[a] || w[b] || w[d] || w[e])
                        t.AddRange(new[] { a, b, e, a, e, d });
                }
            if (t.Count == 0)
                return;
            var m = new Mesh { name = "sea" };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetNormals(v.ConvertAll(_ => Vector3.up));
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            var bb = m.bounds;
            bb.Expand(new Vector3(0, 2f, 0));
            m.bounds = bb;
            RockMesh.Put(Root, "sea", m, _sea, false);
        }

        /// <summary>Far out: a liner lit up end to end, going somewhere better; two trawlers; the old pier's burnt stump.</summary>
        void Offshore()
        {
            var m = new PaintMesh();
            Color hull = C3(0.2, 0.18, 0.28), pale = C3(0.86, 0.66, 0.6);
            m.At(U(V(560, 210), -1), Way(Vec2.Normalize(V(-0.35, 0.94))));
            m.Box(new Vector3(0, 7, 0), new Vector3(16, 14, 150), hull);
            for (int k = 0; k < 4; k++)
                m.Box(new Vector3(0, 16.5f + 5 * k, -4 - 3 * k), new Vector3(14 - k, 5, 112 - 18 * k), k % 2 == 0 ? pale : pale * 0.92f);
            foreach (float z in new[] { -26f, 0f, 26f })
                m.Bar(new Vector3(0, 34, z), new Vector3(0, 52, z - 4), 4f, C3(0.62, 0.2, 0.18), 10);
            m.Commit(Root, "liner", false);
            var f = Way(Vec2.Normalize(V(-0.35, 0.94)));
            var side = Vector3.Cross(Vector3.up, f);
            for (int k = 0; k < 40; k++)
                foreach (float sd in new[] { -1f, 1f })
                    Bulb(U(V(560, 210), 12 + 5 * (k % 3)) + f * (-60 + 3 * k) + side * (sd * 8.3f), 0.9f, Warm, 3, 0.05f);
            var t = new PaintMesh();
            foreach (var (x, z, a) in new[] { (300.0, 330.0, 0.4), (430.0, -40.0, 2.2), (240.0, 420.0, 5.0) })
            {
                t.At(U(V(x, z), -1), Quaternion.Euler(0, (float)a * 57f, 0));
                t.Box(new Vector3(0, 1.8f, 0), new Vector3(5, 3.4f, 17), C3(0.22, 0.3, 0.4));
                t.Box(new Vector3(0, 5, -3), new Vector3(3.6f, 3.6f, 4.4f), pale);
                t.Bar(new Vector3(0, 3, 3), new Vector3(0, 13, 3), 0.25f, hull);
                t.Bar(new Vector3(0, 5, 3), new Vector3(0, 11, 9), 0.18f, hull);
            }
            // the pier they didn't rebuild
            for (int k = 0; k < 26; k++)
            {
                var q = V(196 + 5 * (k / 2) + 2 * Hs(k, 1, 9731), -118 + (k % 2) * 9 + 3 * Hs(k, 2, 9731));
                t.At(U(q, -3), Quaternion.identity);
                t.Bar(Vector3.zero, new Vector3(1.2f * (Hs(k, 3, 9731) - 0.5f), 3 + 9 * Hs(k, 4, 9731), 1.2f * (Hs(k, 5, 9731) - 0.5f)), 0.42f, 0.36f, hull, 7, true);
                if (k % 5 == 0)
                    t.Box(new Vector3(3, 7.5f, 0), new Vector3(9, 0.6f, 1.4f), hull);
            }
            t.Commit(Root, "offshore", false);
        }

        // ------------------------------------------------------------------ the sky

        Material? _sky, _skyWas;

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

        /// <summary>A peach and rose evening: a fat low sun, long flat clouds lit from under, mauve overhead with the first stars.</summary>
        void Sky()
        {
            var src = Resources.Load<Material>(Mats.Dir + "PictureSky");
            if (src == null)
                return;   // (the look's own gradient, then)
            const int NU = 1792, NV = 896;
            var sheet = new Pics.Sheet<Color>(NU * NV, px =>
            {
                float sunA = Mathf.Atan2(SunTo.Y, SunTo.X), sunE = (float)SunDrawn * Mathf.Deg2Rad;
                var sun = new Vector3(Mathf.Cos(sunA) * Mathf.Cos(sunE), Mathf.Sin(sunE), Mathf.Sin(sunA) * Mathf.Cos(sunE));
                Pics.Rows(NV, j =>
                {
                    float up = Mathf.Clamp((j + 0.5f) / NV * 2f - 1f, -1f, 1f), flat = Mathf.Sqrt(1f - up * up), h = Mathf.Clamp01(up);
                    for (int i = 0; i < NU; i++)
                    {
                        float az = -((i + 0.5f) / NU - 0.5f) * Mathf.PI * 2f;   // (Godot's: its z is the other way)
                        var d = new Vector3(Mathf.Cos(az) * flat, up, Mathf.Sin(az) * flat);
                        float near = Mathf.Clamp01(Vector3.Dot(d, sun)), glow = Mathf.Pow(near, 6f), round = 0.5f + 0.5f * Mathf.Cos(az - sunA);
                        var low = Color.Lerp(new Color(0.86f, 0.55f, 0.6f), new Color(1f, 0.66f, 0.4f), round * round);
                        var mid = Color.Lerp(new Color(0.63f, 0.47f, 0.68f), new Color(0.97f, 0.56f, 0.52f), round);
                        var c = Color.Lerp(low, mid, Step(0.0f, 0.24f, h));
                        c = Color.Lerp(c, new Color(0.56f, 0.5f, 0.74f), Step(0.16f, 0.55f, h));
                        c = Color.Lerp(c, new Color(0.3f, 0.36f, 0.62f), Step(0.45f, 1f, h));
                        c = Color.Lerp(c, new Color(1f, 0.74f, 0.42f), glow * 0.65f);
                        // clouds: long flat ones, close together toward the horizon
                        if (up > 0.012f)
                        {
                            float k = 1f / (up + 0.13f), qx = d.x * k, qz = d.z * k;
                            // (stretched along the horizon under the sun)
                            float along = qx * -sun.z + qz * sun.x, into = qx * sun.x + qz * sun.z;
                            float f = Fbm(along * 0.55f + 13f, into * 1.7f + 4f, 9801, 5), g = Fbm(along * 0.55f + 13f, (into + 0.16f) * 1.7f + 4f, 9801, 4);
                            float cover = Step(0.49f, 0.66f, f) * Mathf.Clamp01(up / 0.05f) * (1f - 0.6f * Step(0.5f, 0.9f, h));
                            float lit = Mathf.Clamp01(0.5f + (f - g) * 5f);
                            lit = Mathf.Lerp(lit, lit < 0.36f ? 0.2f : lit < 0.62f ? 0.6f : 1f, 0.6f);   // (nearly flat tones, like paint)
                            var dark = Color.Lerp(new Color(0.66f, 0.5f, 0.68f), new Color(0.86f, 0.5f, 0.5f), round * (1f - h));
                            var gold = Color.Lerp(new Color(0.98f, 0.62f, 0.6f), new Color(1f, 0.83f, 0.52f), round);
                            c = Color.Lerp(c, Color.Lerp(dark, gold, lit), cover * 0.9f);
                        }
                        if (h > 0.4f && Hs(i, j, 9811) > 0.9993f)
                            c = Color.Lerp(c, new Color(1f, 0.95f, 0.9f), Step(0.4f, 0.8f, h));
                        // the sun itself, a strip of haze across its foot
                        float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, sun), -1f, 1f)) * Mathf.Rad2Deg;
                        float disc = Step(3.3f, 3.0f, ang);
                        var face = Color.Lerp(new Color(1f, 0.6f, 0.28f), new Color(1f, 0.97f, 0.76f), Step((float)SunDrawn - 3f, (float)SunDrawn + 2.4f, Mathf.Asin(up) * Mathf.Rad2Deg));
                        c = Color.Lerp(c, face * 1.0f, disc);
                        c += new Color(0.5f, 0.27f, 0.1f) * (0.75f * Mathf.Exp(-ang * ang / 60f) * (1f - disc));
                        if (up < 0f)
                            c = Color.Lerp(low, new Color(0.45f, 0.34f, 0.42f), Mathf.Clamp01(-up * 5f));
                        c.a = 1f;
                        px[j * NU + i] = c;
                    }
                });
            });
            var tex = Pic("beach_sky", NU, NV, sheet, false);
            tex.wrapModeV = TextureWrapMode.Clamp;
            _sky = new Material(src) { name = "beach_sky" };
            _sky.SetTexture("_BaseMap", tex);
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        bool _hasAmbient, _watching;
        Light? _sun;
        float _sunI, _fun, _ghost, _staff, _bolts;
        Color _fog;
        float _fog0, _fog1;

        void StartWatching()
        {
            if (_watching)
                return;
            _watching = true;
            if (_sky != null)
            {
                _skyWas = RenderSettings.skybox;
                RenderSettings.skybox = _sky;
            }
            RenderPipelineManager.beginCameraRendering += Watch;
        }

        void Watch(ScriptableRenderContext _, Camera cam)
        {
            if (cam == Camera.main && Root != null)
                LightFrame(cam);
        }

        bool InGhost(Vec2 p, double grow = 0.0)
        {
            var sh = Ghosts;
            var r = T.RoadDist(p);
            double s = Sm(r.I, Seg(p, Wp[r.I], Wp[(r.I + 1) % Wp.Count]).T);
            return r.D < sh.HalfW + 1.0 && s > sh.S0 - grow && s < sh.S1 + grow;
        }

        /// <summary>Out of doors the evening; in the funhouse warm lamps and mirrors; in the ghost train violet; all of it goes by where the picture is taken from.</summary>
        void LightFrame(Camera cam)
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Trilight;
            }
            var at = Root.InverseTransformPoint(cam.transform.position);
            var q = V(at.x, -at.z);
            float fun = InFun(q) && at.y < T.Rooms[0].High ? 1f : 0f, ghost = at.y < Ghosts.High && InGhost(q) ? 1f : 0f, step = Time.deltaTime * 3.2f;
            _fun = Mathf.MoveTowards(_fun, fun, step);
            _ghost = Mathf.MoveTowards(_ghost, ghost, step);
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                        _fog0 = RenderSettings.fogStartDistance;
                        _fog1 = RenderSettings.fogEndDistance;
                    }
            float inn = Mathf.Max(_fun, _ghost);
            if (_sun != null)
            {
                _sun.intensity = _sunI * (1f - 0.99f * inn);   // (never quite off: with no sun at all every material is drawn another way, and the driver prepares each of those as you drive in)
                RenderSettings.fogColor = Color.Lerp(Color.Lerp(_fog, new Color(0.3f, 0.16f, 0.2f), _fun), new Color(0.13f, 0.07f, 0.24f), _ghost);
                RenderSettings.fogStartDistance = Mathf.Lerp(_fog0, 30f, inn);
                RenderSettings.fogEndDistance = Mathf.Lerp(_fog1, 170f, inn);
            }
            Color Air(Color day, Color hall, Color dark) => Color.Lerp(Color.Lerp(day, hall, _fun), dark, _ghost);
            RenderSettings.ambientSkyColor = Air(new Color(0.8f, 0.68f, 0.96f), new Color(1.0f, 0.82f, 0.72f), new Color(0.56f, 0.4f, 0.95f));
            RenderSettings.ambientEquatorColor = Air(new Color(0.98f, 0.7f, 0.66f), new Color(0.95f, 0.72f, 0.62f), new Color(0.5f, 0.34f, 0.85f));
            RenderSettings.ambientGroundColor = Air(new Color(0.74f, 0.5f, 0.46f), new Color(0.7f, 0.5f, 0.46f), new Color(0.36f, 0.26f, 0.6f));
        }

        public override void Gone()
        {
            if (_watching)
                RenderPipelineManager.beginCameraRendering -= Watch;
            if (_watching && _sky != null)
                RenderSettings.skybox = _skyWas;
            _watching = false;
            if (_hasAmbient)
                RenderSettings.ambientMode = _ambientMode;
            _hasAmbient = false;
            if (_sun != null)
            {
                _sun.intensity = _sunI;
                RenderSettings.fogColor = _fog;
                RenderSettings.fogStartDistance = _fog0;
                RenderSettings.fogEndDistance = _fog1;
            }
            _sun = null;
        }

        Light? Lit(Vector3 at, Color c, float range, float power)
        {
            var l = Lights.Omni(Root, new System.Numerics.Vector3(at.x, at.y, -at.z), Col(c.r, c.g, c.b), range, power);
            return l;
        }

        static void Glare(Light? l, float power, Vector3? at = null)
        {
            if (l == null)
                return;
            bool on = power > 0.05f;
            if (l.enabled != on)
                l.enabled = on;
            if (!on)
                return;
            if (at is Vector3 p)
                l.transform.localPosition = p;
            l.intensity = power;
        }
    }
}
