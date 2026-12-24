using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Frostbite Pass' timed hazards as drawn (Core's KartHazards on the race clock, <see cref="SnowMotion"/>): each marks its reach on
    /// the road through its warning and is exactly on it while active (the yeti is in .Ridge, the cabin in .Station); the avalanche;
    /// the sounds.</summary>
    public sealed partial class SnowView
    {
        static readonly Color WarnC = new Color(2.6f, 0.62f, 0.08f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Transform? Part, Side, Bits2;
            public Renderer? Mark, Pool;
            public readonly List<Renderer> Puffs = new List<Renderer>();
            public readonly List<Transform> Bits = new List<Transform>();
            public int K;
        }

        readonly List<Act> _acts = new List<Act>();
        double _t0;

        Vector3 O(Vec2 p, double lift) => U(p, Math.Max(Lie(p), LakeR(p) < 0.97 ? 0.04 : -99.0) + lift);

        void HazardLooks()
        {
            var warn = Mats.Glowing(new Color(0.25f, 0.07f, 0.02f), WarnC, "snow_warn");
            var wet = Mats.Lit(new Color(0.25f, 0.6f, 0.8f, 0.72f), "snow_wet");
            wet.SetFloat("_Smoothness", 0.97f);
            var black = Plain("snow_black_water", new Color(0.005f, 0.03f, 0.05f), 0.95f);
            Mesh disc = RockMesh.Ring(0f), ring = RockMesh.Ring(0.88f);
            var ids = new Dictionary<string, int>();
            foreach (var h in T.Hazards)
            {
                ids.TryGetValue(h.Id, out int nth);
                ids[h.Id] = nth + 1;
                var o = new Act { H = h, K = nth, Body = Node("hazard " + h.Id) };
                if (h.R > 0.0 && h.A == h.B)
                {
                    o.Mark = RockMesh.Put(Root, "warning", ring, warn, false)!.GetComponent<Renderer>();
                    o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                }
                else
                    o.Mark = Strip(h, warn);
                switch (h.Id)
                {
                    case "piste_basher": Basher(o); break;
                    case "icicles":
                    {
                        var m = new RockMesh();
                        for (int k = 0; k < 13; k++)
                        {
                            float x = (float)h.HalfW * 0.86f * (Hs(k, nth, 8701) * 2f - 1f), z = (float)h.HalfL * 0.8f * (Hs(k, nth + 3, 8701) * 2f - 1f), len = 2.0f + 2.2f * Hs(k, nth + 6, 8701);
                            m.Spike(new Vector3(x, len, z), 0.26f + 0.1f * len * 0.6f, len + 0.25f, k, 6);
                        }
                        m.Commit(o.Body, "icicles", _ice);
                        Puffs(o, 10);
                        break;
                    }
                    case "ice_block":
                    {
                        var m = new RockMesh();
                        float e = (float)h.HalfL;
                        for (int k = 0; k < 5; k++)
                            m.Butte(new Vector3((k % 2 - 0.5f) * e * 0.7f, k == 4 ? 0.9f : 0f, (k / 2 - 0.5f) * e * 0.7f), e * 0.62f, e * 0.58f, 1.9f + 1.1f * Hs(k, 1, 8702), k * 40f, k, 6, 0.72f);
                        m.Commit(o.Body, "ice block", _ice);
                        Puffs(o, 12);
                        break;
                    }
                    case "meltwater": o.Pool = Pool(o, wet, disc); Puffs(o, 8); break;
                    case "ski_racer":
                        Guy(h.Id, 0, o.Body);
                        Puffs(o, 10);
                        break;
                    case "giant_snowball":
                    {
                        var m = new WildMesh().Blob(Vector3.zero, Vector3.one * (float)h.R, S.Snow, 3, 0.07f, 0.55f, 1f, null, 14, 9);
                        o.Part = Node("ball", o.Body);
                        for (int k = 0; k < 4; k++)   // (what it picked up on the way: skis, a pole, a boot sticking out)
                        {
                            var d = Quaternion.Euler(k * 77f, k * 131f, 0) * Vector3.forward;
                            m.Limb(d * 1.3f, d * 2.05f + Vector3.Cross(d, Vector3.up) * 0.3f, 0.07f, 0.06f, k % 2 == 0 ? S.Paint : S.Canvas1, 5, k, 0f, true, 0.7f, 0.9f);
                        }
                        m.Commit(o.Part, "snowball");
                        Puffs(o, 10);
                        break;
                    }
                    case "ice_crack":
                    case "big_crack": Hole(o, black, disc); break;
                    case "lake_beast":
                        Hole(o, black, disc);
                        Jaws(o);
                        break;
                    case "roof_snow":
                    {
                        var m = new WildMesh();
                        for (int k = 0; k < 9; k++)
                        {
                            float a = k * 2.4f, r = k == 0 ? 0f : 0.95f;
                            m.Blob(new Vector3(Mathf.Cos(a) * r, 0.35f, Mathf.Sin(a) * r), new Vector3(0.95f, 0.85f + 0.4f * Hs(k, 1, 8703), 0.95f), S.Snow, k, 0.16f, 0.6f, 1f);
                        }
                        m.Commit(o.Body, "roof's snow");
                        Puffs(o, 10);
                        break;
                    }
                    case "snow_tongue":
                    {
                        // a heap as long and wide as its box, higher behind than at its nose
                        var m = new WildMesh();
                        for (int k = 0; k < 34; k++)
                        {
                            float z = (Hs(k, nth, 8704) * 2f - 1f) * 0.86f, x = (Hs(k, nth + 5, 8704) * 2f - 1f) * 0.82f, r = 0.9f + 0.7f * Hs(k, nth + 9, 8704);
                            m.Blob(new Vector3(x * (float)h.HalfW, 0.25f + 0.55f * (1f - x * x) * (1f - 0.5f * z), z * (float)h.HalfL), new Vector3(r, r * (0.85f - 0.25f * z), r), S.Snow, k, 0.2f, 0.45f, 1f);
                            if (k % 11 == 5)
                                m.Limb(new Vector3(x * 2f, 0.6f, z * 3f), new Vector3(x * 2f + 1f, 2.3f, z * 3f + 0.8f), 0.16f, 0.05f, S.Bark, 5, k);
                        }
                        m.Commit(o.Body, "snow");
                        Puffs(o, 14);
                        break;
                    }
                    case "white_wall":
                    {
                        var m = new WildMesh();
                        int n = (int)(h.HalfL * 2.6);
                        for (int k = 0; k < n; k++)
                        {
                            float r = 1.0f + 0.8f * Hs(k, nth, 8705);
                            m.Blob(new Vector3((Hs(k, nth + 5, 8705) * 2f - 1f) * 1.9f, 0.7f + 1.3f * Hs(k, nth + 9, 8705), ((k + 0.5f) / n * 2f - 1f) * (float)h.HalfL), new Vector3(r, r * 0.85f, r), S.Snow, k, 0.2f, 0.45f, 1f);
                        }
                        m.Commit(o.Body, "wall of snow");
                        Puffs(o, 8);
                        break;
                    }
                }
                _acts.Add(o);
                Arrow(h, warn);
            }
        }

        Renderer Pool(Act o, Material m, Mesh mesh) => RockMesh.Put(o.Body, "pool", mesh, m, false)!.GetComponent<Renderer>();

        void Puffs(Act o, int n)
        {
            for (int k = 0; k < n; k++)
                o.Puffs.Add(Cloud(_puff));
        }

        /// <summary>The piste basher, backing out (its tail along +z): tracks, a glass cab with its driver, a blade in front, the tiller behind.</summary>
        void Basher(Act o)
        {
            var m = new ToyMesh();
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(new Vector3(1.35f * x, 0.5f, 0), new Vector3(0.95f, 0.75f, 3.3f), C.Black);
                for (int k = 0; k < 9; k++)
                    m.Box(new Vector3(1.35f * x, 0.92f, -1.5f + 0.375f * k), new Vector3(1.05f, 0.1f, 0.16f), C.Silver);
                foreach (float z in new[] { -1.65f, 1.65f })
                    m.Lathe(new Vector3(1.35f * x - 0.47f, 0.5f, z), C.Black, new[] { (0f, 0f), (0.42f, 0f), (0.42f, 0.94f), (0f, 0.94f) }, 12, Quaternion.Euler(0, 0, -90));
            }
            m.Box(new Vector3(0, 1.15f, 0.35f), new Vector3(2.3f, 0.6f, 2.7f), C.Red).Box(new Vector3(0, 1.62f, 1.0f), new Vector3(1.9f, 0.5f, 1.3f), C.Red).Box(new Vector3(0, 1.5f, -0.9f), new Vector3(1.8f, 0.3f, 1.2f), C.Dark).Box(new Vector3(0, 2.75f, -0.7f), new Vector3(1.95f, 0.14f, 1.6f), C.Red);
            foreach (float x in new[] { -0.9f, 0.9f })
                foreach (float z in new[] { -1.4f, 0.0f })
                    m.Rod(new Vector3(x, 1.6f, z), new Vector3(x, 2.75f, z), 0.06f, C.Red, 5);
            m.Box(new Vector3(0, 0.55f, -2.15f), new Vector3(3.5f, 0.95f, 0.18f), C.Orange, Quaternion.Euler(14, 0, 0)).Rod(new Vector3(-1.7f, 0.35f, 2.05f), new Vector3(1.7f, 0.35f, 2.05f), 0.3f, C.Dark, 10);
            foreach (float x in new[] { -0.75f, 0.75f })
                m.Ball(new Vector3(x, 2.95f, -1.3f), 0.15f, C.Lamp).Ball(new Vector3(x, 1.5f, 1.7f), 0.14f, C.TailLamp);
            m.Put(o.Body, "piste basher");
            var g = Guy("piste_driver", 0, o.Body).Body;
            g.localPosition = new Vector3(0, 1.0f, -0.6f);
            g.localRotation = Quaternion.Euler(0, 180f, 0);
            new ToyMesh().Rod(new Vector3(-0.27f, 1.55f, 0), new Vector3(-0.2f, 1.55f, 0), 0.12f, C.Orange).Rod(new Vector3(0.2f, 1.55f, 0), new Vector3(0.27f, 1.55f, 0), 0.12f, C.Orange).Put(g, "headphones", false);
            o.Part = g;
            o.Side = new ToyMesh().Lathe(new Vector3(0, 2.84f, -0.4f), C.Orange, new[] { (0.16f, 0f), (0.15f, 0.22f), (0f, 0.28f) }, 10).Box(new Vector3(0.12f, 2.97f, -0.4f), new Vector3(0.2f, 0.18f, 0.2f), C.Lamp).Put(o.Body, "beacon", false);
            Puffs(o, 8);
        }

        /// <summary>A hole in the ice h.R across: black water, broken plates standing round it, and the cracks that run out ahead of it.</summary>
        void Hole(Act o, Material black, Mesh disc)
        {
            float r = (float)o.H.R;
            o.Pool = Pool(o, black, disc);
            var m = new RockMesh();
            for (int k = 0; k < 9; k++)   // (cracks, toward the karts that are coming most of all)
            {
                float a = k * 0.698f + 0.4f * Hs(k, o.K, 8711), l = (k % 3 == 0 ? 8.5f : 4.5f) * (0.7f + 0.6f * Hs(k, o.K + 3, 8711));
                var p = Vector3.zero;
                float w = 0.16f;
                for (int q = 0; q < 6; q++)
                {
                    float b = a + 0.9f * (Hs(k, q + 10 * o.K, 8712) - 0.5f);
                    var e = p + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * (l / 6f);
                    var s = Vector3.Cross(Vector3.up, (e - p).normalized);
                    float w1 = w * 0.72f;
                    m.Quad(p - s * w, p + s * w, e + s * w1, e - s * w1, Vector3.up);
                    (p, w) = (e, w1);
                }
            }
            var g = m.Commit(o.Body, "cracks", Mats.Glowing(new Color(0.8f, 0.95f, 1f), new Color(0.55f, 0.75f, 0.9f), "snow_cracks"), false);
            o.Part = g != null ? g.transform : null;
            for (int k = 0; k < 8; k++)
            {
                var slab = new RockMesh();
                float w = 0.62f, l = 0.75f;
                Vector3[] c = { new Vector3(-w, 0, -l), new Vector3(w * 0.8f, 0, -l * 0.9f), new Vector3(w, 0, l * 0.8f), new Vector3(-w * 0.7f, 0, l) };
                slab.Quad(c[0], c[1], c[2], c[3], Vector3.up, 4f);
                slab.Quad(c[0] + Vector3.down * 0.22f, c[1] + Vector3.down * 0.22f, c[2] + Vector3.down * 0.22f, c[3] + Vector3.down * 0.22f, Vector3.down, 4f);
                for (int q = 0; q < 4; q++)
                    slab.Quad(c[q], c[(q + 1) % 4], c[(q + 1) % 4] + Vector3.down * 0.22f, c[q] + Vector3.down * 0.22f, (c[q] + c[(q + 1) % 4]) * 0.5f, 4f);
                var plate = Node("plate", o.Body);
                slab.Commit(plate, "plate", _ice, false);
                o.Bits.Add(plate);
            }
            Puffs(o, 10);
        }

        /// <summary>The lake beast's jaws as they come up (slot lake_beast): two long halves round a red throat, rows of teeth, small pale eyes.</summary>
        void Jaws(Act o)
        {
            var hide = Plain("snow_beast_hide", new Color(0.09f, 0.2f, 0.25f), 0.8f);
            foreach (float s in new[] { 1f, -1f })
            {
                var g = Node("jaw", o.Body);
                var m = new WildMesh();
                var skin = new RockMesh();
                const int N = 7;
                Vector3 P(int j, int i)   // (half a cone, its tip up: j up it, i round it)
                {
                    float f = (float)j / N, a = Mathf.PI * i / 8f, w = 1.75f * Mathf.Sqrt(Mathf.Max(0f, 1f - f * f * 0.93f));
                    return new Vector3(Mathf.Cos(a) * w * 0.95f, f * 4.6f, s * Mathf.Sin(a) * w * 0.85f);
                }
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 a = P(j, i), b = P(j, i + 1), c = P(j + 1, i + 1), d = P(j + 1, i), n = new Vector3(a.x + c.x, 0.5f, a.z + c.z);
                        skin.Quad(a, b, c, d, n, 4f);
                        m.Quad(a * 0.94f, b * 0.94f, c * 0.94f, d * 0.94f, -n, S.Heart, 0.25f + 0.5f * j / N, 0.3f + 0.5f * j / N);
                    }
                for (int j = 0; j < 7; j++)
                    foreach (int i in new[] { 0, 8 })
                    {
                        var p = Vector3.Lerp(P(j, i), P(Math.Min(N, j + 1), i), 0.5f) * 0.97f;
                        m.Limb(p, p + new Vector3(-Mathf.Sign(p.x) * 0.12f, 0.12f, -s * (0.55f + 0.2f * (j % 2))), 0.17f, 0.01f, S.Snow, 5, j, 0f, false, 0.8f, 1f);
                    }
                skin.Commit(g, "hide", hide);
                m.Commit(g, "mouth");
                if (s > 0f)
                    foreach (int i in new[] { 2, 6 })
                    {
                        // (set in the hide itself, small and pale, a heavy brow over each)
                        var e = P(3, i);
                        var n = new Vector3(e.x, 0.25f, e.z).normalized;
                        new ToyMesh().Ball(e - n * 0.02f, 0.2f, C.Cold).Ball(e + n * 0.14f, 0.09f, C.Black).Box(e + n * 0.05f + Vector3.up * 0.2f, new Vector3(0.62f, 0.16f, 0.34f), C.Black, Quaternion.LookRotation(n) * Quaternion.Euler(24f, 0, i == 2 ? 16f : -16f)).Put(g, "eye", false);
                    }
                if (s > 0f)
                    o.Bits2 = g;
                else
                    o.Side = g;
            }
            Puffs(o, 10);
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
            Vector3 Q(Vec2 p) => O(p, 0.12);
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts);
                if (h.Shortcut < 0 && RoadDist((p + q) * 0.5f) > W * 0.5 + 0.8)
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

        /// <summary>A burst round p in the first moments of its hazard's active time.</summary>
        void Burst(Act o, bool on, float since, Vec2 p, float r, float size)
        {
            for (int k = 0; k < o.Puffs.Count; k++)
            {
                float f = since / (0.7f + 0.5f * Hs(k, 1, 8721)), w = k * 2.4f;
                Puff(o, k, on && f < 1f, f, O(p + V(Math.Cos(w), Math.Sin(w)) * (r * (0.35f + 0.9f * f)), 0.3 + 1.6 * f * (1.2 - f)), size * (0.6f + f), w * 57f, 0.85f);
            }
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            float since = on ? (float)(u * h.On) : 0f;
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
                        o.Mark.transform.localPosition = O(p, 0.12);
                }
            }
            var b = o.Body;
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * (float)u : 0f;
            switch (h.Id)
            {
                case "piste_basher":
                {
                    var d = Vec2.Normalize(h.B - h.A);
                    b.localPosition = L(p, 0.02) + Vector3.up * (0.02f * Mathf.Sin(now * (Calm.On ? 3f : 38f)));
                    b.localRotation = Along(d) * Quaternion.Euler(0, 0, 0.8f * jolt);
                    o.Side!.localRotation = Quaternion.identity;
                    o.Part!.localRotation = Quaternion.Euler(6f * Mathf.Sin(now * (Calm.On ? 6.7f : 13.4f)), 180f, 0);   // (nodding along)
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float f = Mathf.Repeat(now * (Calm.On ? 0.5f : 1.3f) + k * 0.13f, 1f);
                        Puff(o, k, on || warn && k < 3, f, L(p + d * (float)(0.3 + 2.4 * f) + new Vec2(-d.Y, d.X) * (k % 2 == 0 ? 1.4f : -1.4f), 0.3 + 0.6 * f), 0.4f + 0.7f * f, k * 50f, 0.7f);
                    }
                    break;
                }
                case "icicles":
                case "ice_block":
                {
                    bool block = h.Id == "ice_block";
                    double high = block ? 24.0 : 6.6, y = JungleMotion.BlockY(h, t, high, out double shake);
                    b.localPosition = L(p, y) + new Vector3(0.07f * Mathf.Sin(now * (Calm.On ? 3f : 51f)), 0, 0.07f * Mathf.Sin(now * (Calm.On ? 2.3f : 43f))) * (float)shake;
                    b.localRotation = Along(h.Dir);
                    // (broken up where it fell; new ones grow back up there)
                    double gone = KaboomMotion.Since(h, t);
                    b.localScale = Vector3.one * (gone > 0.0 && gone < 900.0 ? Mathf.Clamp01((float)(gone / Math.Max(0.5, h.Period - h.Warn - h.On)) * 1.05f - 0.05f) * 0.999f + 0.001f : 1f);
                    if (gone > 0.0 && gone < 900.0)
                        b.localPosition = L(p, high);
                    if (gone > 0.0 && gone < 0.9)
                        Burst(o, true, (float)gone, p, 1.8f, 1.1f);
                    else
                        Burst(o, on, since, p, 2.0f, 0.9f);
                    break;
                }
                case "meltwater":
                {
                    double f = ManorMotion.Out(h, t, 0.5, 1.4);
                    b.localPosition = O(p, 0.09);
                    Shown(o.Pool, f > 0.01);
                    o.Pool!.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R) * Mathf.Max(0.02f, (float)f);
                    for (int k = 0; k < o.Puffs.Count; k++)   // (a stream of it down from the crack)
                    {
                        float g = Mathf.Repeat(now * (Calm.On ? 0.5f : 1.2f) + k / 8f, 1f);
                        Puff(o, k, on || warn, g, O(p, 19f * (1f - g * g)), 0.25f + 0.5f * g, k * 50f, on ? 0.6f : 0.35f);
                    }
                    break;
                }
                case "ski_racer":
                {
                    bool there = ManorMotion.Crossing(h, t, 0.9, 0.9, out var at, out _);
                    Shown(b, there);
                    var d = Vec2.Normalize(h.B - h.A);
                    if (there)
                    {
                        b.localPosition = L(at, 0.05 + 0.05 * Math.Abs(Math.Sin(now * (Calm.On ? 6 : 21.0))));
                        b.localRotation = Along(d) * Quaternion.Euler(0, 0, 5f * Mathf.Sin(now * 8f));
                    }
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float f = Mathf.Repeat(now * (Calm.On ? 0.5f : 2.2f) + k / 10f, 1f);
                        Puff(o, k, there, f, L(at - d * (0.6f + 3.2f * f) + new Vec2(-d.Y, d.X) * (0.6f * (Hs(k, 1, 8731) - 0.5f)), 0.2 + 0.7 * f), 0.25f + 0.7f * f, k * 50f, 0.8f);
                    }
                    break;
                }
                case "giant_snowball":
                {
                    bool there = ManorMotion.Crossing(h, t, 1.3, 1.2, out var at, out _);
                    Shown(b, there);
                    var d = Vec2.Normalize(h.B - h.A);
                    double c = KaboomMotion.Into(h, t) - h.Warn, grown = c < 0.0 ? 1.0 + 0.5 * c / 1.3 : 1.0;   // (it started small)
                    if (there)
                    {
                        b.localPosition = L(at, h.R * grown * 0.94);
                        b.localScale = Vector3.one * (float)grown;
                        b.localRotation = Along(d);
                        o.Part!.localRotation = Quaternion.Euler((float)(c * Vec2.Distance(h.A, h.B) / h.On / h.R) * Mathf.Rad2Deg, 0, 0);
                    }
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float f = Mathf.Repeat(now * (Calm.On ? 0.5f : 1.6f) + k / 10f, 1f);
                        Puff(o, k, there, f, L(at - d * (0.8f + 3.0f * f) + new Vec2(-d.Y, d.X) * (2.2f * (Hs(k, 1, 8732) - 0.5f)), 0.3 + 0.9 * f), 0.5f + 0.9f * f, k * 50f, 0.8f);
                    }
                    break;
                }
                case "ice_crack":
                case "big_crack":
                case "lake_beast":
                {
                    double open = ManorMotion.Out(h, t, h.Id == "lake_beast" ? 0.3 : 0.22, 2.0);
                    float run = warn ? ManorMotionF(0f, 0.85f, (float)u) : (float)open;
                    b.localPosition = O(p, 0.02);
                    Shown(o.Part, run > 0.01f);
                    if (o.Part != null)
                        o.Part.localScale = new Vector3(run, 1f, run);   // (they run out ahead of it)
                    float r = (float)h.R;
                    Shown(o.Pool, open > 0.01);
                    o.Pool!.transform.localScale = new Vector3(r * 0.96f, 1f, r * 0.96f) * Mathf.Max(0.02f, (float)open);
                    o.Pool.transform.localPosition = Vector3.up * 0.03f;
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        float a = k * Mathf.PI / 4f + 0.2f * Hs(k, 1, 8733), bob = Mathf.Sin(now * 2.6f + k * 1.9f);
                        Shown(o.Bits[k], open > 0.02);
                        o.Bits[k].localPosition = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r * 0.74f) + Vector3.up * (0.12f * (float)open + 0.05f * bob);
                        o.Bits[k].localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0) * Quaternion.Euler(-(26f + 14f * Hs(k, 2, 8733)) * (float)open + 5f * bob, 0, 0);
                        o.Bits[k].localScale = Vector3.one * Mathf.Max(0.05f, (float)open);
                    }
                    if (h.Id == "lake_beast")
                    {
                        double up = ManorMotion.Out(h, t, 0.28, 0.9);
                        Shown(o.Bits2, up > 0.01);
                        Shown(o.Side, up > 0.01);
                        float gape = 9f + 21f * Mathf.Abs(Mathf.Sin(now * 5.5f));
                        var y = Vector3.up * (-6.6f * (1f - (float)up) - 0.4f);
                        o.Bits2!.localScale = o.Side!.localScale = Vector3.one * 1.25f;
                        o.Bits2.localPosition = y;
                        o.Side!.localPosition = y;
                        o.Bits2.localRotation = Quaternion.Euler(gape * 0.5f, now * 12f, 0);
                        o.Side.localRotation = o.Bits2.localRotation * Quaternion.Euler(-gape, 0, 0);
                    }
                    Burst(o, on, since, p, r, h.Id == "lake_beast" ? 1.2f : 0.7f);
                    break;
                }
                case "roof_snow":
                {
                    var (x, up, heap) = SnowMotion.Roof(h, t);
                    var road = T.AtLap(Lap(26, 0.4));
                    var eave = p + Vec2.Normalize(p - road) * 4.6f;
                    Shown(b, heap > 0.01 || warn);
                    var at = Vec2.Lerp(eave, p, (float)x);
                    b.localPosition = O(at, 5.0 * up) + new Vector3(0.06f * jolt, 0, 0.06f * jolt);
                    b.localScale = new Vector3(1f, heap > 0.0 ? (float)Math.Max(0.05, up > 0.0 ? 1.0 : 0.8 * heap) : 0.55f, 1f);
                    Burst(o, on, since, p, 1.9f, 1.0f);
                    break;
                }
                case "snow_tongue":
                {
                    double y = SnowMotion.Tongue(h, t);
                    Shown(b, y > 0.01);
                    b.localPosition = O(p, -0.1);
                    b.localRotation = Along(h.Dir);
                    b.localScale = new Vector3(1f, (float)Math.Max(0.02, y), 1f);
                    var side = new Vec2(-h.Dir.Y, h.Dir.X);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float f = Mathf.Repeat(now * (Calm.On ? 0.5f : 0.9f) + Hs(k, 1, 8734), 1f), much = on ? Mathf.Clamp01(1.6f - since * 0.45f) : 0f;
                        Puff(o, k, much > 0.02f, f, O(p + h.Dir * (float)(h.HalfL * (Hs(k, 2, 8734) * 1.6 - 0.8) + 1.0 * f) + side * (float)(h.HalfW * (Hs(k, 3, 8734) * 1.6 - 0.8)), 1.0 + 2.6 * f), 1.2f + 1.9f * f, k * 50f, 0.7f * much);
                    }
                    break;
                }
                case "white_wall":
                {
                    double y = ManorMotion.Out(h, t, 0.5 - 0.06 * o.K, 2.6);
                    Shown(b, y > 0.01);
                    b.localPosition = L(p, -0.2);
                    // (laid along the slope it fills)
                    Vector3 lo = L(p - h.Dir * (float)h.HalfL), hi = L(p + h.Dir * (float)h.HalfL);
                    b.localRotation = Quaternion.LookRotation(hi - lo, Vector3.up);
                    b.localScale = new Vector3(1f, (float)Math.Max(0.02, y), 1f);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        float f = Mathf.Repeat(now * 0.7f + Hs(k, o.K, 8735), 1f), much = on ? Mathf.Clamp01(1.8f - since * 0.3f) : 0f;
                        Puff(o, k, much > 0.02f, f, Vector3.Lerp(lo, hi, Mathf.Repeat(Hs(k, o.K + 3, 8735) + 0.25f * f, 1f)) + Vector3.up * (1.8f + 3.2f * f), 1.8f + 2.4f * f, k * 50f, 0.75f * much);
                    }
                    break;
                }
            }
        }

        static float ManorMotionF(float a, float b, float x) => (float)ManorMotion.Smooth(a, b, x);

        // ------------------------------------------------------------------ the avalanche

        readonly List<Renderer> _cloud = new List<Renderer>();
        readonly List<(Vector3 P, float S)> _slideWay = new List<(Vector3, float)>();
        double _white01;
        float _ridgeS;

        void SlideLooks()
        {
            // from under a far peak down to the ridge, then the bobsleigh run
            float s = 0f;
            void Add(Vector3 p)
            {
                if (_slideWay.Count > 0)
                    s += Vector3.Distance(p, _slideWay[_slideWay.Count - 1].P);
                _slideWay.Add((p, s));
            }
            Vec2 a = V(-120, -455), b = V(-68, -168);
            for (int k = 0; k <= 24; k++)
            {
                var p = Vec2.Lerp(a, b, k / 24f) + V(14 * Math.Sin(k * 0.45), 0);
                bool map = p.Y > N.Land.Origin.Y;
                Add(U(p, map ? Lie(p) : Far(p)));
            }
            _ridgeS = s;
            foreach (var (p, _, _) in Run(6.0))
                Add(L(p));
            var thick = SoftPuff.Mat(new Color(1f, 1f, 1f, 0.95f), "snow_avalanche");
            thick.SetColor(BaseId, new Color(1.2f, 1.2f, 1.32f, 0.97f));
            for (int k = 0; k < 84; k++)
                _cloud.Add(Cloud(thick));
        }

        Vector3 SlideAt(float s)
        {
            for (int k = 1; k < _slideWay.Count; k++)
                if (_slideWay[k].S >= s)
                    return Vector3.Lerp(_slideWay[k - 1].P, _slideWay[k].P, Mathf.InverseLerp(_slideWay[k - 1].S, _slideWay[k].S, s));
            return _slideWay[_slideWay.Count - 1].P;
        }

        void SlideFrame(double t, float now)
        {
            var e = T.Erupt!;
            double r = SnowMotion.Slide(e, t), f = SnowMotion.Front(e, t);
            _white01 = 0.0;
            var cam = Camera.main;
            if (cam != null)
            {
                // thickest where it goes through; under the ice, not at all
                var c = Root.InverseTransformPoint(cam.transform.position);
                float near = 1e9f;
                for (int k = 20; k < _slideWay.Count; k++)
                    near = Mathf.Min(near, Vector3.Distance(c, _slideWay[k].P));
                _white01 = SnowMotion.White(e, t) * (1.0 - _in) * GdMath.Lerp(0.92, 0.3, ManorMotion.Smooth(25.0, 110.0, near));
            }
            float len = _slideWay[_slideWay.Count - 1].S, front = f <= 1.0 ? _ridgeS * (float)f : _ridgeS + (len - _ridgeS) * (float)(f - 1.0);
            double thin = r < -900.0 ? 0.0 : ManorMotion.Smooth(-e.Warn - SnowMotion.Lead, -e.Warn - SnowMotion.Lead + 1.2, r) * (1.0 - ManorMotion.Smooth(3.0, 8.0, r));
            for (int k = 0; k < _cloud.Count; k++)
            {
                var q = _cloud[k];
                Shown(q, thin > 0.01);
                if (thin <= 0.01)
                    continue;
                float back = Hs(k, 1, 8741), roll = Mathf.Repeat(now * 0.35f + Hs(k, 2, 8741), 1f), s = Mathf.Max(0f, front - back * back * 150f);
                bool run = s > _ridgeS;
                float big = run ? 3.5f + 3f * roll : 12f + 15f * back + 6f * roll, wide = run ? 4f : 16f + 22f * back;
                var p = SlideAt(s) + new Vector3((Hs(k, 3, 8741) - 0.5f) * 2f * wide, big * (0.25f + 0.55f * roll), (Hs(k, 4, 8741) - 0.5f) * wide);
                q.transform.localPosition = p;
                q.transform.localScale = Vector3.one * big;
                SoftPuff.Face(q.transform, k * 47f + now * (k % 2 == 0 ? 24f : -24f));
                SoftPuff.Fade(q, _mpb!, (float)thin * Mathf.Min(1f, 5f * roll * (1f - roll) + 0.15f) * (run ? 0.6f : 1f));
            }
        }

        // ------------------------------------------------------------------ sound and shaking

        /// <summary>The mountain coming down shakes everything; the yeti's fist and a falling block, close by.</summary>
        public override double ShakeAt(Vec3 p)
        {
            var q = new Vec2(p.X, p.Z);
            double near = 0.0;
            foreach (var h in T.Hazards)
                if ((h.Id == "yeti" || h.Id == "ice_block" || h.Id == "lake_beast" || h.Id == "giant_snowball") && h.At(_t0) is var (s, u) && s == KartHazardState.Active && u < 0.35)
                    near = Math.Max(near, (h.Id == "yeti" ? 1.3 : 0.9) - Vec2.Distance(q, h.Pos(_t0)) / 18.0);
            return Math.Min(0.12, 0.05 * KaboomMotion.Rumble(T.Erupt!, _t0) + 0.05 * near);
        }

        /// <summary>What starts between two frames' clocks plays once, on this peer only (the clock is everyone's). Low: the engines are.</summary>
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
                return new Vec3(a.x, a.y, -a.z);
            }
            var e = T.Erupt!;
            for (int k = 0; k < 2; k++)
                if (At(e, 0.02 + 1.5 * k))   // the sirens, all down the valley
                    AudioSystem.At("st_alarm", Here(new Vector3(8 - 16 * k, 7, 9)), 0.4, 0.85);
            for (int k = 0; k < 6; k++)
                if (At(e, e.Warn - 1.0 + k * 1.1))   // the mountain
                    AudioSystem.At("st_collapse", Here(new Vector3(9f * Mathf.Cos(k * 2.4f), -1, 9f * Mathf.Sin(k * 2.4f))), k == 1 ? 0.6 : 0.36, 0.6 + 0.12 * Hs(k, 1, 8751));
            if (Math.Floor(t / 2.7) != Math.Floor(t0 / 2.7) && cam != null)
            {
                var c = Here(Vector3.zero);
                var q = new Vec2(c.X, c.Z);
                int k = (int)Math.Floor(t / 2.7);
                if (_in > 0.5f)   // the ice, working
                    AudioSystem.At(k % 3 == 0 ? "lw_wall_crack" : "creak", Here(new Vector3(8f * Mathf.Cos(k), 9, 8f * Mathf.Sin(k))), 0.22, 0.55 + 0.2 * Hs(k, 2, 8751));
                else if (c.Y > 24f)   // the wind up there
                    AudioSystem.At("whoosh", Here(new Vector3(-9, 2, 5)), 0.3, 0.45 + 0.15 * Hs(k, 3, 8751));
                else if (LakeR(q) < 1.0)   // the lake, under them
                    AudioSystem.At("lw_wall_crack", Here(new Vector3(7f * Mathf.Cos(k * 2f), -3, 7f * Mathf.Sin(k * 2f))), 0.26, 0.5 + 0.15 * Hs(k, 4, 8751));
            }
            double beat = 60.0 / 128.0;   // (the bar: only its bass gets this far)
            if (cam != null && Math.Floor(t / beat) != Math.Floor(t0 / beat) && Vec2.Distance(V(Here(Vector3.zero).X, Here(Vector3.zero).Z), Bar) < 45f)
                AudioSystem.At("lw_swing_pillow", W3(Bar, 5.0), 0.35, (int)Math.Floor(t / beat) % 4 == 3 ? 0.62 : 0.5);
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit, loud) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.7 * loud, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, loud, 1.0);
                }
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none), how loud.</summary>
        static readonly (string Id, string Warn, string Hit, double Loud)[] Cues =
        {
            ("piste_basher", "kart_beepback", "veh_rattle", 0.6), ("icicles", "creak", "lw_wall_break", 0.7), ("meltwater", "ltw_water", "ltw_splash", 0.5), ("ice_block", "lw_wall_crack", "impact_heavy", 0.9),
            ("cable_car", "creak", "ltw_chain", 0.7), ("yeti", "st_roar", "st_slam", 0.9), ("ski_racer", "whistle", "lw_swing_fizz", 0.5), ("giant_snowball", "st_kaiju_step", "whoosh", 0.7),
            ("ice_crack", "lw_wall_crack", "splash", 0.8), ("big_crack", "lw_wall_crack", "splash", 0.7), ("lake_beast", "lw_bubble", "st_roar", 0.9), ("roof_snow", "creak", "poof", 0.8), ("snow_tongue", "", "poof", 0.7),
        };
    }
}
