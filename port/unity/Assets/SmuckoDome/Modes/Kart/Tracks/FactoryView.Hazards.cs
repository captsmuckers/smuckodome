using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Boom &amp; Sons' timed hazards as drawn (Core's KartHazards on the race clock, <see cref="WorksMotion"/>): each marks its reach on the road
    /// through its warning and is exactly on it while active. The two belts, too. The meltdown, the light and the sounds are .Melt's.
    /// </summary>
    public sealed partial class FactoryView
    {
        static readonly Color WarnC = new Color(2.6f, 0.75f, 0.1f);

        /// <summary>Soft puffs or streaks, each put somewhere every frame (or hidden).</summary>
        sealed class Puffs
        {
            public readonly Renderer[] R;
            readonly bool _streak;

            public Puffs(Transform parent, Material m, int n, bool streak = false)
            {
                _streak = streak;
                R = new Renderer[n];
                for (int k = 0; k < n; k++)
                {
                    R[k] = RockMesh.Put(parent, "puff", SoftPuff.Quad, m, false)!.GetComponent<Renderer>();
                    R[k].gameObject.SetActive(false);
                }
            }

            /// <summary>at(k): where (local), how big, how thick 0..1 (0: hidden); a streak's way too.</summary>
            public void Set(MaterialPropertyBlock b, float now, Func<int, (Vector3 P, float Size, float Alpha, Vector3 Way)> at, bool on = true)
            {
                for (int k = 0; k < R.Length; k++)
                {
                    var (p, size, a, way) = on ? at(k) : default;
                    bool there = a > 0.01f && size > 0.001f;
                    if (!there)
                    {   // (it thins out where it was)
                        if (R[k].gameObject.activeSelf && SoftPuff.Fade(R[k], b, 0f) <= 0.01f)
                            R[k].gameObject.SetActive(false);
                        continue;
                    }
                    if (!R[k].gameObject.activeSelf)
                        R[k].gameObject.SetActive(true);
                    var t = R[k].transform;
                    t.localPosition = p;
                    if (_streak)
                        SoftPuff.Lay(t, t.parent.TransformVector(way), size, Mathf.Max(size * 1.6f, way.magnitude));
                    else
                    {
                        t.localScale = Vector3.one * size;
                        SoftPuff.Face(t, k * 47f + now * (k % 2 == 0 ? 14f : -11f));
                    }
                    SoftPuff.Fade(R[k], b, a);
                }
            }
        }

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark, Pool, Scorch;
            public readonly List<Transform> Bits = new List<Transform>();
            public Puffs? Smoke, Sparks, Fire;
            public Light? L;
            public double Y;
            /// <summary>Off the road there.</summary>
            public Vec2 Off;
            public Func<double>? Cover;
        }

        readonly List<Act> _acts = new List<Act>();
        MaterialPropertyBlock? _mpb;
        Material _warnM = null!, _steamM = null!, _smokeM = null!, _sootM = null!, _sparkM = null!, _fireM = null!, _dustM = null!, _shadowM = null!, _fieldM = null!;
        Mesh _disc = null!, _ring = null!;
        double _t0;

        static float Hh(int k, int q) => RockMesh.Hash(k, q, 9500);
        static float Cyc(double t, float rate, float from) => Mathf.Repeat((float)(t * rate % 1000.0) + from, 1f);

        void Emit(Renderer r, Color e)
        {
            _mpb!.Clear();
            _mpb.SetColor(EmitId, Calm.Glow(r, e));
            r.SetPropertyBlock(_mpb);
        }

        void LavaOf(Renderer r, float cover, float glow)
        {
            _mpb!.Clear();
            _mpb.SetFloat(CoverId, cover);
            _mpb.SetFloat(GlowId, glow);
            r.SetPropertyBlock(_mpb);
        }

        Renderer Piece(Transform parent, string name, Mesh mesh, Material m, bool shadow = false) => RockMesh.Put(parent, name, mesh, m, shadow)!.GetComponent<Renderer>();

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            _warnM = Mats.Glowing(new Color(0.2f, 0.07f, 0.02f), WarnC, "works_warn");
            _steamM = SoftPuff.Mat(new Color(0.95f, 0.97f, 1f, 0.8f), "works_steam");
            _smokeM = SoftPuff.Mat(new Color(0.42f, 0.4f, 0.4f, 0.75f), "works_smoke");
            _sootM = SoftPuff.Mat(new Color(0.3f, 0.27f, 0.26f, 0.8f), "works_soot");
            _dustM = SoftPuff.Mat(new Color(0.72f, 0.62f, 0.48f, 0.9f), "works_dust");
            _sparkM = SoftPuff.Mat((Calm.On ? new Color(1.8f, 1.0f, 0.35f, 0.99f) : new Color(6f, 3.4f, 1.1f, 0.99f)), "works_spark", true);
            _fireM = SoftPuff.Mat((Calm.On ? new Color(1.9f, 0.8f, 0.16f, 0.95f) : new Color(4.2f, 1.7f, 0.35f, 0.95f)), "works_fire");
            _fieldM = Mats.Unlit(new Color(0.35f, 0.5f, 1f, 0.2f), "works_field", true, true);
            _shadowM = Mats.Unlit(new Color(0.02f, 0.02f, 0.02f, 0.6f), "works_shadow");
            _disc = RockMesh.Ring(0f);
            _ring = RockMesh.Ring(0.88f);
            Belts();
            foreach (var h in T.Hazards)
            {
                var o = new Act { H = h, Body = Node("hazard " + h.Id), Y = GroundH(h.Pos(h.Phase + h.Warn + 0.01)) };
                var road = OnRoad(h.A);
                o.Off = Vec2.Distance(h.A, road) > 0.1f ? Vec2.Normalize(h.A - road) : V(1, 0);
                switch (h.Id)
                {
                    case "ladle": Ladles(o); break;
                    case "press": Press(o); break;
                    case "paint": Sprays(o); break;
                    case "robot_arm": Arm(o); break;
                    case "sweeper": Sweeper(o); break;
                    case "scald": Scald(o); break;
                    case "tipper": Tipper(o); break;
                    case "magnet": MagnetLook(o); break;
                    case "test_shell": ShellLook(o); break;
                    case "molten_steel":
                    case "spill": Spill(o); break;
                    case "rocket": RocketLook(o); break;
                }
                if (o.Mark == null && h.Id != "sweeper")
                    Outline(o);
                _acts.Add(o);
            }
            MeltLooks();
        }

        Vec2 OnRoad(Vec2 p)
        {
            var r = T.RoadDist(p);
            var s = Seg(p, Wp[r.I], Wp[(r.I + 1) % Wp.Count]);
            return Vec2.Lerp(Wp[r.I], Wp[(r.I + 1) % Wp.Count], (float)s.T);
        }

        /// <summary>Its reach on the road: a ring, a frame, or the strip it will come down, with arrows the way it comes.</summary>
        void Outline(Act o)
        {
            var h = o.H;
            if (h.R > 0.0)
            {
                o.Mark = Piece(Root, "warning", _ring, _warnM);
                o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                return;
            }
            var m = new RockMesh();
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            Vec2 a = h.A - d * (float)h.HalfL, b = h.B + d * (float)h.HalfL;
            float half = (float)h.HalfW, len = Vec2.Distance(a, b);
            var n = new Vec2(-d.Y, d.X);
            int parts = Math.Max(1, (int)(len / 1.5f));
            bool runs = h.A != h.B;
            void Strip(Vec2 p, Vec2 q, float w)
            {
                var e = Vec2.Normalize(q - p);
                var r = new Vec2(-e.Y, e.X) * (w * 0.5f);
                m.Quad(L(p - r, 0.095), L(q - r, 0.095), L(q + r, 0.095), L(p + r, 0.095), Vector3.up);
            }
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts), c = (p + q) * 0.5f;
                foreach (float s in new[] { -1f, 1f })
                    Strip(p + n * s * (half - 0.1f), q + n * s * (half - 0.1f), 0.2f);
                if (runs && k % 2 == 0)
                    foreach (float s in new[] { -1f, 1f })
                        Strip(c + d * 0.5f, c - d * 0.3f + n * s * half * 0.6f, 0.24f);
                else if (!runs)
                    Strip(c - n * half * 0.8f - d * 0.5f, c + n * half * 0.8f + d * 0.5f, 0.12f);
            }
            if (!runs)
            {
                Strip(a - n * half, a + n * half, 0.2f);
                Strip(b - n * half, b + n * half, 0.2f);
            }
            o.Mark = m.Commit(Root, "warning", _warnM, false)?.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ the belts

        sealed class BeltLook { public KartBelt B = null!; public readonly List<Renderer> R = new List<Renderer>(); public Renderer Lamps = null!; public Material M = null!; }
        readonly List<BeltLook> _belts = new List<BeltLook>();

        /// <summary>LARGE. A belt's rubber. Calm: even and dim, its plates' joints and its arrows only just to be seen. It's driven over at 30 m/s: whatever repeats along it goes by many
        /// times a second, over half the picture, so nothing along it may stand out (2026-12-23: white glowing arrows every 2.3 m flashed five times a second). Which way
        /// it runs is said by the signal over it and by a lit line down each edge, the same all the way (glow).</summary>
        static Texture2D BeltPic(bool glow) => Paint(glow ? "belt_glow" : "belt", 128, 128, (x, y) =>
        {
            float u = Mathf.Abs((x + 0.5f) / 64f - 1f), v = (y + 0.5f) / 128f;
            if (!Calm.On)
            {   // (lively: dark plates, white arrows that glow, green when it runs your way and red when it doesn't)
                bool arrow = u < 0.78f && Mathf.Repeat(v * 2f + u * 0.62f, 1f) is > 0.36f and < 0.76f;
                if (glow)
                    return arrow ? Color.white : Color.black;
                float d = 0.17f + 0.04f * RockMesh.Hash(x / 2, y / 2, 141);
                if (y % 32 < 3 || u > 0.94f) d = 0.05f;
                else if (y % 32 < 6) d += 0.08f;
                return arrow ? new Color(0.2f, 0.2f, 0.19f) : new Color(d, d, d * 1.08f);
            }
            if (glow)
                return u > 0.91f && u < 0.97f ? Color.white * 0.6f : Color.black;
            // (two chevrons to a picture, pointing up the v)
            float w = Mathf.Repeat(v * 2f + u * 0.62f, 1f), g = 0.17f + 0.008f * RockMesh.Hash(x / 2, y / 2, 141);
            if (u < 0.78f && w > 0.36f && w < 0.76f) g *= 1.08f;
            if (y % 32 < 3) g *= 0.94f;
            return new Color(g, g, g * 1.08f);
        });

        void Belts()
        {
            foreach (var b in T.Belts)
            {
                var k = new BeltLook { B = b, M = Mats.Glowing(Color.white, Color.white, "works_belt") };
                k.M.SetTexture("_BaseMap", BeltPic(false));
                k.M.SetTexture("_EmissionMap", BeltPic(true));
                k.M.SetFloat("_Smoothness", 0.3f);
                double w = b.Lat1 - b.Lat0;
                var rails = new Fab();
                var lamps = new RockMesh();
                for (double s = b.S0; s < b.S1 - 0.01; s += 8.0)
                {
                    double e = Math.Min(b.S1, s + 8.0);
                    var m = new RockMesh();
                    Vector3 P(double at, double lat, double up)
                    {
                        Vec2 c = T.AtLap(at), d = Going(Math.Clamp(at, b.S0 + 1, b.S1 - 1));
                        return L(c + new Vec2(-d.Y, d.X) * (float)lat, up);
                    }
                    int i = m.Vertex(P(s, b.Lat0 + 0.12, 0.085), Vector3.up, new Vector2(0, (float)(s - b.S0) / 4.6f), 1f);
                    m.Vertex(P(s, b.Lat1 - 0.12, 0.085), Vector3.up, new Vector2(1, (float)(s - b.S0) / 4.6f), 1f);
                    m.Vertex(P(e, b.Lat1 - 0.12, 0.085), Vector3.up, new Vector2(1, (float)(e - b.S0) / 4.6f), 1f);
                    m.Vertex(P(e, b.Lat0 + 0.12, 0.085), Vector3.up, new Vector2(0, (float)(e - b.S0) / 4.6f), 1f);
                    m.Index(i, i + 2, i + 1);
                    m.Index(i, i + 3, i + 2);
                    k.R.Add(m.Commit(Root, "belt " + b.Id, k.M, false)!.GetComponent<Renderer>());
                    foreach (double lat in new[] { b.Lat0 + 0.06, b.Lat1 - 0.06 })
                        rails.Beam(_steel, P(s, lat, 0.06), P(e, lat, 0.06), 0.14f, 0.1f);
                }
                rails.Commit(Root, "belt rails", false);
                _belts.Add(k);
            }
            // the line's gantry signals: over each belt, at its start, a lamp box as wide as the belt (.Frame colours it)
            foreach (var k in _belts)
            {
                var b = k.B;
                Vec2 c = T.AtLap(b.S0 + 0.5), d = Going(b.S0 + 2), r = new Vec2(-d.Y, d.X);
                float mid = (float)(b.Lat0 + b.Lat1) * 0.5f;
                _fab.Box(_iron, U(c + r * mid, 8.6), new Vector3(4.6f, 2.6f, 0.4f));
                _fab.Beam(_iron, U(c + r * mid, 9.8), U(c + r * mid, 26), 0.2f);
                var a = new RockMesh();
                // (an arrow of lamps: up the picture = with you; turned over when it runs against)
                Vector3 P(float x, float y) => new Vector3(x, y, 0);
                a.Quad(P(-0.42f, -1f), P(0.42f, -1f), P(0.42f, 0.1f), P(-0.42f, 0.1f), Vector3.back);
                a.Tri(P(-1.25f, 0.1f), P(1.25f, 0.1f), P(0, 1.05f), Vector3.back);
                k.Lamps = a.Commit(Root, "belt signal", Mats.Glowing(Color.black, Color.white, "works_belt_signal"), false)!.GetComponent<Renderer>();
                k.Lamps.transform.localPosition = U(c + r * mid - d * 0.24f, 8.6);
                k.Lamps.transform.localRotation = Along(d);
            }
            _fab.Commit(Root, "belt signals", false);
        }

        void BeltFrame(double t)
        {
            foreach (var k in _belts)
            {
                int runs = k.B.Runs(t);
                float moved = (float)WorksMotion.Belt(k.B, t) / 4.6f;
                // where it'll run next while it stands (the warning): amber, already turned that way
                int next = runs != 0 ? runs : k.B.Runs(t + k.B.Stop);
                var c = runs > 0 ? new Color(0.08f, 1.5f, 0.36f) : runs < 0 ? new Color(2.0f, 0.14f, 0.06f) : new Color(1.8f, 0.9f, 0.04f) * (Calm.On || Mathf.Repeat((float)t * 4f, 1f) < 0.5f ? 1f : 0.12f);   // (it blinks; calm: steady, from one colour to the next softly)
                c = Calm.Glow(k, c);
                _mpb!.Clear();
                _mpb.SetColor(EmitId, c);
                _mpb.SetVector(StId, next > 0 ? new Vector4(1f, 1f, 0f, Mathf.Repeat(-moved, 1f)) : new Vector4(1f, -1f, 0f, Mathf.Repeat(moved, 1f)));
                foreach (var r in k.R)
                    r.SetPropertyBlock(_mpb);
                Emit(k.Lamps, c * 1.3f);
                k.Lamps.transform.localScale = new Vector3(1f, next, 1f);
            }
        }

        // ------------------------------------------------------------------ making them

        /// <summary>A stream standing on the floor, 1 m tall at scale 1, its texture running down.</summary>
        static Mesh StreamMesh(float r, float tall)
        {
            var m = new RockMesh();
            m.Sheet(11, 9, r * 6f, tall, (u, v) => new Vector3(Mathf.Cos(u * Mathf.PI * 2f) * r * (1f + 0.5f * v * v), 1f - v, Mathf.Sin(u * Mathf.PI * 2f) * r * (1f + 0.5f * v * v)), (u, v) => 1f);
            return m.ToMesh("stream");
        }

        const float LipY = 9.3f;

        void Ladles(Act o)
        {
            foreach (var s in o.H.Spots!)
            {
                var road = OnRoad(s);
                var off = Vec2.Distance(s, road) > 0.1f ? Vec2.Normalize(s - road) : V(1, 0);
                var n = Node("ladle", o.Body);   // (hinged at its lip, over the spot; its body hangs back to its side)
                n.localPosition = U(s, LipY);
                n.localRotation = Along(-off);
                var f = new Fab();
                f.Lathe(_iron, new Vector3(0, -3.1f, -2.0f), new[] { (0f, 0f), (1.25f, 0.05f), (1.6f, 0.9f), (1.95f, 3.1f), (2.05f, 3.3f), (1.7f, 3.3f), (1.6f, 2.6f) }, 18);
                f.Lathe(_yellow, new Vector3(0, -1.9f, -2.0f), new[] { (1.86f, 0f), (1.96f, 0.6f) }, 18);
                f.Lathe(_hot, new Vector3(0, -0.45f, -2.0f), new[] { (1.72f, 0f), (0f, 0.02f) }, 18);
                f.Box(_iron, new Vector3(0, -0.12f, -0.15f), new Vector3(0.9f, 0.3f, 0.8f));
                f.Commit(n, "ladle");
                var hang = new Fab();
                var at = U(s + off * 2.0f, 0);
                foreach (float x in new[] { -1f, 1f })
                    hang.Beam(_steel, at + Vector3.up * (LipY - 1.4f) + Along(-off) * new Vector3(x * 2.15f, 0, 0), at + Vector3.up * 14.6f + Along(-off) * new Vector3(x * 0.5f, 0, 0), 0.22f);
                hang.Box(_oxide, at + Vector3.up * 14.9f, new Vector3(1.8f, 1.2f, 2.2f));
                hang.Commit(o.Body, "hanger");
                o.Bits.Add(n);
            }
            o.Bits.Add(Piece(o.Body, "pour", StreamMesh(0.5f, LipY), _pour).transform);
            o.Pool = Piece(o.Body, "pool", _disc, _molten);
            o.Scorch = Piece(o.Body, "scorch", _disc, _shadowM);
            o.Sparks = new Puffs(o.Body, _sparkM, 26, true);
            o.Smoke = new Puffs(o.Body, _smokeM, 7);
            o.L = Lit(0, 3, 0, Furn, 24, 0);
        }

        /// <summary>A press's ram: its block (Core's box from above), hung on its piston; the die under it.</summary>
        const float RamUp = 7.6f;

        void Press(Act o)
        {
            float l = (float)o.H.HalfL * 2f, w = (float)o.H.HalfW * 2f;
            var f = new Fab();
            f.Box(_yellow, new Vector3(0, 2.05f, 0), new Vector3(w, 2.5f, l));
            f.Box(_stripe, new Vector3(0, 0.55f, 0), new Vector3(w + 0.04f, 0.9f, l + 0.04f), null, 1.6f);
            f.Box(_iron, new Vector3(0, 0.06f, 0), new Vector3(w - 0.1f, 0.12f, l - 0.1f));
            f.Box(_iron, new Vector3(0, 3.5f, 0), new Vector3(w * 0.7f, 0.5f, l * 0.8f));
            f.Tube(_steel, new Vector3(0, 3.5f, 0), new Vector3(0, 15f, 0), 1.05f, 16);
            foreach (float s in new[] { -1f, 1f })
                f.Tube(_brass, new Vector3(s * w * 0.4f, 3.2f, 0), new Vector3(s * w * 0.4f, 14.6f, 0), 0.2f, 9);
            f.Commit(o.Body, "ram");
            var lamp = new RockMesh();
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                {
                    float x = (k - 1) * 1.3f, z = s * (l * 0.5f + 0.03f);
                    lamp.Quad(new Vector3(x - 0.4f, 1.6f, z), new Vector3(x + 0.4f, 1.6f, z), new Vector3(x + 0.4f, 2.4f, z), new Vector3(x - 0.4f, 2.4f, z), Vector3.forward * s);
                }
            o.Bits.Add(lamp.Commit(o.Body, "ram lamps", _warnM, false)!.transform);
            o.Smoke = new Puffs(Root, _dustM, 18);
            o.Sparks = new Puffs(Root, _sparkM, 16, true);
        }

        void Sprays(Act o)
        {
            foreach (var s in o.H.Spots!)
            {
                var f = new Fab();
                f.Beam(_steel, new Vector3(0, 9.2f, 0), new Vector3(0, 7.6f, 0), 0.35f);
                f.Box(_iron, new Vector3(0, 7.5f, 0), new Vector3(2.6f, 0.4f, 2.6f));
                for (int k = 0; k < 9; k++)
                    f.Lathe(_brass, new Vector3((k % 3 - 1) * 0.95f, 7.0f, (k / 3 - 1) * 0.95f), new[] { (0.24f, 0f), (0.1f, 0.35f) }, 8);
                var n = Node("nozzles", o.Body);
                n.localPosition = L(s);
                f.Commit(n, "nozzles");
            }
            var m = new RockMesh();
            // (a puddle: round to its edge, with a few tongues past it: what's slippery is all covered)
            const int N = 40;
            for (int k = 0; k < N; k++)
            {
                Vector3 P(int i) { i %= N; float a = i * Mathf.PI * 2f / N, r = 1f + 0.16f * Mathf.Max(0f, Mathf.Sin(a * 5f) + 0.6f * Mathf.Sin(a * 3f + 1f)); return new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }
                m.Tri(Vector3.zero, P(k), P(k + 1), Vector3.up, 1f);
            }
            o.Pool = Piece(o.Body, "wet paint", m.ToMesh("puddle"), _wet[0]);
            o.Smoke = new Puffs(o.Body, SoftPuff.Mat(new Color(1f, 1f, 1f, 0.75f), "works_spray"), 26);
        }

        void Arm(Act o)
        {
            // hinged at the kerb, lying along +z over exactly its box
            float l = (float)o.H.HalfL * 2f, w = (float)o.H.HalfW * 2f;
            var f = new Fab();
            f.Lathe(_iron, new Vector3(0, 0.25f, 0), new[] { (0f, 0f), (0.62f, 0f), (0.62f, 1.5f), (0.4f, 1.7f), (0f, 1.7f) }, 14);
            f.Box(_yellow, new Vector3(0, 1.0f, l * 0.3f), new Vector3(w, 0.95f, l * 0.6f));
            f.Box(_stripe, new Vector3(0, 1.0f, l * 0.52f), new Vector3(w + 0.03f, 0.98f, 0.8f), null, 1.6f);
            f.Tube(_steel, new Vector3(0, 1.55f, 0.6f), new Vector3(0, 1.55f, l * 0.55f), 0.13f, 8);
            foreach (float s in new[] { -1f, 1f })
            {
                f.Box(_iron, new Vector3(s * w * 0.42f, 1.0f, l * 0.68f), new Vector3(0.16f, 0.8f, l * 0.2f));
                f.Box(_iron, new Vector3(s * w * 0.42f, 0.55f, l * 0.78f), new Vector3(0.16f, 0.3f, l * 0.26f));
            }
            f.Commit(o.Body, "arm");
            var m = new ToyMesh();
            BombBody(m, new Vector3(0, 0.95f, l * 0.76f), Quaternion.identity, l * 0.48f, C.Red, C.White);
            m.Put(o.Body, "warhead");
            var mast = new Fab();
            mast.Tube(_steel, Vector3.zero, Vector3.up, 0.3f, 12);
            var mn = Node("mast");
            mast.Commit(mn, "mast");
            o.Bits.Add(mn);
            // where it sweeps: the quarter circle to its reach
            var arc = new RockMesh();
            const int N = 18;
            for (int k = 0; k < N; k++)
            {
                Vec2 D(int i) => o.H.Turned((double)i / N);
                foreach (var (r0, r1) in new[] { (l - 0.22f, l), (l * 0.62f, l * 0.62f + 0.12f), (l * 0.3f, l * 0.3f + 0.12f) })
                    arc.Quad(L(o.H.A + D(k) * r0, 0.095), L(o.H.A + D(k) * r1, 0.095), L(o.H.A + D(k + 1) * r1, 0.095), L(o.H.A + D(k + 1) * r0, 0.095), Vector3.up);
            }
            foreach (int k in new[] { 0, N })
            {
                Vec2 d = o.H.Turned((double)k / N), n = new Vec2(-d.Y, d.X) * 0.1f;
                arc.Quad(L(o.H.A - n, 0.095), L(o.H.A + n, 0.095), L(o.H.A + d * l + n, 0.095), L(o.H.A + d * l - n, 0.095), Vector3.up);
            }
            o.Mark = arc.Commit(Root, "warning", _warnM, false)!.GetComponent<Renderer>();
        }

        float[] _sweepY = Array.Empty<float>();

        /// <summary>The sweeper: a lattice boom from the mast to its scraper (Core's box), which follows the ledge up and down.</summary>
        void Sweeper(Act o)
        {
            var h = o.H;
            _sweepY = new float[360];
            var known = new bool[360];
            float r = Vec2.Distance(h.A, h.Hub);
            for (int k = 0; k < 360; k++)
            {
                double a = k * Math.PI / 180.0;
                var p = h.Hub + V(Math.Cos(a) * r, Math.Sin(a) * r);
                known[k] = RoadDist(p) < 4.6;
                _sweepY[k] = known[k] ? (float)Ln.RoadY(p) : 0f;
            }
            // over the gap, where there's no road: a smooth way back
            for (int k = 0; k < 360; k++)
            {
                if (known[k] || !known[(k + 359) % 360])
                    continue;
                int n = 0;
                while (!known[(k + n) % 360]) n++;
                float y0 = _sweepY[(k + 359) % 360], y1 = _sweepY[(k + n) % 360];
                for (int i = 0; i < n; i++)
                    _sweepY[(k + i) % 360] = Mathf.SmoothStep(y0, y1, (i + 1f) / (n + 1f));
                break;
            }
            float l0 = r - (float)h.HalfL, l1 = r + (float)h.HalfL, w = (float)h.HalfW * 2f;
            var f = new Fab();
            f.Truss(_orange, new Vector3(0, 3.6f, 1.4f), new Vector3(0, 3.6f, l1), 1.5f, 1.1f, 0.2f, 1.7f);
            f.Truss(_orange, new Vector3(0, 3.6f, -7f), new Vector3(0, 3.6f, -1.4f), 1.5f, 1.1f, 0.2f, 1.7f);
            f.Box(_conc, new Vector3(0, 3.9f, -6.6f), new Vector3(2.4f, 2.4f, 2f), null, 8f);
            f.Box(_iron, new Vector3(0, 4.3f, 0), new Vector3(3f, 2.6f, 3f));
            // the scraper: a guard with a brush in it that turns
            f.Box(_yellow, new Vector3(0, 1.85f, r), new Vector3(w, 0.5f, l1 - l0));
            foreach (float z in new[] { l0 + 0.08f, l1 - 0.08f })
            {
                f.Box(_stripe, new Vector3(0, 1.1f, z), new Vector3(w, 1.9f, 0.16f), null, 1.6f);
                f.Beam(_steel, new Vector3(0, 2.0f, z + (z < r ? 0.6f : -0.6f)), new Vector3(0, 3.8f, z + (z < r ? 0.6f : -0.6f)), 0.35f);
            }
            f.Commit(o.Body, "sweeper");
            var b = Node("brush", o.Body);
            b.localPosition = new Vector3(0, 0.95f, r);
            for (int k = 0; k < 10; k++)
            {
                var q = Quaternion.Euler(0, 0, k * 36f);
                f.Box(k % 2 == 0 ? _oxide : _black, q * new Vector3(0, 0.5f, 0), new Vector3(0.16f, 0.72f, l1 - l0 - 0.4f), q);
            }
            f.Tube(_steel, new Vector3(0, 0, -(l1 - l0) * 0.48f), new Vector3(0, 0, (l1 - l0) * 0.48f), 0.24f, 10);
            f.Commit(b, "brush");
            o.Bits.Add(b);
            // what it will sweep next: an apron of light going ahead of it (it goes clockwise from above: to its right)
            var m = new RockMesh();
            const int N = 10;
            for (int k = 0; k < N; k++)
                foreach (var (r0, r1) in new[] { (l0, l0 + 0.2f), (l1 - 0.2f, l1), (l0, l1) })
                {
                    if (r1 - r0 > 1f && k != N - 1 && k % 3 != 0)
                        continue;
                    float a0 = (k + (r1 - r0 > 1f ? 0.72f : 0f)) * 2.0f * Mathf.Deg2Rad, a1 = (k + 1) * 2.0f * Mathf.Deg2Rad;
                    Vector3 P(float a, float q) => new Vector3(Mathf.Sin(a) * q, 0f, Mathf.Cos(a) * q);
                    m.Quad(P(a0, r0), P(a0, r1), P(a1, r1), P(a1, r0), Vector3.up);
                }
            _apron = m.ToMesh("apron");
            _apron.MarkDynamic();
            _apronAt = _apron.vertices;
            _apronNow = new Vector3[_apronAt.Length];
            o.Mark = Piece(Root, "warning", _apron, _warnM);
            o.Smoke = new Puffs(Root, _dustM, 10);
        }

        Mesh _apron = null!;
        Vector3[] _apronAt = Array.Empty<Vector3>(), _apronNow = Array.Empty<Vector3>();

        void Scald(Act o)
        {
            // a tear in the fat pipe, a rag tied round it
            var road = OnRoad(o.H.A);
            var at = U(road + o.Off * 8.8f, o.Y + 1.0);
            var q = Along(-o.Off);
            _fab.Box(_black, at, new Vector3(1.1f, 0.5f, 0.12f), q * Quaternion.Euler(0, 0, 12));
            _fab.Box(_oxide, at + q * new Vector3(1.0f, 0, -0.1f), new Vector3(0.5f, 1.8f, 0.5f), q);
            _fab.Commit(Root, "burst pipe");
            o.Smoke = new Puffs(o.Body, _steamM, 34);
        }

        void Tipper(Act o)
        {
            var m = new ToyMesh();   // (nose along +z, 5.2 x 2.6 m)
            m.Box(new Vector3(0, 0.75f, 0), new Vector3(1.5f, 0.35f, 5.0f), C.Dark);
            m.Box(new Vector3(0, 1.85f, 1.75f), new Vector3(2.4f, 1.9f, 1.5f), C.Orange).Box(new Vector3(0, 2.3f, 2.0f), new Vector3(2.2f, 0.75f, 1.1f), C.Glass).Box(new Vector3(0, 2.86f, 1.75f), new Vector3(2.5f, 0.12f, 1.6f), C.Orange);
            m.Box(new Vector3(0, 0.95f, 2.52f), new Vector3(2.5f, 0.5f, 0.18f), C.Yellow).Box(new Vector3(0, 1.5f, 2.53f), new Vector3(1.4f, 0.5f, 0.06f), C.Dark);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Ball(new Vector3(x * 0.92f, 1.42f, 2.52f), 0.19f, C.Lamp);
                m.Rod(new Vector3(x * 1.1f, 2.6f, 0.9f), new Vector3(x * 1.1f, 3.7f, 0.9f), 0.09f, C.Silver);
                foreach (float z in new[] { 1.7f, -0.6f, -1.75f })
                    m.Rod(new Vector3(x * 1.28f, 0.56f, z), new Vector3(x * 0.86f, 0.56f, z), 0.56f, C.Black, 14).Rod(new Vector3(x * 1.29f, 0.56f, z), new Vector3(x * 1.2f, 0.56f, z), 0.26f, C.Yellow, 10);
            }
            m.Put(o.Body, "tipper");
            var bed = Node("bed", o.Body);
            bed.localPosition = new Vector3(0, 1.0f, -2.5f);
            var f = new Fab();
            f.Box(_oxide, new Vector3(0, 0.1f, 1.65f), new Vector3(2.5f, 0.16f, 3.3f));
            foreach (float x in new[] { -1f, 1f })
                f.Box(_oxide, new Vector3(x * 1.2f, 0.8f, 1.65f), new Vector3(0.14f, 1.4f, 3.3f));
            f.Box(_oxide, new Vector3(0, 0.9f, 3.25f), new Vector3(2.5f, 1.7f, 0.14f));
            f.Commit(bed, "bed");
            for (int k = 0; k < 11; k++)
            {
                var b = new RockMesh();
                b.Butte(new Vector3(-0.75f + 0.75f * (k % 3), 0.35f + 0.25f * (k % 2), 0.4f + 0.8f * (k / 3)), 0.55f, 0.5f, 0.75f, k * 40, 9510 + k, 6, 0.5f);
                b.Commit(bed, "slag", k % 4 == 1 ? _hot : _slagM ??= Slaggy(), false);
            }
            o.Bits.Add(bed);
            o.Smoke = new Puffs(Root, _sootM, 12);
            Man(o.Body, 301, Suit.Sleeping, C.Orange, null, new Vector3(-0.45f, 1.15f, 1.95f));
        }

        void MagnetLook(Act o)
        {
            float l = (float)o.H.HalfL * 2f, w = (float)o.H.HalfW * 2f;
            var f = new Fab();   // (long side along +z)
            f.Box(_oxide, new Vector3(0, 0.75f, 0), new Vector3(w, 1.1f, l));
            f.Box(_steel, new Vector3(0, 0.12f, 0), new Vector3(w - 0.3f, 0.26f, l - 0.3f));
            foreach (float z in new[] { -1f, 0f, 1f })
                f.Box(_yellow, new Vector3(0, 1.35f, z * l * 0.32f), new Vector3(w * 0.8f, 0.3f, 0.7f));
            f.Commit(o.Body, "magnet");
            for (int k = 0; k < 4; k++)
            {
                var chain = Piece(o.Body, "chain", ChainMesh(), _iron).transform;
                chain.localPosition = new Vector3((k % 2 == 0 ? -1 : 1) * w * 0.4f, 1.3f, (k < 2 ? -1 : 1) * l * 0.4f);
                o.Bits.Add(chain);
            }
            // bits stuck to it
            var m = new ToyMesh();
            for (int k = 0; k < 16; k++)
            {
                var p = new Vector3((Hh(k, 31) - 0.5f) * (w - 0.5f), -0.12f, (Hh(k, 32) - 0.5f) * (l - 0.6f));
                m.At = Matrix4x4.TRS(p, Quaternion.Euler(360f * Hh(k, 33), 360f * Hh(k, 34), 0), Vector3.one);
                if (k % 3 == 0) m.Rod(new Vector3(0, -0.4f, 0), new Vector3(0, 0.4f, 0), 0.08f, C.Rust);
                else if (k % 3 == 1) m.Lathe(Vector3.zero, C.Grey, new[] { (0.12f, 0f), (0.3f, 0f), (0.3f, 0.12f), (0.12f, 0.12f) }, 9);
                else m.Box(Vector3.zero, new Vector3(0.5f, 0.07f, 0.35f), C.Silver);
            }
            m.Put(o.Body, "bits");
            // its pull: rings of light coming up from the road, exactly over its box
            var ring = new RockMesh();
            Vector3 E(float x, float z) => new Vector3(x * w * 0.5f, 0, z * l * 0.5f);
            foreach (var (a, b) in new[] { (E(-1, -1), E(1, -1)), (E(1, -1), E(1, 1)), (E(1, 1), E(-1, 1)), (E(-1, 1), E(-1, -1)) })
                ring.Quad(a, b, b + Vector3.up * 0.5f, a + Vector3.up * 0.5f, Vector3.up);
            var mesh = ring.ToMesh("pull");
            for (int k = 0; k < 6; k++)
                o.Bits.Add(Piece(Root, "pull", mesh, _fieldM).transform);
            o.L = Lit(0, 4, 0, Col(0.5, 0.65, 1.0), 16, 0);
        }

        static Mesh ChainMesh()
        {
            var f = new RockMesh();
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2, b = a + Mathf.PI / 2;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.09f, q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * 0.09f;
                f.Quad(p, q, q + Vector3.up, p + Vector3.up, p + q);
            }
            return f.ToMesh("chain");
        }

        void ShellLook(Act o)
        {
            var n = Node("shell", o.Body);
            var m = new ToyMesh();
            BombBody(m, Vector3.zero, Quaternion.identity, 2.6f, C.Dark, C.Red);
            m.Put(n, "shell");
            o.Bits.Add(n);
            o.Pool = Piece(o.Body, "shadow", _disc, _shadowM);
            o.Scorch = Piece(o.Body, "scorch", _disc, _shadowM);
            o.Fire = new Puffs(o.Body, _fireM, 16);
            o.Smoke = new Puffs(o.Body, _dustM, 24);
            o.Sparks = new Puffs(o.Body, _sparkM, 18, true);
            o.L = Lit(0, 3, 0, Furn, 30, 0);
        }

        /// <summary>Molten steel over its box: a sheet that comes from its uphill side (the furnace, the hill), raggedy a little past its edge.</summary>
        void Spill(Act o)
        {
            var h = o.H;
            float l = (float)h.HalfL, w = (float)h.HalfW;
            Vec2 d = h.Dir, r = new Vec2(-d.Y, d.X);
            var road = OnRoad(h.A);
            float from = h.Shortcut >= 0 ? 0f : Vec2.Dot(h.A - road, r) > 0 ? 1f : -1f;   // (which of its long sides it comes in over)
            float run = h.Shortcut >= 0 ? 0f : 7f;   // (from off the road to its box)
            var m = new RockMesh();
            int nu = 13, nv = h.Shortcut >= 0 ? 9 : 15;
            m.Sheet(nu, nv, l * 2f, w * 2f + run, (u, v) =>
            {
                float al = (u - 0.5f) * 2f * (l + 0.45f), ac = from == 0f ? (v - 0.5f) * 2f * (w + 0.1f) : from * (w + run - v * (2f * w + run + 0.45f));
                if (from != 0f && Mathf.Abs(ac) > w)
                    al *= Mathf.Lerp(1f, 0.55f, (Mathf.Abs(ac) - w) / run);
                return L(h.A + d * al + r * ac, 0.1 + 0.06 * Math.Sin(u * 9 + v * 5));
            }, (u, v) => Mathf.Min(1.9f - 1.75f * Mathf.InverseLerp(l - 0.15f, l + 0.45f, Mathf.Abs(u - 0.5f) * 2f * (l + 0.45f)), from == 0f ? 9f : 1f + 6f * (1f - v)));
            o.Pool = Piece(o.Body, "steel", m.ToMesh("steel"), _molten);
            o.Fire = new Puffs(o.Body, _fireM, 8);
            o.Sparks = new Puffs(o.Body, _sparkM, 14, true);
            o.L = Lit(h.A.X, o.Y + 3.5, h.A.Y, Furn, 26, 0);
        }

        void RocketLook(Act o)
        {
            var m = new ToyMesh();   // (nose along +z, 2.8 x 1.2 m)
            m.Lathe(new Vector3(0, 0.6f, -1.3f), C.Red, new[] { (0f, 0f), (0.34f, 0f), (0.36f, 1.7f), (0.25f, 2.25f), (0f, 2.7f) }, 14, Quaternion.Euler(90, 0, 0));
            m.Lathe(new Vector3(0, 0.6f, -0.6f), C.White, new[] { (0.375f, 0f), (0.375f, 0.45f) }, 14, Quaternion.Euler(90, 0, 0));
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0, 0, 45 + 90 * k);
                m.Box(new Vector3(0, 0.6f, -1.05f) + q * new Vector3(0, 0.48f, 0), new Vector3(0.06f, 0.4f, 0.6f), C.Dark, q);
            }
            m.Put(o.Body, "rocket");
            o.Fire = new Puffs(o.Body, _fireM, 9);
            o.Smoke = new Puffs(Root, _smokeM, 22);
            o.Sparks = new Puffs(o.Body, _sparkM, 12, true);
            o.L = Lit(0, 2, 0, Furn, 22, 0);
        }

        // ------------------------------------------------------------------ every frame

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u0) = h.At(t);
            float u = (float)u0;
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * u : 0f;
            double since = KaboomMotion.Since(h, t);
            bool after = since >= 0.0 && since < 900.0;
            if (o.Mark != null && h.Id != "sweeper")
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    if ((warn || on) && h.R > 0.0)
                        o.Mark.transform.localPosition = L(p, 0.095);
                    Emit(o.Mark, WarnC * mark);
                }
            }
            var b = o.Body;
            switch (h.Id)
            {
                case "ladle": LadleFrame(o, t, now); break;
                case "press":
                {
                    float up = (float)WorksMotion.Ram(h, t);
                    b.localPosition = L(p, 0.03 + RamUp * up) + new Vector3(jolt * 0.03f, 0, 0);
                    Emit(o.Bits[0].GetComponent<Renderer>(), warn || on ? new Color(3f, 0.25f, 0.1f) * (Calm.On || on || Mathf.Repeat(now * 7f, 1f) < 0.5f ? 1f : 0.1f) : new Color(0.1f, 1.8f, 0.4f));
                    float a = on ? u * (float)h.On : 9f;
                    var g = L(p, 0.1);
                    float hl = (float)h.HalfL, hw = (float)h.HalfW;
                    Vector3 Rim(int k)
                    {
                        float f = (k + Hh(k, 41)) / 18f * 4f, q = f % 1f * 2f - 1f;
                        return f < 1f ? new Vector3(q * hw, 0, hl) : f < 2f ? new Vector3(hw, 0, q * hl) : f < 3f ? new Vector3(q * hw, 0, -hl) : new Vector3(-hw, 0, q * hl);
                    }
                    o.Smoke!.Set(_mpb!, now, k => (g + Rim(k) * (1f + 0.35f * Mathf.Sqrt(a)) + Vector3.up * (0.2f + 0.7f * a), 0.45f + 0.7f * a, 0.9f * (1f - a / 1.0f), default), a < 1f);
                    o.Sparks!.Set(_mpb!, now, k => { var w = Rim(k); var v = w.normalized * (5f + 5f * Hh(k, 42)) + Vector3.up * (1.5f + 4f * Hh(k, 43)); return (g + w + v * a + Vector3.down * 9f * a * a, 0.05f, 1f - a / 0.45f, (v + Vector3.down * 18f * a) * 0.05f); }, a < 0.45f);
                    break;
                }
                case "paint": PaintFrame(o, t, now); break;
                case "robot_arm":
                {
                    float fold = (float)WorksMotion.Folded(h, t);
                    float y = Mathf.Lerp(0.0f, 3.6f, fold);
                    b.localPosition = L(h.A, y);
                    b.localRotation = Along(h.DirAt(t)) * Quaternion.Euler(jolt * 1.2f, 0, 0);
                    var mast = o.Bits[0];
                    float top = 5.6f;   // (the shoulder's own underside, fixed: over the floor, not the slope)
                    mast.localPosition = L(h.A, y + 1.6);
                    mast.localScale = new Vector3(1f, Mathf.Max(0.05f, top - y - 1.6f), 1f);
                    break;
                }
                case "sweeper": SweeperFrame(o, t, now); break;
                case "scald":
                {
                    double f = ManorMotion.Out(h, t, 0.3, 0.7);
                    Vector3 src = U(OnRoad(h.A) + o.Off * 8.7f, o.Y + 1.0), to = L(h.A, 0.4);
                    float much = warn ? Mathf.Max(0.25f * u, (float)f) : (float)f, r = (float)h.R;
                    o.Smoke!.Set(_mpb!, now, k =>
                    {
                        float a = Cyc(now, (Calm.On ? 0.5f : 1.25f), Hh(k, 51));
                        if (k > 34 * Mathf.Sqrt(much)) return default;
                        if (k % 3 == 0 && f > 0.5)   // (all over the spot that hurts)
                            return (to + new Vector3(Mathf.Cos(k * 2.4f + now), 0.1f + 1.4f * a, Mathf.Sin(k * 2.4f + now)) * (r * 0.62f), 0.7f + 0.6f * a, 0.85f * (1f - a) * (float)f, default);
                        var q = Vector3.Lerp(src, to, a * Mathf.Max(0.35f, (float)f)) + new Vector3(Hh(k, 52) - 0.5f, Hh(k, 53) * 0.8f, Hh(k, 54) - 0.5f) * (1.6f * a);
                        return (q, 0.25f + 1.0f * a, (1f - 0.6f * a) * (warn && f < 0.1 ? 0.6f : 1f), default);
                    }, much > 0.01f);
                    break;
                }
                case "tipper":
                {
                    bool there = WorksMotion.Tipper(h, t, out double along);
                    Shown(b, there);
                    if (there)
                    {
                        var (at, d) = TipperAt(h, along);
                        double y = Lie(at), y1 = Lie(at + d * 2f), y0 = Lie(at - d * 2f);
                        b.localPosition = U(at, Math.Max(y, (y0 + y1) * 0.5) + 0.05 + 0.03 * Mathf.Sin(now * (Calm.On ? 3f : 23f)));
                        b.localRotation = Along(d) * Quaternion.Euler(-(float)(Math.Atan2(y1 - y0, 4.0) * 180.0 / Math.PI), 0, 1.2f * Mathf.Sin(now * 9f));
                        o.Bits[0].localRotation = Quaternion.Euler(-34f * (float)ManorMotion.Smooth(h.Warn + h.On + 0.3, h.Warn + h.On + 1.5, KaboomMotion.Into(h, t)), 0, 0);
                    }
                    double v = Vec2.Distance(h.A, h.B) / h.On;
                    o.Smoke!.Set(_mpb!, now, k =>
                    {
                        float a = Cyc(t, (Calm.On ? 0.5f : 1.1f), k / 12f);
                        var (at, _) = TipperAt(h, along - v * a * 0.9);
                        return (L(at, 3.8 + 2.2 * a) + new Vector3(k % 2 == 0 ? 1f : -1f, 0, 0), 0.3f + 0.9f * a, 0.85f * (1f - a), default);
                    }, there);
                    break;
                }
                case "magnet": MagnetFrame(o, t, now); break;
                case "test_shell": ShellFrame(o, t, now); break;
                case "molten_steel":
                case "spill":
                {
                    double f = ManorMotion.Out(h, t, h.Shortcut >= 0 ? 0.7 : 1.4, 2.2);
                    Shown(o.Pool, f > 0.01);
                    if (f > 0.01)
                        LavaOf(o.Pool!, on ? 1f : (float)f, after ? Mathf.Lerp(0.5f, 1.75f, (float)f) : 1.85f);
                    var c = L(h.A, 0.1);
                    var d = Along(h.Dir);
                    float hl = (float)h.HalfL * 0.95f, hw = (float)h.HalfW * 0.9f;
                    o.Sparks!.Set(_mpb!, now, k =>
                    {
                        float a = Cyc(now, (Calm.On ? 0.5f : 1.3f), Hh(k, 61)), id = k + 17 * Mathf.Floor(now * (Calm.On ? 0.5f : 1.3f) + Hh(k, 61));
                        var s = new Vector3((Hh((int)id, 62) - 0.5f) * 2f * hw, 0, (Hh((int)id, 63) - 0.5f) * 2f * hl);
                        var v = new Vector3(Hh((int)id, 64) - 0.5f, 3.2f + 2f * Hh((int)id, 65), Hh((int)id, 66) - 0.5f);
                        return (c + d * s + v * a + Vector3.down * 5f * a * a, 0.045f, 1f - a, (v + Vector3.down * 10f * a) * 0.05f);
                    }, f > 0.8);
                    o.Fire!.Set(_mpb!, now, k => { float a = Cyc(now, (Calm.On ? 0.45f : 0.8f), Hh(k, 67)); return (c + d * new Vector3((Hh(k, 68) - 0.5f) * 2f * hw, 0.2f + 1.3f * a, (Hh(k, 69) - 0.5f) * 2f * hl), 0.55f * (1f - a) + 0.12f, 0.8f * (1f - a), default); }, f > 0.9);
                    Glare(o.L, (Calm.On ? (float)f * 90f : (float)f * 90f * (0.9f + 0.1f * Mathf.Sin(now * 13f))));
                    break;
                }
                case "rocket": RocketFrame(o, t, now); break;
            }
        }

        static void Glare(Light? l, float power, Vector3? at = null) => Calm.Light(l, power, at);

        void LadleFrame(Act o, double t, float now)
        {
            var h = o.H;
            int n = h.Spots!.Length, who = h.Cycle(t) % n;
            var (st, u) = h.At(t);
            bool on = st == KartHazardState.Active;
            double f = ManorMotion.Out(h, t, h.Warn * 0.8, 1.0), since = KaboomMotion.Since(h, t);
            for (int k = 0; k < n; k++)
            {
                float tip = k == who ? (float)f : 0f;
                o.Bits[k].localRotation = Along(-OffAt(h.Spots[k])) * Quaternion.Euler(46f * tip + 1.5f * Mathf.Sin(now * 1.1f + k), 0, 0);
            }
            var s = L(h.Spots[who], 0.0);
            var (low, high) = KaboomMotion.Curtain(h, t);
            var pour = o.Bits[n];
            float drop = LipY - 0.2f, y1 = drop * (1f - (float)high), y0 = drop * (1f - (float)low);
            bool runs = low > 0.02 && high < 0.98;
            Shown(pour, runs);
            if (runs)
            {
                pour.localPosition = s + Vector3.up * y0;
                float wide = SoftPuff.Near(pour.parent.TransformPoint(s), 0.5f, true);
                pour.localScale = new Vector3(wide, y1 - y0, wide);
            }
            float r = (float)h.R;
            bool pool = on || since >= 0.0 && since < 1.6;
            Shown(o.Pool, pool);
            Shown(o.Scorch, pool);
            if (pool)
            {
                float k = on ? 1f : 1f - (float)since / 1.6f;
                o.Pool!.transform.localPosition = s + Vector3.up * 0.09f;
                o.Pool.transform.localScale = new Vector3(r, 1f, r);
                LavaOf(o.Pool, k, on ? 1.9f : 0.5f + 1.2f * k);
                o.Scorch!.transform.localPosition = s + Vector3.up * 0.08f;
                o.Scorch.transform.localScale = new Vector3(r * 1.05f, 1f, r * 1.05f);
            }
            o.Sparks!.Set(_mpb!, now, k =>
            {
                float q = Cyc(now, (Calm.On ? 0.5f : 1.7f), Hh(k, 71)), w = k * 2.4f + Mathf.Floor(now * (Calm.On ? 0.5f : 1.7f) + Hh(k, 71)) * 1.9f;
                var v = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * (2.2f + 3f * Hh(k, 72)) + Vector3.up * (3.5f + 3.5f * Hh(k, 73));
                q *= 0.75f;
                return (s + Vector3.up * 0.2f + v * q + Vector3.down * 6.5f * q * q, 0.06f, 1.2f - q, (v + Vector3.down * 13f * q) * 0.055f);
            }, on);
            o.Smoke!.Set(_mpb!, now, k => { float a = Cyc(now, 0.5f, k / 7f); return (s + new Vector3(Mathf.Cos(k * 2.4f), 0.6f + 5f * a, Mathf.Sin(k * 2.4f)) , 0.6f + 1.5f * a, 0.4f * (1f - a), default); }, pool);
            Glare(o.L, on ? (Calm.On ? 120f : 120f + 14f * Mathf.Sin(now * 17f)): pool ? 40f : (float)f * 50f, s + Vector3.up * (on || pool ? 2.6f : 7f));
        }

        Vec2 OffAt(Vec2 s)
        {
            var road = OnRoad(s);
            return Vec2.Distance(s, road) > 0.1f ? Vec2.Normalize(s - road) : V(1, 0);
        }

        void PaintFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            var s = L(h.Pos(t), 0.0);
            int k0 = h.Cycle(t) % Paints.Length;
            bool on = st == KartHazardState.Active;
            double f = ManorMotion.Out(h, t, h.Warn * 0.5, 0.9);
            Shown(o.Pool, f > 0.01);
            if (f > 0.01)
            {
                float r = (float)(h.R * f);
                o.Pool!.sharedMaterial = _wet[k0];
                o.Pool.transform.localPosition = s + Vector3.up * 0.09f;
                o.Pool.transform.localScale = new Vector3(r, 1f, r);
            }
            double c = KaboomMotion.Into(h, t);
            bool spray = c > 0.25 && c < h.Warn + 0.7;
            var col = Paints[k0];
            col.a = 0.75f;
            o.Smoke!.Set(_mpb!, now, k =>
            {
                float a = Cyc(now, 1.5f, Hh(k, 81)), w = k * 2.4f;
                return (s + new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * (0.4f + 1.5f * a * Hh(k, 82)) + Vector3.up * (7f * (1f - a)), 0.3f + 0.8f * a, 1f - 0.5f * a, default);
            }, spray);
            foreach (var q in o.Smoke.R)
                if (spray && q.gameObject.activeSelf)
                {
                    _mpb!.Clear();
                    _mpb.SetColor(BaseId, new Color(col.r, col.g, col.b, col.a * Calm.PuffNow(q)));
                    q.SetPropertyBlock(_mpb);
                }
        }

        float SweepY(double deg)
        {
            float x = Mathf.Repeat((float)deg, 360f);
            int i = (int)x % 360;
            return Mathf.Lerp(_sweepY[i], _sweepY[(i + 1) % 360], x - Mathf.Floor(x));
        }

        void SweeperFrame(Act o, double t, float now)
        {
            var h = o.H;
            var d = h.DirAt(t);
            double a = Math.Atan2(d.Y, d.X) * 180.0 / Math.PI;
            float y = SweepY(a);
            o.Body.localPosition = U(h.Hub, y + 0.04);
            o.Body.localRotation = Along(d);
            o.Bits[0].localRotation = Quaternion.Euler(0, 0, -now * 420f);
            // the apron ahead of it lies on the ledge, however that climbs
            float r = Vec2.Distance(h.A, h.Hub);
            var v = _apronNow;
            Array.Copy(_apronAt, v, v.Length);
            for (int i = 0; i < v.Length; i++)
            {
                float ahead = Mathf.Atan2(v[i].x, v[i].z) * Mathf.Rad2Deg;
                double w = (a + ahead + 2.5) * Math.PI / 180.0;
                float q = new Vector2(v[i].x, v[i].z).magnitude;
                v[i] = L(h.Hub + V(Math.Cos(w) * q, Math.Sin(w) * q), 0.1);
            }
            _apron.vertices = v;
            _apron.RecalculateBounds();
            bool road = RoadDist(h.Pos(t)) < 5.5;
            float near = Calm.Level(o, road ? Calm.On ? 0.85f : 0.65f + 0.35f * Mathf.Sin(now * 9f) : 0f);
            Shown(o.Mark, near > 0.01f);
            if (near > 0.01f)
                Emit(o.Mark!, WarnC * near);
            o.Smoke!.Set(_mpb!, now, k =>
            {
                float q = Cyc(now, 0.9f, k / 10f);
                double w = (a - 2 - 7 * q) * Math.PI / 180.0;
                return (L(h.Hub + V(Math.Cos(w), Math.Sin(w)) * (r + 4.2f * (Hh(k, 91) - 0.5f)), 0.4 + 1.2 * q), 0.4f + 0.7f * q, 0.6f * (1f - q), default);
            }, road);
        }

        void MagnetFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool on = st == KartHazardState.Active;
            float down = (float)ManorMotion.Out(h, t, h.Warn * 0.8, 1.4), y = Mathf.Lerp(12.5f, 5.0f, down);
            var g = L(h.A, 0);
            o.Body.localPosition = g + Vector3.up * y + new Vector3(0.25f * Mathf.Sin(now * 0.9f), 0, 0.2f * Mathf.Cos(now * 1.1f)) * (1f - down);
            o.Body.localRotation = Along(h.Dir) * Quaternion.Euler(1.5f * Mathf.Sin(now * 1.2f) * (1f - down), 0, (Calm.On ? 0f : on ? 0.6f * Mathf.Sin(now * 40f) : 0f));
            for (int k = 0; k < 4; k++)
                o.Bits[k].localScale = new Vector3(1f, 18.0f - y - 1.3f, 1f);
            for (int k = 0; k < 6; k++)
            {
                var b = o.Bits[4 + k];
                Shown(b, on);
                if (!on)
                    continue;
                float a = Cyc(now, (Calm.On ? 0.3f : 0.9f), k / 6f);
                b.localPosition = g + Vector3.up * (0.1f + a * (y - 0.4f));
                b.localRotation = Along(h.Dir);
            }
            Glare(o.L, on ? (Calm.On ? 34f : 34f + 8f * Mathf.Sin(now * 31f)): 0f, g + Vector3.up * 3.4f);
        }

        void ShellFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u0) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var s = h.Pos(t);
            var g = L(s, 0);
            float R = (float)h.R, u = (float)u0;
            bool up = WorksMotion.Shell(h, t, Gun, GunY, out var at, out double y, out _);
            var n = o.Bits[0];
            Shown(n, up);
            if (up)
            {
                WorksMotion.Shell(h, t + 0.02, Gun, GunY, out var at2, out double y2, out _);
                var p = U(at, y + 0.4);
                n.localPosition = p;
                var way = U(at2, y2 + 0.4) - p;
                if (way.sqrMagnitude > 1e-5f && way.magnitude < 6f)
                    n.localRotation = Quaternion.LookRotation(way);
            }
            Shown(o.Pool, warn);
            if (warn)
            {
                float q = R * Mathf.Lerp(0.2f, 0.95f, u);
                o.Pool!.transform.localPosition = g + Vector3.up * 0.085f;
                o.Pool.transform.localScale = new Vector3(q, 1f, q);
            }
            double since = KaboomMotion.Since(h, t);
            bool mark = on || since >= 0 && since < 1.0;
            Shown(o.Scorch, mark);
            if (mark)
            {
                o.Scorch!.transform.localPosition = g + Vector3.up * 0.08f;
                o.Scorch.transform.localScale = new Vector3(R, 1f, R) * (on ? 1f : 1f - (float)since);
            }
            // the burst: fire over the whole spot at once, earth thrown up, falling back
            float a = on ? u * (float)h.On : 9f;
            o.Fire!.Set(_mpb!, now, k => { float w = k * 2.4f, q = Mathf.Clamp01(a / 0.55f); return (g + new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * (R * 0.85f * Mathf.Sqrt((k + 0.5f) / 16f)) + Vector3.up * (0.6f + (1.5f + 3f * Hh(k, 101)) * q), 0.9f + 0.9f * q, 1f - q, default); }, a < 0.55f);
            o.Smoke!.Set(_mpb!, now, k =>
            {
                float w = k * 2.4f, up2 = (4f + 7f * Hh(k, 102)) * a - 6f * a * a;
                return (g + new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * (R * (0.35f + 0.6f * Hh(k, 103)) * (0.6f + 0.5f * a)) + Vector3.up * Mathf.Max(0.3f, up2), 0.5f + 0.9f * a, 1.05f - a / 1.1f, default);
            }, on);
            o.Sparks!.Set(_mpb!, now, k => { float w = k * 2.4f; var v = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * (4f + 7f * Hh(k, 104)) + Vector3.up * (5f + 7f * Hh(k, 105)); return (g + v * a + Vector3.down * 8f * a * a, 0.07f, 1f - a / 0.7f, (v + Vector3.down * 16f * a) * 0.05f); }, a < 0.7f);
            Glare(o.L, (Calm.On ? 70f * Calm.Swell((float)(KaboomMotion.Into(h, t) - h.Warn)) : a < 0.4f ? 260f * (1f - a / 0.4f) : 0f), g + Vector3.up * 3f);
            // the gun follows its next spot, and kicks as it fires
            if (_gun != null && _barrel != null)
            {
                var d = Vec2.Normalize(s - Gun);
                _gun.localRotation = Along(d);
                double c = KaboomMotion.Into(h, t) - (h.Warn - WorksMotion.Flight);
                float kick = c >= 0 && c < 0.8 ? (float)(Math.Exp(-c * 5.0) * 1.6) : 0f;
                _barrel.localRotation = Quaternion.Euler(-46f, 0, 0);
                _barrel.localPosition = new Vector3(0, 4.0f, 0.4f) - Quaternion.Euler(-46f, 0, 0) * Vector3.forward * kick;
            }
        }

        void RocketFrame(Act o, double t, float now)
        {
            var h = o.H;
            bool there = WorksMotion.Rocket(h, t, out double along, out double off, out double up);
            Shown(o.Body, there);
            var d = Vec2.Normalize(h.B - h.A);
            var (st, u) = h.At(t);
            bool on = st == KartHazardState.Active;
            double v = Vec2.Distance(h.A, h.B) / h.On;
            Vector3 At(double al, double of, double hi)
            {
                var p = h.A + d * (float)al + o.Off * (float)(of * 7.0);
                return U(p, Lie(h.A + d * (float)Math.Min(al, v * h.On)) + 0.06 + hi + 3.4 * Math.Sin(of * Math.PI * 0.85));
            }
            if (there)
            {
                o.Body.localPosition = At(along, off, up);
                double c = KaboomMotion.Into(h, t);
                float pitch = up > 0 ? -Mathf.Min(70f, 60f * (float)Math.Sqrt(up)) : 0f;
                o.Body.localRotation = Along(d) * Quaternion.Euler(pitch, (float)off * 200f, (float)off * 330f + (on ? now * 500f : 6f * Mathf.Sin(now * (Calm.On ? 3f : 38f)) * (float)Math.Min(1.0, c)));
            }
            bool lit = there && off < 0.5;
            float jet = on || up > 0 ? 1f : 0.35f;
            o.Fire!.Set(_mpb!, now, k => { float a = Cyc(now, (Calm.On ? 0.5f : 5f), k / 9f); return (new Vector3(0, 0.6f, -1.4f - 2.2f * a * jet), (0.42f - 0.3f * a) * (0.6f + jet), 1f - a * 0.7f, default); }, lit);
            o.Sparks!.Set(_mpb!, now, k => { float a = Cyc(now, (Calm.On ? 0.5f : 3f), Hh(k, 111)), w = k * 2.4f + Mathf.Floor(now * (Calm.On ? 0.5f : 3f) + Hh(k, 111)); return (new Vector3(Mathf.Cos(w) * a, 0.6f + Mathf.Sin(w) * a, -1.4f - 3f * a), 0.05f, 1f - a, new Vector3(Mathf.Cos(w), Mathf.Sin(w), -3f) * 0.12f); }, lit);
            o.Smoke!.Set(_mpb!, now, k =>
            {
                float a = Cyc(t, 1.0f, k / 22f);
                if (!WorksMotion.Rocket(h, t - a, out double al, out double of, out double hi) || of > 0.5)
                    return default;
                return (At(al - 1.4, of, hi) + Vector3.up * (0.6f + 1.2f * a), 0.35f + 1.3f * a, 0.8f * (1f - a), default);
            }, KaboomMotion.Into(h, t) >= 0.0 && KaboomMotion.Into(h, t) < h.Warn + h.On + WorksMotion.RocketGone + 1.0);
            Glare(o.L, lit ? 26f * (0.6f + jet) : 0f, there ? o.Body.localPosition + Vector3.up : (Vector3?)null);
        }
    }
}
