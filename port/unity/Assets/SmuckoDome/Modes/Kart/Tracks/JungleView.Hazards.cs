using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Jungle Ruins' timed hazards as drawn (Core's KartHazards on the race clock, <see cref="JungleMotion"/>): each marks its reach on
    /// the road through its warning and is exactly on it while active (the snakes are in .Snakes); the light, the storm, the sounds.
    /// </summary>
    public sealed partial class JungleView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor");
        static readonly Color WarnC = new Color(2.6f, 0.75f, 0.1f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark, Pool;
            public readonly List<Beast> Beasts = new List<Beast>();
            public readonly List<Renderer> Puffs = new List<Renderer>();
            /// <summary>Which way is off the road from its spot; what else it needs to know.</summary>
            public Vec2 Out;
            public Vector3 From;
            public int K;
        }

        readonly List<Act> _acts = new List<Act>();
        MaterialPropertyBlock? _mpb;
        double _t0;

        double Lap(int seg, double t) => T.Cum[seg] + (T.Cum[seg + 1] - T.Cum[seg]) * t;

        /// <summary>What a mark lies on at p: the road, or the water over it.</summary>
        double Top(Vec2 p)
        {
            double y = Lie(p);
            var (dip, s) = T.DipAt(p);
            var sh = Shell("flooded_tunnel");
            if (dip != null)
                return s > sh.S0 && s < sh.S1 && y < -dip.Depth + 0.25 ? y + TunnelWet : y;
            return RiverDist(p) < 21.0 ? Math.Max(y, JungleTrack.WaterY + 0.03 + 0.24 * _flood) : y;
        }

        Vector3 O(Vec2 p, double lift) => U(p, Top(p) + lift);

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            var warn = Mats.Glowing(new Color(0.2f, 0.07f, 0.02f), WarnC, "jungle_warn");
            var spray = SoftPuff.Mat(new Color(0.94f, 1f, 0.97f, 0.7f), "jungle_spray");
            var brown = SoftPuff.Mat(new Color(0.86f, 0.74f, 0.52f, 0.75f), "jungle_brown_spray");
            var spark = Mats.Glowing(new Color(0.5f, 1f, 0.9f), (Calm.On ? new Color(0.7f, 1.9f, 1.6f) : new Color(1.6f, 4.2f, 3.6f)), "jungle_spark");
            var wet = Mats.Lit(new Color(0.62f, 0.9f, 0.85f, 0.6f), "jungle_wet");
            wet.SetFloat("_Smoothness", 0.95f);
            var silt = Mats.Lit(new Color(0.5f, 0.36f, 0.17f, 0.82f), "jungle_silt");
            silt.SetFloat("_Smoothness", 0.9f);
            var sand = Plain("jungle_quicksand", Color.white, 0.55f);
            sand.SetTexture("_BaseMap", SandPic());
            sand.SetVector(MapSt, new Vector4(0.25f, 0.25f, 0.5f, 0.5f));
            Mesh disc = RockMesh.Ring(0f), ring = RockMesh.Ring(0.88f);
            var ids = new Dictionary<string, int>();
            foreach (var h in T.Hazards)
            {
                ids.TryGetValue(h.Id, out int nth);
                ids[h.Id] = nth + 1;
                var road = OnRoad(h.A);
                var o = new Act { H = h, K = nth, Body = Node("hazard " + h.Id), Out = Vec2.Distance(h.A, road) > 0.1f ? Vec2.Normalize(h.A - road) : V(1, 0) };
                if (h.R > 0.0 && h.A == h.B)
                {
                    o.Mark = RockMesh.Put(Root, "warning", ring, warn, false)!.GetComponent<Renderer>();
                    o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                }
                else if (h.Id != "torrent")
                    o.Mark = Strip(h, warn);
                Renderer Pool(Material m, Mesh? mesh = null) => RockMesh.Put(o.Body, "pool", mesh ?? disc, m, false)!.GetComponent<Renderer>();
                switch (h.Id)
                {
                    case "stone_breath":
                    {
                        float best = 1e9f;
                        foreach (var (at, p, _) in _mouths)
                            if (Vec2.Distance(p, h.A) < best)
                                (best, o.From) = (Vec2.Distance(p, h.A), at);
                        Puffs(o, 26, _flame);
                        break;
                    }
                    case "crocodile": case "stray_crocodile":
                        o.Beasts.Add(Rig(h.Id, nth, o.Body));
                        Puffs(o, 6, h.Id == "crocodile" ? spray : brown);
                        break;
                    case "cascade": o.Pool = Pool(wet); Puffs(o, 30, spray); break;
                    case "blade": Blade(o.Body); break;
                    case "darts":
                    {
                        var m = new WildMesh();
                        m.Limb(new Vector3(0, 0, -0.6f), new Vector3(0, 0, 0.5f), 0.035f, 0.035f, S.Birch, 5).Limb(new Vector3(0, 0, 0.45f), new Vector3(0, 0, 0.75f), 0.08f, 0.0f, S.Dark, 5);
                        foreach (float a in new[] { 0f, 60f, 120f })
                            m.Box(new Vector3(0, 0, -0.5f), new Vector3(0.24f, 0.012f, 0.28f), S.Bloom, Quaternion.Euler(0, 0, a), 0.6f);
                        var mesh = m.ToMesh("dart");
                        for (int k = 0; k < 8; k++)
                            o.Puffs.Add(RockMesh.Put(o.Body, "dart", mesh, WildMesh.Mat, false)!.GetComponent<Renderer>());
                        break;
                    }
                    case "stone_wheel": Wheel(o.Body); break;
                    case "falling_block":
                    {
                        var m = new RockMesh();
                        var g = new RockMesh();
                        float e = (float)h.HalfL;
                        m.Quad(new Vector3(-e, 0, -e), new Vector3(e, 0, -e), new Vector3(e, 0, e), new Vector3(-e, 0, e), Vector3.down, 11f);
                        m.Quad(new Vector3(-e, 2.2f, -e), new Vector3(e, 2.2f, -e), new Vector3(e, 2.2f, e), new Vector3(-e, 2.2f, e), Vector3.up, 11f);
                        foreach (var (n, t) in new[] { (Vector3.forward, Vector3.right), (Vector3.back, Vector3.left), (Vector3.right, Vector3.back), (Vector3.left, Vector3.forward) })
                        {
                            int v = g.Vertex(n * e - t * e, n, new Vector2(0, 0.505f), 1f);
                            g.Vertex(n * e + t * e, n, new Vector2(0.5f, 0.505f), 1f);
                            g.Vertex(n * e + t * e + Vector3.up * 2.2f, n, new Vector2(0.5f, 0.745f), 1f);
                            g.Vertex(n * e - t * e + Vector3.up * 2.2f, n, new Vector2(0, 0.745f), 1f);
                            if (Vector3.Dot(Vector3.Cross(t, Vector3.up), n) > 0f) { g.Index(v, v + 1, v + 2); g.Index(v, v + 2, v + 3); }
                            else { g.Index(v, v + 2, v + 1); g.Index(v, v + 3, v + 2); }
                        }
                        m.Commit(o.Body, "block", _blocks);
                        g.Commit(o.Body, "block carved", _glyphs);
                        new WildMesh().Limb(new Vector3(-0.8f, 2.1f, 0), new Vector3(-0.8f, 9f, 0), 0.07f, 0.07f, S.Rope, 5).Limb(new Vector3(0.8f, 2.1f, 0), new Vector3(0.8f, 9f, 0), 0.07f, 0.07f, S.Rope, 5).Commit(o.Body, "ropes", false);
                        Puffs(o, 8, spray);
                        break;
                    }
                    case "electric_eel":
                        o.Pool = Pool(Mats.Unlit(new Color(0.12f, 0.9f, 0.7f, 0.5f), "jungle_eel_glow", true, true));
                        o.Beasts.Add(Rig(h.Id, nth, o.Body));
                        for (int k = 0; k < 10; k++)
                            o.Puffs.Add(RockMesh.Put(o.Body, "spark", Bolt(k), spark, false)!.GetComponent<Renderer>());
                        break;
                    case "quicksand": o.Pool = Pool(sand); break;
                    case "hornets":
                        foreach (var slot in T.Slots)
                            for (int k = 0; slot.Id == "hornet" && k < slot.Count; k++)
                                o.Beasts.Add(Rig("hornet", k, o.Body));
                        break;
                    case "torrent": Puffs(o, 18, brown); break;
                    case "drift_tree":
                    {
                        // a root ball the size of its disc, a stump of trunk standing out of it
                        var m = new WildMesh();
                        m.Limb(new Vector3(0, 0.1f, -1.25f), new Vector3(0, 0.25f, 1.0f), 0.62f, 0.55f, S.Bark, 10, nth, 0.12f, true, 0.3f, 0.7f);
                        for (int k = 0; k < 13; k++)
                        {
                            float a = k * 2.4f, r = 0.75f + 0.5f * Hs(k, nth, 7451);
                            m.Limb(new Vector3(0, 0.1f, -0.7f), new Vector3(Mathf.Cos(a) * r, 0.1f + Mathf.Sin(a) * r, -1.0f - 0.25f * Hs(k, nth, 7452)), 0.17f, 0.03f, S.Bark, 5, k, 0.1f, false, 0.2f, 0.6f);
                        }
                        m.Limb(new Vector3(0, 0.4f, 0.5f), new Vector3(0.5f, 1.2f, 0.9f), 0.14f, 0.06f, S.Bark, 5);
                        Fern(m, new Vector3(0.5f, 1.15f, 0.9f), 0.7f, nth);
                        m.Commit(o.Body, "drift tree");
                        Puffs(o, 6, brown);
                        break;
                    }
                    case "surge":
                    {
                        var m = new RockMesh();   // (its slick: ragged at its edges, inside its box)
                        const int N = 28;
                        Vector3 P(int k)
                        {
                            float a = k % N * Mathf.PI * 2f / N, c = Mathf.Cos(a), q = Mathf.Sin(a), e = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 4f) + Mathf.Pow(Mathf.Abs(q), 4f), 0.25f) * (0.9f + 0.1f * Hs(k % N, nth, 7453));
                            return new Vector3(q * e * (float)h.HalfW, 0, c * e * (float)h.HalfL);
                        }
                        for (int k = 0; k < N; k++)
                            m.Tri(Vector3.zero, P(k), P(k + 1), Vector3.up, 4f);
                        o.Pool = Pool(silt, m.ToMesh("surge"));
                        Puffs(o, 20, brown);
                        break;
                    }
                }
                _acts.Add(o);
            }
        }

        void Puffs(Act o, int n, Material m)
        {
            for (int k = 0; k < n; k++)
                o.Puffs.Add(RockMesh.Put(Root, "puff", SoftPuff.Quad, m, false)!.GetComponent<Renderer>());
        }

        static Mesh Bolt(int seed)
        {
            var m = new RockMesh();
            var p = Vector3.zero;
            float a = seed * 2.4f;
            for (int k = 0; k < 5; k++)
            {
                float b = a + 1.6f * (Hs(seed, k, 7461) - 0.5f);
                var q = p + new Vector3(Mathf.Cos(b), 0.5f * (Hs(seed, k + 9, 7461) - 0.35f), Mathf.Sin(b)) * 0.42f;
                m.Quad(p - Vector3.up * 0.035f, p + Vector3.up * 0.035f, q + Vector3.up * 0.03f, q - Vector3.up * 0.03f, Vector3.Cross(Vector3.up, q - p));
                m.Quad(p - Vector3.up * 0.035f, p + Vector3.up * 0.035f, q + Vector3.up * 0.03f, q - Vector3.up * 0.03f, Vector3.Cross(q - p, Vector3.up));
                p = q;
            }
            return m.ToMesh("bolt");
        }

        /// <summary>Wet sand going round and down.</summary>
        static Texture2D SandPic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {   // (the disc's own metres: uv -2..2, so one turn of it to the picture)
                        float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                        float w = 0.5f + 0.5f * Mathf.Sin(a * 3f + r * 17f), g = 0.5f + 0.5f * w + 0.06f * Hs(x / 2, y / 2, 7462);
                        var c = Color.Lerp(new Color(0.1f, 0.065f, 0.025f), new Color(0.56f, 0.37f, 0.15f), Mathf.Clamp01(r * 1.15f)) * g;
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Picture_("jungle_quicksand", N, N, sheet);
        }

        const float BladeArm = 32.6f;

        /// <summary>The great blade on its arm: the pivot at the origin, the blade BladeArm down it, broad side along z's swing.</summary>
        void Blade(Transform body)
        {
            var m = new WildMesh();
            m.Limb(new Vector3(0, 0.6f, 0), new Vector3(0, -BladeArm + 2.2f, 0), 0.16f, 0.13f, S.Dark, 7, 1, 0f, true, 0.5f, 0.8f).Limb(new Vector3(-1.4f, 0, 0), new Vector3(1.4f, 0, 0), 0.34f, 0.34f, S.Plank, 9, 1, 0f, true, 0.3f, 0.7f).Limb(new Vector3(0, -BladeArm + 2.5f, 0), new Vector3(0, -BladeArm + 1.7f, 0), 0.3f, 0.36f, S.Gold, 8, 1, 0f, true);
            m.Commit(body, "arm");
            var steel = Plain("jungle_steel", new Color(0.72f, 0.77f, 0.8f), 0.75f, 0.4f);
            var b = new RockMesh();
            const int N = 22;
            // a crescent in the swing's plane: a round cutting edge below, its horns up either side, thin at the edge
            Vector3 Outer(int k) { float a = Mathf.Lerp(-1.75f, 1.75f, (float)k / N); return new Vector3(0, -BladeArm + 1.55f - Mathf.Cos(a) * 1.4f, Mathf.Sin(a) * 1.4f); }
            Vector3 Inner(int k, float s) { float a = Mathf.Lerp(-1.75f, 1.75f, (float)k / N), t = Mathf.Abs((float)k / N * 2f - 1f); return new Vector3(s * 0.1f * (1f - t), -BladeArm + 1.55f + 0.42f * (1f - t) - Mathf.Cos(a) * Mathf.Lerp(0.95f, 1.4f, t), Mathf.Sin(a) * Mathf.Lerp(0.92f, 1.4f, t)); }
            for (int k = 0; k < N; k++)
                foreach (float s in new[] { -1f, 1f })
                    b.Quad(Outer(k), Outer(k + 1), Inner(k + 1, s), Inner(k, s), new Vector3(s, 0, 0), 3f);
            var hub = new WildMesh();
            foreach (float q in new[] { -0.32f, 0f, 0.32f })
                hub.Limb(new Vector3(0, -BladeArm + 2.1f, q * 0.4f), new Vector3(0, -BladeArm + 1.0f, q), 0.13f, 0.11f, S.Gold, 6, 1, 0f, true);
            hub.Commit(body, "blade hub");
            b.Commit(body, "blade", steel);
        }

        /// <summary>A wheel of stone, standing, its axle along x: it rolls along z. Carved rings on both sides.</summary>
        void Wheel(Transform body)
        {
            var m = new WildMesh();
            const int N = 28;
            const float R = 1.6f, H = 0.5f;
            Vector3 P(int k, float r, float x) => new Vector3(x, Mathf.Sin(k * Mathf.PI * 2f / N) * r, Mathf.Cos(k * Mathf.PI * 2f / N) * r);
            for (int k = 0; k < N; k++)
            {
                m.Quad(P(k, R, -H), P(k + 1, R, -H), P(k + 1, R, H), P(k, R, H), P(k, 1f, 0), k % 7 == 0 ? S.Mossy : S.Ruin, 0.35f, 0.6f, k * 0.2f, k * 0.2f + 0.2f);
                foreach (float s in new[] { -1f, 1f })
                    foreach (var (r0, r1, x0, x1, st, sh) in new[] { (R, 1.3f, H, H, S.Ruin, 0.6f), (1.3f, 1.15f, H, H - 0.1f, S.Dark, 0.3f), (1.15f, 0.6f, H - 0.1f, H - 0.1f, k % 4 < 2 ? S.Ruin : S.Mossy, 0.45f), (0.6f, 0.5f, H - 0.1f, H + 0.06f, S.Dark, 0.4f), (0.5f, 0f, H + 0.06f, H + 0.06f, S.Gold, 0.6f) })
                        m.Quad(P(k, r0, s * x0), P(k + 1, r0, s * x0), P(k + 1, r1, s * x1), P(k, r1, s * x1), new Vector3(s, 0, 0), st, sh, sh + 0.1f);
            }
            m.Commit(body, "wheel");
        }

        /// <summary>The strip a moving one sweeps, over the road: its two edges, and chevrons the way it comes.</summary>
        Renderer? Strip(KartHazard h, Material warn)
        {
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            float reach = h.R > 0.0 ? h.Sway ? 0f : (float)h.R : (float)h.HalfL, half = h.R > 0.0 ? (float)h.R : (float)h.HalfW;
            Vec2 a = h.A - d * reach, b = h.B + d * reach, n = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b);
            int parts = Math.Max(1, (int)(len / 1.2f));
            var m = new RockMesh();
            Vector3 Q(Vec2 p) => O(p, 0.13);
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts);
                if (RoadDist((p + q) * 0.5f) > W * 0.5 + 0.8)
                    continue;
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(Q(p + n * s * half), Q(q + n * s * half), Q(q + n * s * (half - 0.2f)), Q(p + n * s * (half - 0.2f)), Vector3.up);
                if (k % 2 == 0)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vec2 tip = (p + q) * 0.5f + d * 0.55f, tail = (p + q) * 0.5f - d * 0.25f + n * s * half * 0.55f;
                        m.Quad(Q(tip), Q(tail), Q(tail - d * 0.3f), Q(tip - d * 0.3f), Vector3.up);
                    }
            }
            return m.Commit(Root, "warning", warn, false)?.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            RiverFrame(t, now);
            SnakeFrame(t, now);
            BeastFrame(t, now);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            FireFrame(now);
            LightFrame();
            AirFrame(now);
            Sounds(_t0, t);
            _t0 = t;
        }

        /// <summary>Puff k of o along its life f (0..1): where, how big; it fades in and out.</summary>
        void Puff(Act o, int k, bool on, float f, Vector3 at, float size, float roll, float much = 1f)
        {
            var r = o.Puffs[k];
            Shown(r, on);
            if (!on)
                return;
            r.transform.localPosition = at;
            r.transform.localScale = Vector3.one * size;
            SoftPuff.Face(r.transform, roll);
            SoftPuff.Fade(r, _mpb!, much * Mathf.Min(1f, Mathf.Min(f * 6f, 2.2f * (1f - f))));
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            if (o.Mark != null)
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    _mpb!.Clear();
                    _mpb.SetColor(EmitId, WarnC * mark);
                    o.Mark.SetPropertyBlock(_mpb);
                    if ((warn || on) && h.R > 0.0 && h.A == h.B)
                        o.Mark.transform.localPosition = O(p, 0.13);
                }
            }
            var b = o.Body;
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * (float)u : 0f;
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            switch (h.Id)
            {
                case "stone_breath":
                {
                    // out of the head's mouth, over its half of the road and no farther
                    float f = on ? Mathf.Min(1f, (float)u * 9f) * Mathf.Min(1f, (1f - (float)u) * 7f) : 0f;
                    var end = h.A - o.Out * (float)(h.HalfW - 0.5);
                    var to = L(end, 0.7);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = Mathf.Repeat(Hs(k, 1, 7471) + now * (Calm.On ? 0.5f : 1.9f), 1f), side = (Hs(k, 2, 7471) - 0.5f) * 2f, w = warn ? 0.16f : a;
                        var at = Vector3.Lerp(o.From, to, warn ? 0.05f * a : a);
                        at += (U(h.Dir) - U(Vec2.Zero)) * (side * 1.05f * w * (float)h.HalfL) + Vector3.up * (0.9f * w * (1f - w) + 0.5f * Hs(k, 3, 7471) * w);
                        Puff(o, k, on && f > 0.02f || warn && k < 7, a, at, (warn ? 0.35f + 0.6f * (float)u : (0.7f + 2.0f * a) * f), k * 40f + now * 90f, on ? 0.9f : 0.7f);
                    }
                    break;
                }
                case "crocodile":
                case "stray_crocodile":
                {
                    // under the water to its spot; up out of it, jaws going; down again (a stray lies there washed up)
                    bool stray = h.Id == "stray_crocodile";
                    double f = ManorMotion.Out(h, t, h.Warn, 1.3), up = on ? 1.0 : warn ? ManorMotion.Smooth(h.Warn - 0.25, h.Warn, u * h.Warn) : 1.0 - ManorMotion.Smooth(0.0, 0.6, KaboomMotion.Since(h, t));
                    if (KaboomMotion.Into(h, t) < 0.0)
                        up = 0.0;
                    var q = o.Beasts[0];
                    Shown(b, f > 0.01);
                    var home = p + o.Out * (stray ? 9f : 8f);
                    if (stray)
                        home = OnRoad(p) + Vec2.Normalize(p - OnRoad(p)) * 11f;
                    var at = Vec2.Lerp(home, p, (float)f);
                    var face = Vec2.Normalize(p - home);
                    double low = stray ? 0.05 : -0.62;
                    b.localPosition = O(at, GdMath.Lerp(low, stray ? 0.1 : 0.0, up) + (on ? 0.16 * Math.Abs(Math.Sin(now * 9.0)) : 0.0));
                    // (its middle on the spot, its length kept to the disc: it rears and thrashes round)
                    b.localScale = Vector3.one * 0.85f;
                    b.localRotation = Along(face) * Quaternion.Euler(-26f * (float)up * (stray ? 0.4f : 1f), on ? 34f * Mathf.Sin(now * 7f) : 6f * Mathf.Sin(now * 8f), on && stray ? 16f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f)) : 0f);
                    q.Head!.localRotation = Quaternion.Euler(-(8f + 44f * (float)up * Mathf.Abs(Mathf.Sin(now * 9f))), 0, 0);
                    q.Hind!.localRotation = Quaternion.Euler(-20f * (float)up, 30f * Mathf.Sin(Beat(b, now, on ? 11f : 6f)), 0);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = Mathf.Repeat(Hs(k, 1, 7472) + now * (Calm.On ? 0.5f : 1.4f), 1f), w = k * 2.4f;
                        Puff(o, k, on || warn && k < 5, a, O(at + V(Math.Cos(w), Math.Sin(w)) * (1.2f + 0.9f * a), 0.1 + (on ? 0.8 : 0.3) * a * (1f - a) * 3f), (on ? 0.55f : 0.4f) * (0.6f + a), w * 57f, on ? 0.7f : 0.5f);
                    }
                    break;
                }
                case "cascade":
                {
                    // the curtain throws a sheet over the road: from the fall, up and down on its spot
                    double f = ManorMotion.Out(h, t, 0.3, 1.2);
                    b.localPosition = L(p, 0.1);
                    o.Pool!.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R) * Mathf.Max(0.02f, (float)f);
                    Shown(o.Pool, f > 0.02);
                    var from = U(p + V(0, 5.8), 7.5);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = Mathf.Repeat(Hs(k, 1, 7473) + now * (Calm.On ? 0.5f : 1.5f), 1f), w = k * 2.4f, r = (float)h.R * 0.75f * Mathf.Sqrt(Hs(k, 2, 7473));
                        var to = L(p + V(Math.Cos(w) * r, Math.Sin(w) * r), 0.3);
                        Puff(o, k, on || warn && k < 9, a, Vector3.Lerp(from, to, warn ? a * 0.35f : a) + Vector3.up * (2.4f * a * (1f - a)), 0.7f + 1.0f * a, w * 57f, on ? 1f : 0.6f);
                    }
                    break;
                }
                case "blade":
                {
                    // while it's on, its edge is right over its hazard; else drawn up and back to one side
                    var mid = Vec2.Lerp(h.A, h.B, 0.5f);
                    double f = ManorMotion.Out(h, t, 0.75, 1.6), x = Vec2.Dot(p - mid, d);
                    double a = GdMath.Lerp(-38.0 - 2.0 * Math.Sin(now * 0.8), Math.Asin(Math.Clamp(x / BladeArm, -1.0, 1.0)) * 180.0 / Math.PI, f);
                    b.localPosition = U(mid, 33.4);
                    b.localRotation = Along(d) * Quaternion.Euler(-(float)a, 0, 0) * Quaternion.Euler(jolt * 0.4f, 0, 0);
                    break;
                }
                case "darts":
                {
                    b.localPosition = Vector3.zero;
                    var road = OnRoad(h.A);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        var r = o.Puffs[k];
                        Shown(r, on);
                        if (!on)
                            continue;
                        float a = Mathf.Repeat(Hs(k, 1, 7474) + now * 2.6f, 1f), side = ((k % 4 + 0.5f) / 4f * 2f - 1f) * ((float)h.HalfL - 0.15f);
                        var at = Vec2.Lerp(road + o.Out * 11.4f, road + o.Out * 0.8f, a) + h.Dir * side;
                        r.transform.localPosition = U(at, Lie(road) + (k < 4 ? 0.65 : 1.3) + 0.25 * a * (1.0 - a));
                        r.transform.localRotation = Along(-o.Out) * Quaternion.Euler(0, 0, now * 700f);
                    }
                    break;
                }
                case "stone_wheel":
                {
                    double x = Vec2.Dot(p - h.A, d);
                    b.localPosition = U(p, Lie(OnRoad(h.A)) + 1.6);
                    b.localRotation = Along(d) * Quaternion.Euler((float)(x / 1.6 * 57.3) + jolt * 3f, 0, 0);
                    break;
                }
                case "falling_block":
                {
                    double high = VaultRoof - Lie(p) - 0.35, y = JungleMotion.BlockY(h, t, high, out double shake);
                    b.localPosition = O(p, y + 0.02) + new Vector3(0.05f * Mathf.Sin(now * (Calm.On ? 3f : 51f)), 0, 0.05f * Mathf.Sin(now * (Calm.On ? 2.3f : 43f))) * (float)shake;
                    b.localRotation = Along(h.Dir);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = (float)u * 2.4f, w = k * 0.785f;
                        Puff(o, k, on && a < 1f, a, O(p + V(Math.Cos(w), Math.Sin(w)) * (1.9f + 1.0f * a), 0.3 + 0.5 * a), 0.9f + a, w * 57f, 0.8f);
                    }
                    break;
                }
                case "electric_eel":
                {
                    double f = warn ? 0.25 + 0.45 * u : on ? 1.0 : 0.16;
                    b.localPosition = O(p, 0.02);
                    float r = (float)h.R * (on ? 1f : 0.55f + 0.3f * (float)f);
                    o.Pool!.transform.localScale = new Vector3(r, 1f, r);
                    _mpb!.Clear();
                    _mpb.SetColor(BaseId, Calm.Glow(o.Pool, new Color(0.12f, 0.9f, 0.7f, 0.5f) * (float)(f * (on ? Calm.On ? 1.5 : 1.6 + 0.9 * Math.Sin(now * 47.0) : 1.0)), true));
                    o.Pool.SetPropertyBlock(_mpb);
                    var q = o.Beasts[0];
                    float a = Beat(b, now, on ? 4.5f : 1.1f);
                    q.Body.localPosition = new Vector3(Mathf.Cos(a) * 0.85f, on ? 0.02f + 0.25f * Mathf.Abs(Mathf.Sin(now * 6f)) : -0.3f, Mathf.Sin(a) * 0.85f);
                    q.Body.localRotation = Quaternion.Euler(0, -a * 57.3f, 0);
                    q.Body.localScale = Vector3.one * 0.62f;
                    q.Head!.localRotation = Quaternion.Euler(0, 14f * Mathf.Sin(now * 7f), 0);
                    q.Hind!.localRotation = Quaternion.Euler(0, 26f * Mathf.Sin(now * 7f - 1f), 0);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        // (its arcs stand round it, a few in the warning, most of them while it bites; they grow and shrink, they don't crackle)
                        int beat = (Calm.On ? 0 : (int)(now * 15f)) + k * 3;
                        float lit = Calm.Level(o.Puffs[k], Hs(beat, k, 7475) < (on ? 0.75f : warn ? Calm.On ? 0.35f : 0.28f * (float)u : 0f) ? 1f : 0f);
                        Shown(o.Puffs[k], lit > 0.02f);
                        if (lit > 0.02f)
                        {
                            o.Puffs[k].transform.localScale = Vector3.one * lit;
                            o.Puffs[k].transform.localRotation = Quaternion.Euler(0, Hs(beat, k, 7476) * 360f, 0);
                            o.Puffs[k].transform.localPosition = new Vector3(0, 0.25f + 0.35f * Hs(beat, k, 7477), 0);
                        }
                    }
                    break;
                }
                case "quicksand":
                {
                    double f = ManorMotion.Out(h, t, h.Warn * 0.8, 1.6);
                    b.localPosition = L(p, 0.1);
                    b.localRotation = Quaternion.Euler(0, now * 60f, 0);
                    Shown(o.Pool, f > 0.02);
                    o.Pool!.transform.localScale = new Vector3((float)(h.R * f), 1f, (float)(h.R * f));
                    break;
                }
                case "hornets":
                {
                    bool there = ManorMotion.Crossing(h, t, 1.0, 1.0, out var at, out double fade);
                    var nest = NestTree() + d * 1.8f;
                    for (int k = 0; k < o.Beasts.Count; k++)
                    {
                        var q = o.Beasts[k].Body;
                        // (some always about the nest; the rest go with the cloud)
                        bool home = !there && k % 4 == 0;
                        Shown(q, there || home);
                        if (!there && !home)
                            continue;
                        float a = now * (3f + 3f * Hs(k, 1, 7478)) + k, e = now * (2f + 3f * Hs(k, 2, 7478)) + k * 2f, r = (home ? 0.9f : (float)h.R * 0.92f) * (0.35f + 0.65f * Hs(k, 3, 7478));
                        var c = home ? U(nest, 5.2) : Vector3.Lerp(U(nest, 5.2), O(at, 1.25), (float)Math.Min(1.0, fade * 1.2));
                        q.localPosition = c + new Vector3(Mathf.Cos(a) * Mathf.Cos(e), 0.8f * Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)) * r;
                        q.localRotation = Quaternion.Euler(0, -a * 57f, 0);
                        q.localScale = Vector3.one * 1.35f;
                    }
                    break;
                }
                case "torrent":
                {
                    double f = on ? 1.0 : warn ? 0.3 * u : 0.0;
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = Mathf.Repeat(Hs(k, 1, 7479) + now * 0.8f, 1f);
                        var at = h.A + h.Dir * (float)(h.HalfL * (1f - 2f * a)) + new Vec2(-h.Dir.Y, h.Dir.X) * (float)(h.HalfW * 2.4 * (Hs(k, 2, 7479) - 0.5));
                        Puff(o, k, k < o.Puffs.Count * f, a, O(at, 0.25 + 0.3 * Math.Abs(Math.Sin(now * 6.0 + k))), 1.5f + 0.8f * Hs(k, 3, 7479), k * 50f, 0.8f);
                    }
                    break;
                }
                case "drift_tree":
                {
                    bool there = ManorMotion.Crossing(h, t, 0.7, 0.7, out var at, out double fade);
                    Shown(b, there);
                    if (there)
                    {
                        b.localPosition = O(at, 0.35 - 1.6 * (1.0 - Math.Min(1.0, fade * 2.0)) + 0.13 * Math.Sin(now * 5.0 + o.K));
                        b.localRotation = Along(-d) * Quaternion.Euler(7f * Mathf.Sin(now * 4f + o.K), 9f * Mathf.Sin(now * 1.7f + o.K), 14f * Mathf.Sin(now * 2.3f + o.K));
                    }
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = Mathf.Repeat(Hs(k, 1, 7480) + now * (Calm.On ? 0.5f : 1.6f), 1f);
                        Puff(o, k, there, a, O(at + d * 1.2f + new Vec2(-d.Y, d.X) * (2.2f * (Hs(k, 2, 7480) - 0.5f)), 0.2 + 0.5 * a), 0.7f + 0.7f * a, k * 60f, 0.8f);
                    }
                    break;
                }
                case "surge":
                {
                    double f = ManorMotion.Out(h, t, 0.7, 2.0);
                    b.localPosition = L(p, 0.1);
                    b.localRotation = Along(h.Dir);
                    Shown(o.Pool, f > 0.02);
                    o.Pool!.transform.localScale = new Vector3((float)Math.Max(0.05, f), 1f, (float)Math.Max(0.05, 0.4 + 0.6 * f));
                    var edge = OnRoad(p) + o.Out * 7.5f;
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float a = Mathf.Repeat(Hs(k, 1, 7481) + now * (Calm.On ? 0.5f : 1.1f), 1f);
                        var c = Vec2.Lerp(edge, p - o.Out * (float)(h.HalfW * 0.8), a) + h.Dir * (float)(h.HalfL * 1.8 * (Hs(k, 2, 7481) - 0.5));
                        Puff(o, k, on || warn && k < 5, a, L(c, 0.25 + 2.6 * a * (1.0 - a) * (on ? 1.0 : 0.3)), 0.9f + 0.7f * a, k * 50f, 0.8f);
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ sound and shaking

        /// <summary>The gong shakes the ground; a wheel, a block and a snake shake it close by.</summary>
        public override double ShakeAt(Vec3 p)
        {
            if (T.Erupt == null)
                return 0.0;
            var q = new Vec2(p.X, p.Z);
            double near = 0.0;
            foreach (var h in T.Hazards)
                if ((h.Id == "stone_wheel" || h.Id == "falling_block" || h.Id == "great_snake") && h.At(_t0) is var (s, u) && s == KartHazardState.Active && u < 0.4)
                    near = Math.Max(near, 1.0 - Vec2.Distance(q, h.Pos(_t0)) / 18.0);
            return Math.Min(0.1, 0.045 * KaboomMotion.Rumble(T.Erupt, _t0) + 0.05 * near);
        }

        /// <summary>What starts between two frames' clocks plays once, on this peer only (the clock is everyone's).</summary>
        void Sounds(double t0, double t)
        {
            if (AudioSystem.I == null || AudioSystem.Silent || t <= t0 || t - t0 > 0.5)
                return;
            bool At(KartHazard h, double c)
            {
                double b = KaboomMotion.Into(h, t);
                return b >= c && b - (t - t0) < c;
            }
            var cam = Camera.main;
            Vec3 Here(Vector3 off)
            {
                var a = (cam != null ? Root.InverseTransformPoint(cam.transform.position) : Vector3.zero) + off;
                return new Vec3(a.x, a.y, a.z * Mathf.Sign(U(V(0, 1)).z));
            }
            if (T.Erupt is KartHazard e)
            {
                for (int k = 0; k < 3; k++)
                    if (At(e, 0.02 + k))   // the gong, heard everywhere
                        AudioSystem.At("dl_bell", Here(new Vector3(0, 6, 9)), 1.0, 0.55);
                for (int k = 0; k < 9; k++)
                    if (At(e, e.Warn + k))
                        AudioSystem.At("ltw_splash", Here(new Vector3(9f * Mathf.Cos(k * 2.4f), -1, 9f * Mathf.Sin(k * 2.4f))), 0.5, 0.7 + 0.2 * Hs(k, 1, 7491));
                if (At(e, 0.6))
                    AudioSystem.At("fil_en_screech", Here(new Vector3(-8, 5, 4)), 0.5, 0.8);   // (the monkeys)
            }
            // the fall, always roaring
            if (cam != null && Math.Floor(t / 0.9) != Math.Floor(t0 / 0.9))
            {
                var c = Here(Vector3.zero);
                var w = V(Math.Clamp(c.X, 62.0, 92.0), -145);
                if (Vec2.Distance(V(c.X, c.Z), w) < 60f)
                    AudioSystem.At("ltw_water", W3(w, 2.0), 0.9, 0.62 + 0.1 * Hs((int)(t / 0.9), 2, 7491));
            }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.8, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, 1.0, 1.0);
                }
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none).</summary>
        static readonly (string Id, string Warn, string Hit)[] Cues =
        {
            ("stone_breath", "dl_flame", "ltw_fire"), ("great_snake", "fil_en_hiss", "st_roar"), ("temple_snake", "fil_en_hiss", "whoosh"), ("hanging_snake", "fil_en_hiss", "whoosh"), ("crocodile", "lw_bubble", "splash"),
            ("cascade", "ltw_water", "ltw_splash"), ("blade", "creak", "lw_swing_heavy"), ("darts", "creak", "whoosh"), ("stone_wheel", "creak", "st_slam"), ("falling_block", "creak", "impact_heavy"),
            ("electric_eel", "lw_bubble", "ltw_zap"), ("quicksand", "glug", "glug"), ("hornets", "fil_en_buzz", "fil_en_buzz"), ("drift_tree", "", "veh_crash_wood"), ("surge", "", "splash"), ("stray_crocodile", "glug", "splash"),
        };

        void FireFrame(float now)
        {
            foreach (var f in _fires)
            {
                if (!f.A.isVisible && !f.B.isVisible && Time.frameCount > 5 && (Time.frameCount + (int)(f.Seed * 10f)) % 8 != 0)
                    continue;
                float k = (Calm.On ? 0.88f + 0.04f * Mathf.Sin(now * 1.3f + f.Seed * 5f) : 0.88f + 0.12f * Mathf.Sin(now * 13f + f.Seed * 5f) + 0.07f * Mathf.Sin(now * 29f + f.Seed));
                f.A.transform.localPosition = f.At;
                f.A.transform.localScale = new Vector3(0.75f, 1.25f, 1f) * (f.Size * k);
                f.B.transform.localPosition = f.At + new Vector3(0.05f * Mathf.Sin(now * (Calm.On ? 1.4f : 7f) + f.Seed), 0.22f + 0.1f * k, 0) * f.Size;
                f.B.transform.localScale = new Vector3(0.42f, 0.95f, 1f) * (f.Size * (1.9f - k));
                SoftPuff.Face(f.A.transform, 6f * Mathf.Sin(now * (Calm.On ? 1.2f : 5f) + f.Seed));
                SoftPuff.Face(f.B.transform, -9f * Mathf.Sin(now * (Calm.On ? 1.4f : 6f) + f.Seed));
            }
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Material? _box;
        Light? _sun;
        float _sunI, _dark, _deep;
        Color _fog;

        /// <summary>Green gold under the open sky; dim behind the fall, dark in the pyramid, darker under it; storm light in the flood.</summary>
        void LightFrame()
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                // (the game's own gradient sky is drawn after every solid thing, so over ours: out of the way while we're here)
                _box = RenderSettings.skybox;
                RenderSettings.skybox = null;
            }
            var cam = Camera.main;
            float dark = 0f, deep = 0f;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = V(at.x, at.z * Mathf.Sign(U(V(0, 1)).z));
                if (JungleTrack.Pyramid.HasPoint(q) && at.y < 36f && q.X < 32f)
                    dark = 0.85f;
                var (dip, s) = T.DipAt(q);
                if (dip != null && at.y < 0.5f && dip.RoofedAt(s))
                    (dark, deep) = (1f, 1f);
                if (q.X > 48f && q.X < 108f && q.Y > -163f && q.Y < -144.5f && at.y < 18f)
                    dark = 0.35f;
            }
            _dark = Mathf.MoveTowards(_dark, dark, Time.deltaTime * (Calm.On ? 1.2f : 2.2f));
            _deep = Mathf.MoveTowards(_deep, deep, Time.deltaTime * (Calm.On ? 1.2f : 2.2f));
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                    }
            float storm = _flood * (1f - _dark);
            if (_sun != null)
            {
                RenderSettings.fogColor = Color.Lerp(Color.Lerp(_fog, new Color(0.34f, 0.42f, 0.36f), storm), new Color(0.1f, 0.09f, 0.06f), _dark * (JungleDim(_dark)));
                _sun.intensity = _sunI * (1f - 0.62f * storm);
            }
            float k = Mathf.Lerp(1f, 0.42f, _dark) * Mathf.Lerp(1f, 0.72f, storm) * Mathf.Lerp(1f, 0.85f, _deep);
            RenderSettings.ambientSkyColor = new Color(1.1f, 1.34f, 1.25f) * k;
            RenderSettings.ambientEquatorColor = new Color(1.2f, 1.24f, 0.88f) * k;
            RenderSettings.ambientGroundColor = new Color(0.9f, 0.86f, 0.5f) * k;
            _beamOut.SetColor(BaseId, new Color(1f, 0.92f, 0.55f, 0.36f) * (1f - _flood));
            if (_skyM != null)
                _skyM.SetColor(BaseId, Color.Lerp(Color.white, new Color(0.4f, 0.48f, 0.48f), _flood));
            if (_sky != null && cam != null)
                _sky.position = cam.transform.position;
        }

        static float JungleDim(float d) => Mathf.SmoothStep(0f, 1f, d);

        public override void Gone()
        {
            if (_hasAmbient)
            {
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.skybox = _box;
            }
            _hasAmbient = false;
            if (_sun != null)
            {
                RenderSettings.fogColor = _fog;
                _sun.intensity = _sunI;
            }
            _sun = null;
        }
    }
}
