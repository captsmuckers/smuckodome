using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Sunny Boardwalk's timed hazards as drawn (Core's KartHazards on the race clock, <see cref="BeachMotion"/>): each marks its reach on the road through its
    /// warning and is exactly on it while active. The shark, the big wheel and its cabins, the runaway car, the glove; what every frame does; the sounds.
    /// </summary>
    public sealed partial class BeachView
    {
        static readonly Color WarnC = new Color(2.6f, 0.62f, 0.12f);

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
            public void Set(MaterialPropertyBlock b, float now, bool on, Func<int, (Vector3 P, float Size, float Alpha, Vector3 Way)> at)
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
            public Renderer? Mark;
            public readonly List<Transform> Bits = new List<Transform>();
            public Puffs? Spray, Drops;
            public Light? L;
            public Vec2 Off;
            public int K;
        }

        /// <summary>A picture in bulbs by the road, dark until what it warns of begins to (you see it long before the ring on the road).</summary>
        readonly List<(Renderer R, KartHazard[] H)> _signs = new List<(Renderer, KartHazard[])>();

        void WarnSign(string drawing, double s, double lat, float size, params KartHazard[] h)
        {
            Vec2 p = LineAt(s, lat), d = LineWay(s, 0);
            double y = KindAt(s) == Kind.Pier ? 0.0 : Math.Max(KindAt(s) == Kind.Coaster ? Ln.ProfAt(s) : 0.0, Low(p));
            var foot = U(p, y - 0.5);
            var post = Painted(Navy);
            _fab.Tube(post, foot, foot + Vector3.up * 3.9f, 0.14f, 8);
            var at = foot + Vector3.up * (4.1f + size * 0.5f);
            // (a round board behind the bulbs, so it reads against the sky)
            var m = new PaintMesh();
            m.At(at + Way(d) * 0.16f, Way(-d));
            m.Bar(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 0), size * 0.68f, size * 0.68f, Navy * 0.8f, 26, true);
            m.Disc(new Vector3(0, 0, -0.1f), Vector3.back, size * 0.68f, Navy * 0.6f, 26);
            m.Commit(Root, "sign board");
            _into = new PaintMesh();
            Drawing(drawing, at, Way(-d), size * 0.86f, 0.15f, 0.075f, 0f);
            for (int k = 0; k < 28; k++)
                Bulb(at + Quaternion.LookRotation(Way(-d)) * new Vector3(Mathf.Cos(k * 0.2244f) * size * 0.65f, Mathf.Sin(k * 0.2244f) * size * 0.65f, 0.02f), 0.07f, k % 2 == 0 ? RedB : Amber);
            var g = _into.Commit(Root, "warning sign", false, PaintMesh.Glowing("beach_sign", 0.12f));
            _into = null;
            if (g != null)
                _signs.Add((g.GetComponent<Renderer>(), h));
        }

        void Signs_()
        {
            KartHazard[] All(string id) => T.Hazards.FindAll(h => h.Id == id).ToArray();
            double S(string id) => LapNear(Haz(id).A);
            WarnSign("cone", S("ice_cream") - 3, 10.6, 2.6f, All("ice_cream"));
            WarnSign("car", Sm(BeachTrack.Top, 0.95), -10.4, 3.0f, All("coaster_car"));
            WarnSign("fist", DoorIn - 5.0, 10.8, 2.8f, All("boxing_glove"));
            WarnSign("fin", SPier + 6, 10.9, 2.8f, All("shark"));
            WarnSign("fin", LapNear(Haz("shark").Spots![0]) - 9, 10.9, 2.8f, All("shark"));
            WarnSign("ghostie", Ghosts.S0 - 4.5, -10.8, 2.8f, All("coffin"));
            WarnSign("lobster", S("crabs") - 12, 10.6, 2.8f, All("crabs"));
            WarnSign("wheel", SPier + 4, -11.0, 3.4f, T.Erupt!);
            WarnSign("wheel", LapNear(Haz("shark").Spots![0]) + 6, -11.4, 3.4f, T.Erupt!);
        }

        void SignFrame(double t, float now)
        {
            foreach (var (r, hs) in _signs)
            {
                bool warn = false, on = false;
                foreach (var h in hs)
                {
                    var s = h.At(t).S;
                    warn |= s == KartHazardState.Warn;
                    on |= s == KartHazardState.Active;
                }
                Emit(r, Color.white * (warn || on ? Calm.On ? 3f : on ? 3f : Mathf.Repeat(now * 4f, 1f) < 0.55f ? 4.2f : 0.5f : 0.1f));
            }
        }

        readonly List<Act> _acts = new List<Act>();
        MaterialPropertyBlock? _mpb;
        Material _warnM = null!, _foamM = null!, _dropM = null!, _dustM = null!, _smokeM = null!, _sparkM = null!, _holeM = null!, _splinterM = null!;
        Mesh _ring = null!;
        Puffs? _cigarSmoke, _wheelSpray, _wheelDust, _splinters, _rivets, _rust;
        Light? _hubL;
        readonly List<Renderer> _wheelBulbs = new List<Renderer>();
        readonly List<(Transform T, Vec2 At, Quaternion Rot)> _loose = new List<(Transform, Vec2, Quaternion)>();
        double _t0;

        /// <summary>Lying on the ground at p.</summary>
        Quaternion Tilt(Vec2 p)
        {
            double gx = (Lie(p + V(1, 0)) - Lie(p - V(1, 0))) * 0.5, gz = (Lie(p + V(0, 1)) - Lie(p - V(0, 1))) * 0.5;
            return Quaternion.FromToRotation(Vector3.up, Way(V(-gx, -gz)) + Vector3.up);
        }

        static float Hh(int k, int q) => RockMesh.Hash(k, q, 9760);
        static float Cyc(double t, float rate, float from) => Mathf.Repeat((float)(t * rate % 1000.0) + from, 1f);

        void Emit(Renderer r, Color e)
        {
            _mpb!.Clear();
            _mpb.SetColor(EmitId, Calm.Glow(r, e));
            r.SetPropertyBlock(_mpb);
        }

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            _warnM = Mats.Glowing(new Color(0.25f, 0.07f, 0.02f), WarnC, "beach_warn");
            _foamM = SoftPuff.Mat(new Color(1.3f, 1.2f, 1.14f, 0.92f), "beach_foam");
            _dropM = SoftPuff.Mat(new Color(0.82f, 0.92f, 1f, 0.9f), "beach_drops", true);
            _dustM = SoftPuff.Mat(new Color(0.93f, 0.78f, 0.6f, 0.9f), "beach_dust");
            _smokeM = SoftPuff.Mat(new Color(0.78f, 0.66f, 0.68f, 0.7f), "beach_smoke");
            _sparkM = SoftPuff.Mat((Calm.On ? new Color(0.9f, 1.1f, 1.8f, 0.99f) : new Color(1.7f, 2.0f, 3.6f, 0.99f)), "beach_spark", true);
            _splinterM = SoftPuff.Mat(new Color(0.66f, 0.46f, 0.32f, 0.99f), "beach_splinter", true);
            _holeM = Mats.Unlit(new Color(0.05f, 0.05f, 0.08f), "beach_hole", true);
            _ring = RockMesh.Ring(0.88f);
            int cabin = 0;
            foreach (var h in T.Hazards)
            {
                var o = new Act { H = h, Body = Node("hazard " + h.Id) };
                var r = T.RoadDist(h.A);
                var s = Vec2.Lerp(Wp[r.I], Wp[(r.I + 1) % Wp.Count], (float)Seg(h.A, Wp[r.I], Wp[(r.I + 1) % Wp.Count]).T);
                o.Off = Vec2.Distance(h.A, s) > 0.1f ? Vec2.Normalize(h.A - s) : V(1, 0);
                switch (h.Id)
                {
                    case "ice_cream": IceLook(o); break;
                    case "coaster_car": CarLook(o); break;
                    case "boxing_glove": GloveLook(o); break;
                    case "shark": SharkLook(o); break;
                    case "coffin": CoffinLook(o); break;
                    case "crabs": CrabLook(o); break;
                    case "jammed_door": DoorLook(o); break;
                    case "loose_cabin": o.K = cabin++; o.Spray = new Puffs(Root, _dustM, 12); break;
                }
                Outline(o);
                _acts.Add(o);
            }
            _cigarSmoke = new Puffs(Root, _smokeM, 16);
            _wheelSpray = new Puffs(Root, _foamM, 34);
            _wheelDust = new Puffs(Root, _dustM, 18);
            _splinters = new Puffs(Root, _splinterM, 22, true);
            _rivets = new Puffs(Root, SoftPuff.Mat(new Color(7f, 3.4f, 1.0f, 0.99f), "beach_rivet", true), 34, true);
            _rust = new Puffs(Root, SoftPuff.Mat(new Color(0.62f, 0.34f, 0.2f, 0.9f), "beach_rust"), 12);
            _hubL = Lit(Vector3.zero, new Color(1f, 0.6f, 0.25f), 60, 0);
            // boards nobody nailed back down, all along the wheel's side of the pier
            for (int k = 0; k < 34; k++)
            {
                double s = SPier + 14 + 3.3 * k;
                var at = LineAt(s, -7.6 + 1.0 * Hh(k, 148));
                if (s > Sm(BeachTrack.PierEnd, 0.2))
                    break;
                var n = Node("loose board");
                var m = new PaintMesh();
                m.At(Matrix4x4.identity);
                m.Box(Vector3.zero, new Vector3(1.9f + 0.7f * Hh(k, 149), 0.05f, 0.29f), Color.Lerp(C3(0.5, 0.42, 0.36), C3(0.68, 0.6, 0.52), Hh(k, 150)), true);
                m.Commit(n, "board", false);
                _loose.Add((n, at, Along(LineWay(s, 0)) * Quaternion.Euler(0, 10f * (Hh(k, 151) - 0.5f), 0)));
            }
            Signs_();
            _fab.Commit(Root, "hazard things");
        }

        /// <summary>Its reach on the road: a ring, a frame, or the strip it will come down, with arrows the way it comes.</summary>
        void Outline(Act o)
        {
            var h = o.H;
            if (h.R > 0.0 && h.Id != "crabs")
            {
                o.Mark = RockMesh.Put(Root, "warning", _ring, _warnM, false)!.GetComponent<Renderer>();
                o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                return;
            }
            var m = new RockMesh();
            var d = Vec2.Distance(h.A, h.B) < 0.01f ? h.Dir : Vec2.Normalize(h.B - h.A);
            double hl = h.R > 0.0 ? 0.0 : h.HalfL;
            Vec2 a = h.A - d * (float)hl, b = h.B + d * (float)hl;
            float half = (float)(h.R > 0.0 ? h.R : h.HalfW), len = Vec2.Distance(a, b);
            var n = new Vec2(-d.Y, d.X);
            int parts = Math.Max(1, (int)(len / 1.5f));
            bool runs = Vec2.Distance(h.A, h.B) > 0.01f;
            void Strip(Vec2 p, Vec2 q, float w)
            {
                if (RoadDist((p + q) * 0.5f) > W * 0.5 + 3.4 && h.Shortcut < 0)
                    return;
                var e = Vec2.Normalize(q - p);
                var r = new Vec2(-e.Y, e.X) * (w * 0.5f);
                m.Quad(L(p - r, 0.105), L(q - r, 0.105), L(q + r, 0.105), L(p + r, 0.105), Vector3.up);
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
            o.Mark = m.Commit(Root, "warning", _warnM, false)?.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ making them

        void IceLook(Act o)
        {
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            Color[] cs = { C3(1.0, 0.93, 0.8), C3(1.0, 0.6, 0.68), C3(0.62, 0.38, 0.26), C3(0.62, 0.9, 0.7) };
            // twelve scoops' worth, run together to its edge; cones stuck in it
            for (int k = 0; k < 30; k++)
            {
                float a = k * 2.4f, r = Mathf.Sqrt((k + 0.5f) / 30f) * 1.55f, w = 0.62f - 0.16f * r / 1.9f + 0.12f * Hh(k, 1);
                m.Ball(new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r), new Vector3(w, 0.07f + 0.05f * Hh(k, 2), w), cs[(k * 7 + k / 5) % 4], 11, 5);
            }
            for (int k = 0; k < 12; k++)
            {
                float a = k * 2.1f + 0.6f, r = 0.5f + 1.0f * Hh(k, 3);
                var p = new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r);
                m.Ball(p + Vector3.up * 0.05f, Vector3.one * 0.13f, cs[k % 4], 8, 6);
                m.Bar(p + Vector3.up * 0.08f, p + new Vector3(0.12f * (Hh(k, 4) - 0.5f), 0.36f, 0.12f * (Hh(k, 5) - 0.5f)), 0.1f, 0.012f, C3(0.86, 0.6, 0.3), 7);
            }
            o.Bits.Add(m.Commit(o.Body, "ice creams", false)!.transform);
            o.Drops = new Puffs(Root, SoftPuff.Mat(new Color(1f, 0.86f, 0.82f, 0.95f), "beach_cream", true), 14, true);
        }

        void CarLook(Act o)
        {
            CarMesh(Coral).Commit(o.Body, "runaway car");
            var glow = new PaintMesh();
            glow.At(Matrix4x4.identity);
            glow.Ball(new Vector3(0, 0.82f, 2.06f), new Vector3(0.21f, 0.21f, 0.09f), C3(1.0, 0.86, 0.5), 12, 7);
            glow.Commit(o.Body, "lamp", false, PaintMesh.Glowing("beach_headlamp", 4f));
            // (somebody's been on it since four o'clock)
            var s = Rig("sleeper", 2, Who.Drinker, true, o.Body);
            _souls.Remove(s);
            s.Body.localPosition = new Vector3(0.35f, 0.3f, -1.05f);
            s.Head!.localRotation = Quaternion.Euler(30, 0, 22);
            Turn(s.ArmL, -26f);
            Turn(s.ArmR, -40f);
            // two hatches in the boards, their doors, a lamp by each
            var h = o.H;
            var d = Vec2.Normalize(h.B - h.A);
            foreach (float e in new[] { -1f, 1f })
            {
                Vec2 c = e < 0 ? h.A - d * 1.9f : h.B + d * 1.9f;
                var n = Node("hatch");
                n.localPosition = L(c, 0.075);
                Vec2 ahead = c + d * 2f, back = c - d * 2f;
                n.localRotation = Quaternion.LookRotation(L(ahead) - L(back), Vector3.up);
                var hole = new RockMesh();
                hole.Quad(new Vector3(-1.15f, 0, -3.2f), new Vector3(1.15f, 0, -3.2f), new Vector3(1.15f, 0, 3.2f), new Vector3(-1.15f, 0, 3.2f), Vector3.up);
                var hh = hole.Commit(n, "hole", _holeM, false)!.transform;
                o.Bits.Add(hh);
                foreach (float s2 in new[] { -1f, 1f })
                {
                    var door = Node("door", n);
                    door.localPosition = new Vector3(s2 * 1.18f, 0.02f, 0);
                    var dm = new PaintMesh();
                    dm.At(Matrix4x4.identity);
                    for (int k = 0; k < 8; k++)
                        dm.Box(new Vector3(-s2 * 0.58f, 0.012f, -2.8f + 0.8f * k), new Vector3(1.14f, 0.05f, 0.76f), k % 2 == 0 ? C3(0.95, 0.66, 0.12) : C3(0.16, 0.12, 0.12), true);
                    dm.Commit(door, "door", false);
                    o.Bits.Add(door);
                }
            }
            o.Spray = new Puffs(Root, _dustM, 12);
            o.L = Lit(Vector3.zero, new Color(1f, 0.8f, 0.45f), 12, 0);
        }

        // ---- the glove

        void GloveLook(Act o)
        {
            var h = o.H;
            // he stands against the mirrors, a painted man on a board, his mouth a pair of doors
            var w = Node("glove clown");
            w.localPosition = U(GloveWall + h.Dir * 0.35f, 0);
            w.localRotation = Along(h.Dir);
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            Color face = C3(0.95, 0.86, 0.76);
            m.Box(new Vector3(0, 3.5f, -0.3f), new Vector3(5.0f, 7.0f, 0.2f), Teal);
            for (int k = 0; k < 18; k++)
            {
                float a = k * Mathf.PI / 9f;
                m.Quad(new Vector3(0, 3.4f, -0.18f), new Vector3(Mathf.Cos(a) * 3.0f, Mathf.Clamp(3.4f + Mathf.Sin(a) * 4.0f, 0.1f, 6.9f), -0.18f), new Vector3(Mathf.Cos(a + 0.17f) * 3.0f, Mathf.Clamp(3.4f + Mathf.Sin(a + 0.17f) * 4.0f, 0.1f, 6.9f), -0.18f), new Vector3(0, 3.4f, -0.18f), Vector3.forward, C3(0.95, 0.68, 0.22));
            }
            m.Ball(new Vector3(0, 3.6f, -0.1f), new Vector3(2.15f, 2.6f, 0.45f), face, 24, 14);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Ball(new Vector3(x * 1.35f, 3.3f, 0.26f), new Vector3(0.5f, 0.45f, 0.14f), C3(0.9, 0.36, 0.3), 14, 7);
                for (int k = 0; k < 6; k++)
                    m.Ball(new Vector3(x * (2.0f + 0.35f * Hh(k, 61)), 3.6f + 0.42f * k, -0.05f), Vector3.one * (0.42f + 0.14f * Hh(k, 62)), k % 2 == 0 ? Coral : C3(0.95, 0.5, 0.12), 8, 6);
                m.Ball(new Vector3(x * 0.8f, 4.75f, 0.27f), new Vector3(0.44f, 0.52f, 0.14f), WhiteP, 14, 8);
                m.Box(new Vector3(x * 0.8f, 5.5f, 0.3f), new Vector3(0.95f, 0.14f, 0.08f), Navy);
            }
            m.Bar(new Vector3(0, 6.1f, 0), new Vector3(0, 6.25f, 0), 1.2f, 1.2f, Navy, 18, true);
            m.Bar(new Vector3(0, 6.2f, 0), new Vector3(0, 7.2f, 0), 0.72f, 0.66f, Navy, 16, true);
            m.Commit(w, "clown board");
            var dark = new RockMesh();
            const int N = 26;
            for (int k = 0; k < N; k++)
            {
                Vector3 R(int i) { float a = i * Mathf.PI * 2f / N; return new Vector3(Mathf.Cos(a) * 1.55f, 1.62f + Mathf.Sin(a) * 1.5f, 0.41f); }
                dark.Tri(new Vector3(0, 1.62f, 0.41f), R(k), R(k + 1), Vector3.forward);
            }
            dark.Commit(w, "mouth", _holeM, false);
            var lips = new PaintMesh();
            lips.At(Matrix4x4.identity);
            for (int k = 0; k < N; k++)
            {
                Vector3 R(int i) { float a = i * Mathf.PI * 2f / N; return new Vector3(Mathf.Cos(a) * 1.6f, 1.62f + Mathf.Sin(a) * 1.55f, 0.44f); }
                lips.Bar(R(k), R(k + 1), 0.17f, C3(0.82, 0.12, 0.13), 7);
            }
            lips.Commit(w, "lips");
            // jaw doors: they slide up and down out of the way
            foreach (float s in new[] { 1f, -1f })
            {
                var j = Node("jaw", w);
                var jm = new PaintMesh();
                jm.At(Matrix4x4.identity);
                for (int k = 0; k < N / 2; k++)
                {
                    float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N;
                    jm.Quad(new Vector3(0, 1.62f, 0.43f), new Vector3(Mathf.Cos(a) * 1.52f, 1.62f + s * Mathf.Sin(a) * 1.46f, 0.43f), new Vector3(Mathf.Cos(b) * 1.52f, 1.62f + s * Mathf.Sin(b) * 1.46f, 0.43f), new Vector3(0, 1.62f, 0.43f), Vector3.forward, C3(0.5, 0.07, 0.1));
                }
                for (int k = 0; k < 7; k++)
                    jm.Box(new Vector3(-1.05f + 0.35f * k, 1.62f + s * 0.19f, 0.46f), new Vector3(0.31f, 0.36f, 0.06f), k == 2 && s > 0 ? C3(1.0, 0.75, 0.2) : WhiteP);
                jm.Commit(j, "jaw");
                o.Bits.Add(j);
            }
            var eye = new PaintMesh();
            eye.At(Matrix4x4.identity);
            eye.Ball(new Vector3(-0.8f, 4.72f, 0.42f), new Vector3(0.24f, 0.28f, 0.1f), C3(1.0, 0.25, 0.1), 12, 7);
            _gloveEye = eye.Commit(w, "eye", false, PaintMesh.Glowing("beach_glove_eye", 0.2f))!.GetComponent<Renderer>();
            var dead = new PaintMesh();
            dead.At(Matrix4x4.identity);
            dead.Ball(new Vector3(0.8f, 4.72f, 0.42f), new Vector3(0.24f, 0.28f, 0.1f), C3(0.12, 0.1, 0.12), 12, 7);
            dead.Commit(w, "dead eye", false);
            // the glove (its fist along +z; its middle and size are Core's box: 2.6 wide, its front 3.6 m past its middle)
            var g = new PaintMesh();
            g.At(Matrix4x4.identity);
            Color red = C3(0.84, 0.1, 0.1), lit = C3(0.95, 0.22, 0.18);
            float[] zs = { 0.55f, 0.75f, 1.2f, 1.9f, 2.6f, 3.15f, 3.48f, 3.6f }, ws = { 0.62f, 0.78f, 1.0f, 1.24f, 1.3f, 1.16f, 0.72f, 0.1f }, hs = { 0.6f, 0.75f, 0.95f, 1.18f, 1.25f, 1.1f, 0.7f, 0.1f };
            g.Skin(20, zs.Length, (i, j) => { float a = i * Mathf.PI / 10f; return new Vector3(Mathf.Cos(a) * ws[j], 1.35f + Mathf.Sin(a) * hs[j] + (j == 4 ? 0.04f : 0f), zs[j]); }, (i, j) => i > 3 && i < 7 && j > 2 ? lit : red, j => new Vector3(0, 1.35f, zs[j]));
            g.Skin(12, 5, (i, j) => { float a = i * Mathf.PI / 6f, z = 1.2f + 0.42f * j, r = new[] { 0.3f, 0.42f, 0.44f, 0.36f, 0.06f }[j]; return new Vector3(1.0f + 0.16f * Mathf.Sin(j) + Mathf.Cos(a) * r * 0.7f, 1.75f + Mathf.Sin(a) * r, z); }, (i, j) => red, j => new Vector3(1.05f, 1.75f, 1.2f + 0.42f * j));
            g.Bar(new Vector3(0, 1.35f, 0.1f), new Vector3(0, 1.35f, 0.62f), 0.66f, 0.7f, WhiteP, 18, true);
            for (int k = 0; k < 4; k++)
                g.Bar(new Vector3(-0.3f, 2.38f + 0.06f * k, 1.3f + 0.3f * k), new Vector3(0.3f, 2.38f + 0.06f * k, 1.45f + 0.3f * k), 0.05f, WhiteP, 5);
            g.Commit(o.Body, "glove");
            // its spring, 1 m long at scale 1, from the glove's cuff back
            var sp = new PaintMesh();
            sp.At(Matrix4x4.identity);
            const int M = 90;
            for (int k = 0; k < M; k++)
            {
                Vector3 S(int i) { float a = i * Mathf.PI * 2f / 11f; return new Vector3(Mathf.Cos(a) * 0.52f, 1.35f + Mathf.Sin(a) * 0.52f, -(float)i / M); }
                sp.Bar(S(k), S(k + 1), 0.075f, C3(0.72, 0.72, 0.76), 5);
            }
            var spring = sp.Commit(o.Body, "spring")!.transform;
            spring.localPosition = new Vector3(0, 0, 0.12f);
            o.Bits.Add(spring);
        }

        Renderer? _gloveEye;

        // ---- the shark

        /// <summary>Seven metres of it, nose along +z, its middle at the origin: slate back, cream belly, scars, a mouth that opens.</summary>
        void SharkLook(Act o)
        {
            Color back = C3(0.27, 0.35, 0.46), side = C3(0.38, 0.47, 0.57), belly = C3(0.93, 0.87, 0.8), gum = C3(0.8, 0.24, 0.3), throat = C3(0.36, 0.05, 0.1), tooth = C3(0.98, 0.96, 0.88), scar = C3(0.72, 0.6, 0.62);
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            // the body from its gills to its tail
            float[] zs = { 1.35f, 0.8f, 0.1f, -0.8f, -1.7f, -2.5f, -3.1f }, rx = { 1.02f, 1.14f, 1.16f, 0.98f, 0.66f, 0.34f, 0.17f }, ry = { 1.1f, 1.24f, 1.22f, 1.0f, 0.68f, 0.36f, 0.2f }, cy = { 0f, 0.02f, 0.02f, 0.04f, 0.08f, 0.13f, 0.17f };
            const int N = 22;
            Color Hide(int i, float z)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / N, up = Mathf.Sin(a) + 0.1f * Mathf.Sin(z * 5f + i * 1.3f);
                return up > 0.5f ? back : up > -0.22f ? side : belly;
            }
            m.Skin(N, zs.Length, (i, j) => { float a = i * Mathf.PI * 2f / N; return new Vector3(Mathf.Cos(a) * rx[j], cy[j] + Mathf.Sin(a) * ry[j], zs[j]); }, (i, j) => Hide(i, zs[j]), j => new Vector3(0, cy[j], zs[j]));
            foreach (float x in new[] { -1f, 1f })
            {
                for (int k = 0; k < 5; k++)   // gills
                    m.Bar(new Vector3(x * (1.05f + 0.02f * k), 0.5f, 1.1f - 0.2f * k), new Vector3(x * (0.96f + 0.03f * k), -0.42f, 1.18f - 0.2f * k), 0.035f, C3(0.16, 0.2, 0.28), 5);
                // the big side fins
                Vector3 r0 = new Vector3(x * 0.95f, -0.35f, 0.75f), r1 = new Vector3(x * 0.95f, -0.3f, -0.45f), tip = new Vector3(x * 2.7f, -0.95f, -0.75f);
                foreach (float s in new[] { 0.09f, -0.09f })
                    m.Quad(r0 + Vector3.up * s, r1 + Vector3.up * s, tip, tip, Vector3.up * Mathf.Sign(s), s > 0 ? back : belly);
                m.Quad(new Vector3(x * 0.5f, -0.4f, -1.8f), new Vector3(x * 0.4f, -0.36f, -2.3f), new Vector3(x * 1.15f, -0.7f, -2.5f), new Vector3(x * 1.15f, -0.7f, -2.5f), Vector3.up, back);
            }
            // the back fin, a bite out of it; the tail
            void Fin(PaintMesh q, Vector3[] p, float thick, Color c)
            {
                for (int k = 1; k + 1 < p.Length; k++)
                    foreach (float s in new[] { -1f, 1f })
                        q.Quad(p[0] + Vector3.right * (s * thick), p[k] + Vector3.right * (s * thick * (k == 1 ? 1f : 0.3f)), p[k + 1] + Vector3.right * (s * thick * 0.3f), p[k + 1] + Vector3.right * (s * thick * 0.3f), Vector3.right * s, c);
            }
            Vector3[] fin = { new Vector3(0, 1.1f, -0.2f), new Vector3(0, 1.12f, 0.75f), new Vector3(0, 1.75f, 0.32f), new Vector3(0, 2.55f, -0.5f), new Vector3(0, 2.1f, -0.52f), new Vector3(0, 1.95f, -0.32f), new Vector3(0, 1.6f, -0.42f), new Vector3(0, 1.05f, -0.75f) };
            Fin(m, fin, 0.11f, back);
            Fin(m, new[] { new Vector3(0, 0.2f, -2.9f), new Vector3(0, 0.36f, -2.8f), new Vector3(0, 1.75f, -3.95f), new Vector3(0, 1.45f, -3.75f), new Vector3(0, 0.3f, -3.3f), new Vector3(0, -0.75f, -3.7f), new Vector3(0, 0.0f, -2.9f) }, 0.09f, back);
            foreach (var (a, b) in new[] { (new Vector3(-0.62f, 1.0f, 0.4f), new Vector3(-0.98f, 0.4f, -0.5f)), (new Vector3(-0.5f, 1.04f, 0.1f), new Vector3(-0.86f, 0.5f, -0.8f)), (new Vector3(0.7f, 0.9f, -0.6f), new Vector3(0.82f, 0.3f, -1.1f)) })
                m.Bar(a * 1.02f, b * 1.04f, 0.045f, scar, 5);
            // somebody's harpoon, still in, with a bit of rope
            m.Bar(new Vector3(0.55f, 0.95f, -0.5f), new Vector3(1.15f, 2.3f, -1.1f), 0.045f, C3(0.6, 0.45, 0.3), 6);
            m.Bar(new Vector3(1.15f, 2.3f, -1.1f), new Vector3(1.5f, 1.5f, -1.6f), 0.025f, C3(0.86, 0.76, 0.5), 4);
            m.Commit(o.Body, "shark");
            // the head in two halves, each hung at the corner of the mouth
            PaintMesh Jaw(bool upper)
            {
                var q = new PaintMesh();
                q.At(Matrix4x4.identity);
                float[] z = { 0f, 0.55f, 1.1f, 1.6f, 1.98f, 2.16f }, w = upper ? new[] { 1.03f, 1.02f, 0.9f, 0.68f, 0.38f, 0.06f } : new[] { 1.0f, 0.94f, 0.8f, 0.58f, 0.3f, 0.06f }, t = upper ? new[] { 1.12f, 1.02f, 0.84f, 0.6f, 0.36f, 0.12f } : new[] { 0.98f, 0.72f, 0.52f, 0.36f, 0.22f, 0.08f };
                int n = 15;
                float s = upper ? 1f : -1f;
                q.Skin(n, z.Length, (i, j) => { float a = Mathf.PI * i / (n - 1); return new Vector3(Mathf.Cos(a) * w[j], s * Mathf.Sin(a) * t[j], z[j]); },
                    (i, j) => upper ? (i > 3 && i < 10 ? back : i > 1 && i < 12 ? side : belly) : (i > 1 && i < 12 ? belly : side), j => new Vector3(0, 0, z[j]), false);
                // inside: gums along the edge, the roof of it dark red
                for (int j = 0; j + 1 < z.Length; j++)
                {
                    foreach (float x in new[] { -1f, 1f })
                        q.Quad(new Vector3(x * w[j], 0, z[j]), new Vector3(x * w[j + 1], 0, z[j + 1]), new Vector3(x * w[j + 1] * 0.72f, s * 0.05f, z[j + 1]), new Vector3(x * w[j] * 0.72f, s * 0.05f, z[j]), Vector3.down * s, gum);
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 R(int a, int b) { float u = (a / 6f * 2f - 1f) * 0.74f; return new Vector3(u * w[b], s * (0.05f + 0.34f * t[b] * (1f - u * u)), z[b]); }
                        q.Quad(R(i, j), R(i + 1, j), R(i + 1, j + 1), R(i, j + 1), Vector3.down * s, throat);
                    }
                }
                // teeth: two rows, no two alike
                for (int row = 0; row < 2; row++)
                    for (int k = 0; k < 13; k++)
                    {
                        float a = k / 12f, zz = Mathf.Lerp(0.25f, 2.02f, Mathf.Sin(a * Mathf.PI)), x = Mathf.Cos(a * Mathf.PI);
                        int j = 0;
                        while (j + 2 < z.Length && z[j + 1] < zz) j++;
                        float ww = Mathf.Lerp(w[j], w[j + 1], (zz - z[j]) / (z[j + 1] - z[j])) * (row == 0 ? 0.93f : 0.8f), l = (upper ? 0.42f : 0.34f) * (0.75f + 0.5f * Hh(k, row + (upper ? 71 : 73))) * (row == 0 ? 1f : 0.7f);
                        if (Hh(k, 75 + row) < 0.08f)
                            continue;
                        var p = new Vector3(Mathf.Sign(x) * Mathf.Min(ww, Mathf.Abs(x) * 1.25f), 0, zz - (row == 0 ? 0f : 0.12f));
                        q.Bar(p, p + new Vector3(0, -s * l, 0.05f), 0.115f, 0.008f, k == 4 && upper && row == 0 ? C3(1.0, 0.75, 0.2) : tooth, 5);
                    }
                if (upper)
                {
                    foreach (float x in new[] { -1f, 1f })
                    {
                        q.Ball(new Vector3(x * 0.86f, 0.5f, 1.02f), new Vector3(0.11f, 0.15f, 0.15f), C3(0.03, 0.03, 0.05), 10, 7);
                        q.Ball(new Vector3(x * 0.95f, 0.55f, 1.08f), Vector3.one * 0.035f, Color.white, 5, 4);
                        q.Bar(new Vector3(x * 0.84f, 0.74f, 0.82f), new Vector3(x * 0.84f, 0.62f, 1.24f), 0.07f, back, 5);   // (a brow: he means it)
                        q.Ball(new Vector3(x * 0.22f, 0.24f, 2.0f), new Vector3(0.06f, 0.035f, 0.05f), C3(0.1, 0.12, 0.18), 6, 4);
                    }
                }
                else
                    q.Ball(new Vector3(0, -0.1f, 0.85f), new Vector3(0.42f, 0.14f, 0.75f), C3(0.86, 0.4, 0.42), 12, 7);
                return q;
            }
            foreach (bool up in new[] { true, false })
            {
                var j = Node("jaw", o.Body);
                j.localPosition = new Vector3(0, up ? 0.06f : -0.06f, 1.3f);
                Jaw(up).Commit(j, "jaw");
                o.Bits.Add(j);
            }
            // the fin on its own, following the karts along the pier
            _fin = Node("fin");
            var f = new PaintMesh();
            f.At(Matrix4x4.TRS(new Vector3(0, -1.35f, 0), Quaternion.identity, Vector3.one));
            Fin(f, fin, 0.11f, back);
            f.Commit(_fin, "fin");
            var ft = new PaintMesh();
            ft.At(Matrix4x4.TRS(new Vector3(0, -1.05f, 0), Quaternion.identity, Vector3.one));
            Fin(ft, new[] { new Vector3(0, 0.36f, -2.8f), new Vector3(0, 0.36f, -2.7f), new Vector3(0, 1.75f, -3.9f), new Vector3(0, 0.36f, -3.3f) }, 0.07f, back);
            ft.Commit(_fin, "tail tip");
            _wake = new Puffs(Root, SoftPuff.Mat(new Color(1f, 0.92f, 0.86f, 0.6f), "beach_wake"), 12);
            // seven patches where it has been before: new wood on old
            foreach (var s in o.H.Spots!)
            {
                var d = Going(LapNear(s), 2.0);
                var n = Node("patch");
                n.localPosition = L(s, 0.06);
                n.localRotation = Along(d);
                var pm = new PaintMesh();
                pm.At(Matrix4x4.identity);
                for (int k = 0; k < 7; k++)
                    pm.Box(new Vector3(0.14f * (Hh(k, 81) - 0.5f), 0.0f, -1.5f + 0.5f * k), new Vector3(3.6f + 0.5f * (Hh(k, 82) - 0.5f), 0.05f, 0.44f), Color.Lerp(C3(0.66, 0.55, 0.44), C3(0.56, 0.47, 0.39), Hh(k, 83)));
                foreach (float x in new[] { -1f, 1f })
                    pm.Box(new Vector3(x, 0.03f, 0), new Vector3(0.26f, 0.05f, 3.5f), C3(0.6, 0.5, 0.4));
                pm.Commit(n, "patch", false);
                _patches.Add(n);
            }
            // the hole itself, with its boards standing up round it
            _hole = Node("hole");
            var hm = new RockMesh();
            const int H = 18;
            for (int k = 0; k < H; k++)
            {
                Vector3 R(int i) { i %= H; float a = i * Mathf.PI * 2f / H, r = 1.75f + 0.32f * Hh(i, 84); return new Vector3(Mathf.Cos(a) * r, 0.03f, Mathf.Sin(a) * r); }
                hm.Tri(new Vector3(0, 0.03f, 0), R(k), R(k + 1), Vector3.up);
            }
            hm.Commit(_hole, "hole", _holeM, false);
            for (int k = 0; k < 14; k++)
            {
                float a = k * Mathf.PI / 7f + 0.1f;
                var n = Node("board", _hole);
                n.localPosition = new Vector3(Mathf.Cos(a) * 1.9f, 0.05f, Mathf.Sin(a) * 1.9f);
                n.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
                var bm = new PaintMesh();
                bm.At(Matrix4x4.identity);
                float l = 1.0f + 0.8f * Hh(k, 85);
                bm.Box(new Vector3(0, 0, -l * 0.5f), new Vector3(0.42f, 0.07f, l), C3(0.52, 0.43, 0.36), true);
                bm.Quad(new Vector3(-0.21f, 0.035f, -l), new Vector3(0.21f, 0.035f, -l), new Vector3(0.05f, 0.03f, -l - 0.45f), new Vector3(0.05f, 0.03f, -l - 0.45f), Vector3.up, C3(0.72, 0.6, 0.46));
                bm.Quad(new Vector3(-0.21f, -0.035f, -l), new Vector3(0.21f, -0.035f, -l), new Vector3(0.05f, -0.03f, -l - 0.45f), new Vector3(0.05f, -0.03f, -l - 0.45f), Vector3.down, C3(0.72, 0.6, 0.46));
                bm.Commit(n, "board", false);
                _flaps.Add(n);
            }
            o.Spray = new Puffs(Root, _foamM, 26);
            o.Drops = new Puffs(Root, _dropM, 26, true);
        }

        Transform _fin = null!, _hole = null!;
        Puffs? _wake;
        readonly List<Transform> _patches = new List<Transform>(), _flaps = new List<Transform>();

        // ---- the coffin

        void CoffinLook(Act o)
        {
            var d = Going(LapNear(o.H.A), 2.0);
            o.Body.localPosition = L(o.H.A, 0.06);
            o.Body.localRotation = Along(-d);   // (he sits up facing whoever's coming)
            var uv = PaintMesh.Glowing("beach_uv", 0.7f);
            var tired = PaintMesh.Glowing("beach_uv_tired", 0.3f);   // (fluorescent paint from 1958: what's left of its shine)
            // set flat in the floor: a coffin's outline, and black in it
            Vector2[] rim = { new Vector2(-0.45f, 1.85f), new Vector2(0.45f, 1.85f), new Vector2(0.95f, 0.75f), new Vector2(0.5f, -1.85f), new Vector2(-0.5f, -1.85f), new Vector2(-0.95f, 0.75f) };
            var hole = new RockMesh();
            var line = new PaintMesh();
            line.At(Matrix4x4.identity);
            var lid = new PaintMesh();
            lid.At(Matrix4x4.TRS(new Vector3(-0.95f, 0, 0), Quaternion.identity, Vector3.one).inverse);
            for (int k = 0; k < 6; k++)
            {
                Vector3 a = new Vector3(rim[k].x, 0.015f, rim[k].y), b = new Vector3(rim[(k + 1) % 6].x, 0.015f, rim[(k + 1) % 6].y);
                hole.Tri(new Vector3(0, 0.015f, 0), a, b, Vector3.up);
                line.Bar(a, b, 0.07f, C3(0.3, 1.0, 0.35), 5);
                foreach (float s in new[] { 1f, -1f })
                    lid.Quad(new Vector3(0, 0.05f, 0), a + Vector3.up * 0.035f, b + Vector3.up * 0.035f, new Vector3(0, 0.05f, 0), Vector3.up * s, C3(0.34, 0.16, 0.42));
            }
            lid.Box(new Vector3(0, 0.07f, 0.3f), new Vector3(0.13f, 0.03f, 1.9f), C3(1.0, 0.5, 0.1), true);
            lid.Box(new Vector3(0, 0.07f, 0.75f), new Vector3(0.85f, 0.03f, 0.13f), C3(1.0, 0.5, 0.1), true);
            hole.Commit(o.Body, "grave", _holeM, false);
            line.Commit(o.Body, "rim", false, uv);
            var hinge = Node("lid", o.Body);
            hinge.localPosition = new Vector3(-0.95f, 0, 0);
            lid.Commit(hinge, "lid", false, uv);
            o.Bits.Add(hinge);
            // the ghoul: plywood, two layers of it, hinged at the hip; he's been doing this since 1958 and it shows
            var g = Node("ghoul", o.Body);
            g.localPosition = new Vector3(0, 0.02f, -0.75f);
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            Color skin = C3(0.42, 0.66, 0.34), rot = C3(0.2, 0.32, 0.16), rag = C3(0.26, 0.17, 0.34), black = C3(0.03, 0.02, 0.05), bone = C3(0.74, 0.8, 0.6), gum = C3(0.55, 0.14, 0.24), ply = C3(0.4, 0.28, 0.18);
            // a dinner jacket in rags over an open chest
            m.Box(new Vector3(0, 0.78f, -0.02f), new Vector3(0.94f, 1.3f, 0.07f), black, true);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(new Vector3(s * 0.42f, 0.82f, 0.03f), new Vector3(0.22f, 1.24f, 0.05f), rag, true);
                m.Quad(new Vector3(s * 0.32f, 1.4f, 0.07f), new Vector3(s * 0.52f, 1.36f, 0.07f), new Vector3(s * 0.12f, 0.92f, 0.07f), new Vector3(s * 0.32f, 1.4f, 0.07f), Vector3.forward, rag * 1.5f);
                for (int k = 0; k < 3; k++)   // (the hem's gone)
                    m.Quad(new Vector3(s * (0.34f + 0.07f * k), 0.22f, 0.05f), new Vector3(s * (0.41f + 0.07f * k), 0.22f, 0.05f), new Vector3(s * (0.37f + 0.07f * k), 0.02f - 0.1f * Hh(k, 92), 0.05f), new Vector3(s * (0.34f + 0.07f * k), 0.22f, 0.05f), Vector3.forward, rag);
            }
            for (int k = 0; k < 5; k++)   // ribs, one snapped, one missing
                foreach (float s in new[] { -1f, 1f })
                {
                    if (k == 3 && s > 0f) continue;
                    float y = 0.5f + 0.165f * k, w = k == 1 && s < 0f ? 0.13f : 0.29f;
                    m.Bar(new Vector3(0, y + 0.06f, 0.09f), new Vector3(s * w * 0.6f, y + 0.05f, 0.13f), 0.032f, bone, 6);
                    m.Bar(new Vector3(s * w * 0.6f, y + 0.05f, 0.13f), new Vector3(s * w, y - 0.06f, 0.08f), 0.032f, 0.022f, bone * 0.85f, 6);
                }
            for (int k = 0; k < 8; k++)
                m.Box(new Vector3(0, 0.36f + 0.125f * k, 0.07f), new Vector3(0.1f, 0.085f, 0.08f), bone * 0.8f, true);
            m.Ball(new Vector3(0.13f, 0.98f, 0.06f), new Vector3(0.1f, 0.12f, 0.05f), gum, 9, 6);
            // the face: hollow cheeks, bags, lids half down, a jaw that hangs further one side; plywood where the paint has gone
            m.Ball(new Vector3(0, 1.8f, 0.02f), new Vector3(0.36f, 0.42f, 0.16f), skin, 18, 11, (i, j) => (i * 5 + j * 3) % 13 == 0 ? rot : skin);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Ball(new Vector3(s * 0.23f, 1.62f, 0.13f), new Vector3(0.09f, 0.14f, 0.05f), rot, 9, 6);
                m.Ball(new Vector3(s * 0.23f, 1.75f, 0.14f), new Vector3(0.1f, 0.05f, 0.05f), skin * 1.15f, 9, 6);
                m.Ball(new Vector3(s * 0.15f, 1.86f, 0.15f), new Vector3(0.105f, 0.125f, 0.05f), black, 12, 7);
                m.Ball(new Vector3(s * 0.15f, 1.84f, 0.185f), new Vector3(0.06f, 0.06f, 0.03f), C3(0.95, 0.86, 0.5), 9, 6);
                m.Ball(new Vector3(s * 0.145f, 1.825f, 0.21f), new Vector3(0.022f, 0.026f, 0.012f), black, 6, 4);
                m.Ball(new Vector3(s * 0.15f, 1.905f, 0.185f), new Vector3(0.1f, 0.055f, 0.045f), rot * 1.3f, 10, 5);
                m.Bar(new Vector3(s * 0.07f, 1.72f, 0.175f), new Vector3(s * 0.23f, 1.735f, 0.16f), 0.016f, rot, 5);
                // sleeves to the elbow, then nothing but bone; hands hung out over the road from the wrist
                m.Bar(new Vector3(s * 0.45f, 1.32f, 0.02f), new Vector3(s * 0.78f, 1.12f, 0.16f), 0.1f, 0.13f, rag, 8);
                foreach (float x in new[] { -0.03f, 0.03f })
                    m.Bar(new Vector3(s * 0.78f + x, 1.12f, 0.16f), new Vector3(s * 0.8f + x, 1.62f, 0.42f), 0.026f, bone, 5);
                m.Ball(new Vector3(s * 0.8f, 1.66f, 0.46f), new Vector3(0.09f, 0.06f, 0.08f), bone * 0.9f, 8, 5);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 f0 = new Vector3(s * (0.72f + 0.055f * k), 1.68f, 0.5f), f1 = f0 + new Vector3(s * 0.015f * (k - 1), 0.06f, 0.13f);
                    m.Bar(f0, f1, 0.02f, bone, 4);
                    m.Bar(f1, f1 + new Vector3(0, -0.16f, 0.07f), 0.018f, 0.008f, bone, 4);
                }
            }
            m.Quad(new Vector3(-0.035f, 1.68f, 0.185f), new Vector3(0.035f, 1.68f, 0.185f), new Vector3(0, 1.77f, 0.2f), new Vector3(-0.035f, 1.68f, 0.185f), Vector3.forward, black);
            m.Ball(new Vector3(0.015f, 1.53f, 0.14f), new Vector3(0.15f, 0.11f, 0.05f), black, 12, 7);
            for (int k = 0; k < 5; k++)
                if (k != 1)
                    m.Box(new Vector3(-0.09f + 0.048f * k, 1.6f, 0.175f), new Vector3(0.035f, 0.055f, 0.02f), bone, true);
            m.At(Matrix4x4.TRS(new Vector3(0.02f, 1.43f, 0.08f), Quaternion.Euler(10f, 0, -9f), Vector3.one));
            m.Box(Vector3.zero, new Vector3(0.3f, 0.1f, 0.14f), skin * 0.9f, true);
            foreach (float x in new[] { -0.08f, 0.0f, 0.09f })
                m.Box(new Vector3(x, 0.07f, 0.05f), new Vector3(0.035f, 0.05f, 0.02f), bone * 0.9f, true);
            m.At(Matrix4x4.identity);
            m.Ball(new Vector3(-0.2f, 2.03f, 0.1f), new Vector3(0.1f, 0.07f, 0.05f), ply, 8, 5);
            m.Ball(new Vector3(0.27f, 1.95f, 0.06f), new Vector3(0.05f, 0.09f, 0.05f), ply, 7, 5);
            for (int k = 0; k < 7; k++)   // what hair he has, combed over
                m.Bar(new Vector3(-0.3f, 2.02f + 0.02f * k, 0.03f), new Vector3(0.18f + 0.04f * k, 2.2f + 0.02f * Hh(k, 91), 0.07f), 0.014f, C3(0.62, 0.5, 0.66), 4);
            m.Box(new Vector3(0, 1.36f, 0.12f), new Vector3(0.2f, 0.08f, 0.04f), gum, true);   // (his bow tie, still on)
            m.Commit(g, "ghoul", false, tired);
            o.Bits.Add(g);
            o.L = Lit(L(o.H.A, 2.4) - Way(d) * 1.8f, new Color(0.75f, 0.95f, 0.7f), 9, 0);
        }

        // ---- the crabs

        void CrabLook(Act o)
        {
            Color shell = C3(0.9, 0.3, 0.16), pale = C3(1.0, 0.62, 0.42);
            for (int k = 0; k < 7; k++)
            {
                var n = Node("crab", o.Body);
                var m = new PaintMesh();
                m.At(Matrix4x4.identity);
                m.Ball(new Vector3(0, 0.24f, 0), new Vector3(0.44f, 0.19f, 0.32f), k == 3 ? C3(0.55, 0.3, 0.5) : shell, 14, 8, (i, j) => j > 4 ? pale : j == 1 && i % 3 == 0 ? pale : k == 3 ? C3(0.55, 0.3, 0.5) : shell);
                foreach (float x in new[] { -1f, 1f })
                {
                    m.Bar(new Vector3(x * 0.12f, 0.36f, 0.22f), new Vector3(x * 0.14f, 0.55f, 0.28f), 0.022f, shell, 5);
                    m.Ball(new Vector3(x * 0.14f, 0.58f, 0.29f), Vector3.one * 0.06f, WhiteP, 7, 5);
                    m.Ball(new Vector3(x * 0.14f, 0.585f, 0.34f), Vector3.one * 0.028f, C3(0.05, 0.04, 0.05), 5, 4);
                    // claws up
                    m.Bar(new Vector3(x * 0.34f, 0.26f, 0.2f), new Vector3(x * 0.58f, 0.44f, 0.34f), 0.06f, 0.07f, shell, 6);
                    float big = x < 0 ? 1.25f : 0.95f;
                    m.Ball(new Vector3(x * 0.62f, 0.6f, 0.4f), new Vector3(0.13f, 0.2f, 0.1f) * big, shell, 9, 6);
                    m.Bar(new Vector3(x * 0.55f, 0.72f, 0.42f), new Vector3(x * 0.52f, 0.95f, 0.44f), 0.06f, 0.01f, pale, 6);
                    m.Bar(new Vector3(x * 0.7f, 0.72f, 0.42f), new Vector3(x * 0.66f, 0.98f, 0.44f), 0.06f, 0.01f, pale, 6);
                }
                if (k == 2)   // (one has a bottle)
                {
                    m.Bar(new Vector3(0.6f, 0.86f, 0.44f), new Vector3(0.75f, 1.2f, 0.44f), 0.08f, C3(0.2, 0.55, 0.28), 8);
                    m.Bar(new Vector3(0.75f, 1.2f, 0.44f), new Vector3(0.84f, 1.4f, 0.44f), 0.035f, C3(0.2, 0.55, 0.28), 6);
                }
                if (k == 0)   // (the big one has somebody's hat)
                {
                    m.Bar(new Vector3(0, 0.42f, -0.04f), new Vector3(0, 0.45f, -0.04f), 0.3f, 0.29f, C3(0.92, 0.72, 0.42), 14, true);
                    m.Bar(new Vector3(0, 0.44f, -0.04f), new Vector3(0, 0.6f, -0.04f), 0.16f, 0.13f, C3(0.92, 0.72, 0.42), 12, true);
                }
                m.Commit(n, "crab");
                foreach (float x in new[] { -1f, 1f })
                {   // the legs, a set each side
                    var l = Node("legs", n);
                    l.localPosition = new Vector3(x * 0.32f, 0.22f, 0);
                    var lm = new PaintMesh();
                    lm.At(Matrix4x4.identity);
                    for (int q = 0; q < 3; q++)
                    {
                        float z = -0.18f + 0.16f * q;
                        lm.Bar(new Vector3(0, 0, z), new Vector3(x * 0.28f, 0.12f, z * 1.5f), 0.04f, 0.03f, shell, 5);
                        lm.Bar(new Vector3(x * 0.28f, 0.12f, z * 1.5f), new Vector3(x * 0.42f, -0.2f, z * 1.9f), 0.03f, 0.01f, pale, 5);
                    }
                    lm.Commit(l, "legs", false);
                }
                o.Bits.Add(n);
            }
            o.Spray = new Puffs(Root, _dustM, 8);
        }

        // ---- the staff door

        void DoorLook(Act o)
        {
            var h = o.H;
            bool first = !_acts.Exists(a => a.H.Id == "jammed_door");
            if (first)
            {
                var g = T.Openings.Find(q => q.Shortcut == 0)!;
                // a sliding door that comes half way, sticks, and has another go
                _staffDoor = Node("staff door");
                _staffDoor.localPosition = U((g.A + g.B) * 0.5f + V(-0.75, 0), 0);
                _staffDoor.localRotation = Along(V(-1, 0));
                var m = new PaintMesh();
                m.At(Matrix4x4.identity);
                for (int k = 0; k < 6; k++)
                    m.Box(new Vector3(-2.5f + 1.0f * k, 3.5f, 0), new Vector3(0.96f, 6.9f, 0.14f), k % 2 == 0 ? C3(0.95, 0.66, 0.12) : C3(0.16, 0.13, 0.15), true);
                m.Box(new Vector3(0, 4.4f, 0.1f), new Vector3(2.0f, 2.0f, 0.06f), C3(0.75, 0.1, 0.1), true);
                m.Box(new Vector3(0, 4.4f, 0.15f), new Vector3(1.5f, 0.4f, 0.04f), WhiteP, true);
                m.Commit(_staffDoor, "staff door");
                var lamp = new PaintMesh();
                lamp.At(U((g.A + g.B) * 0.5f + V(-1.0, 0), PassDoor + 2.6), Quaternion.identity);
                lamp.Ball(Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), C3(1.0, 0.12, 0.05), 12, 8);
                _staffLamp = lamp.Commit(Root, "staff lamp", false, PaintMesh.Glowing("beach_staff_lamp", 0.3f))!.GetComponent<Renderer>();
                _staffL = Lit(U((g.A + g.B) * 0.5f + V(-2.4, 0), PassDoor + 1.0), new Color(1f, 0.15f, 0.08f), 16, 0);
            }
            o.Drops = new Puffs(Root, _sparkM, 20, true);
            o.L = Lit(L(h.A, 2.6), new Color(0.6f, 0.7f, 1f), 12, 0);
        }

        Transform? _staffDoor;
        Renderer? _staffLamp;
        Light? _staffL;

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            StartWatching();
            BulbFrame(now);
            ClownFrame(now, t);
            GhostFrame(now);
            SandsFrame(t);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            WheelFrame(t, now);
            FinFrame(t, now);
            SignFrame(t, now);
            CrewFrame(t, now);
            MirrorFrame(now);
            _cigarSmoke!.Set(_mpb, now, true, k =>
            {
                float a = Cyc(now, 0.13f, k / 16f);
                return (_cigar + new Vector3(3.4f * a + 1.2f * Mathf.Sin(a * 7f + k), 9.5f * a, -2.5f * a), 0.5f + 2.6f * a, Mathf.Min(1f, a * 9f) * (1f - a), default);
            });
            Sounds(_t0, t);
            _t0 = t;
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u0) = h.At(t);
            float u = (float)u0;
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            double c = KaboomMotion.Into(h, t), since = KaboomMotion.Since(h, t);
            bool after = since >= 0.0 && since < 900.0;
            if (o.Mark != null)
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    if ((warn || on) && h.R > 0.0 && h.Id != "crabs")
                    {
                        o.Mark.transform.localPosition = L(p, 0.115);
                        o.Mark.transform.localRotation = Tilt(p);
                    }
                    Emit(o.Mark, WarnC * mark);
                }
            }
            switch (h.Id)
            {
                case "ice_cream":
                {
                    float f = on ? 1f : after ? 1f - (float)ManorMotion.Smooth(0.0, 1.6, since) : 0f;
                    Shown(o.Bits[0], f > 0.01f);
                    o.Bits[0].localPosition = L(p, 0.07 - 0.12 * (1f - f));
                    o.Bits[0].localRotation = Tilt(p);
                    o.Bits[0].localScale = new Vector3(1f, Mathf.Max(0.05f, f), 1f);
                    float a = on ? u * (float)h.On : 9f;
                    var g = L(p, 0.2);
                    o.Drops!.Set(_mpb!, now, a < 0.6f, k => { float w = k * 2.4f; var v = new Vector3(Mathf.Cos(w) * 3.4f, 3.2f + 2f * Hh(k, 6), Mathf.Sin(w) * 3.4f); return (g + v * a + Vector3.down * 9f * a * a, 0.09f, 1f - a / 0.6f, (v + Vector3.down * 18f * a) * 0.04f); });
                    break;
                }
                case "coaster_car": CarFrame(o, t, now, warn, on); break;
                case "boxing_glove":
                {
                    double back = BeachMotion.Glove(h, t);
                    Vec2 at = p - h.Dir * (float)back;
                    o.Body.localPosition = U(at, 0) + (warn ? new Vector3(0, 0.02f * Mathf.Sin(now * (Calm.On ? 3f : 50f)) * u, 0) : Vector3.zero);
                    o.Body.localRotation = Along(h.Dir);
                    float open = (float)BeachMotion.Mouth(h, t);
                    o.Bits[0].localPosition = Vector3.up * (1.5f * open);
                    o.Bits[1].localPosition = Vector3.down * (1.5f * open);
                    o.Bits[0].localScale = o.Bits[1].localScale = new Vector3(1f, Mathf.Max(0.02f, 1f - open), 1f);
                    Shown(o.Bits[0], open < 0.97f);
                    Shown(o.Bits[1], open < 0.97f);
                    // (its spring runs back to the wall he stands at, whatever that takes)
                    float root = Vec2.Dot(at - (GloveWall - h.Dir * 1.2f), h.Dir);
                    o.Bits[2].localScale = new Vector3(1f, 1f, Mathf.Max(0.3f, root));
                    Shown(o.Body, open > 0.02f);
                    Emit(_gloveEye!, Color.white * (warn || on ? Calm.On ? 4f : on ? 4f : Mathf.Repeat(now * 6f, 1f) < 0.6f ? 5f : 1.5f : 0.25f));
                    break;
                }
                case "shark": SharkFrame(o, t, now, warn, on); break;
                case "coffin":
                {
                    float open = (float)ManorMotion.Out(h, t, h.Warn * 0.8, 0.9), sit = (float)ManorMotion.Out(h, t, 0.28, 0.7);
                    o.Bits[0].localRotation = Quaternion.Euler(0, 0, 118f * open + (warn ? 3f * Mathf.Sin(now * (Calm.On ? 3f : 40f)) * u : 0f));
                    o.Bits[1].localRotation = Quaternion.Euler(-88f * (1f - sit) + (on ? 4f * Mathf.Sin(now * 9f) * (1f - u) : 0f), 0, on ? 5f * Mathf.Sin(now * 7f) : 0f);
                    Shown(o.Bits[1], open > 0.1f);
                    Glare(o.L, 9f * Mathf.Max(0.4f * open, sit));
                    break;
                }
                case "crabs":
                {
                    bool there = ManorMotion.Crossing(h, t, 1.5, 1.5, out var at, out _);
                    var d = Vec2.Normalize(h.B - h.A);
                    var n = new Vec2(-d.Y, d.X);
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        Shown(o.Bits[k], there);
                        if (!there)
                            continue;
                        // (a ragged line, all of it inside Core's circle)
                        Vec2 q = at + d * (0.62f * ((k % 3) - 1)) + n * (0.5f * (k / 3 - 1) + 0.12f * (k % 2)) + d * (0.1f * Mathf.Sin(now * 6f + k));
                        o.Bits[k].localPosition = L(q, 0.06 + 0.05 * Math.Abs(Mathf.Sin(now * (Calm.On ? 6.5f : 13f) + k)));
                        o.Bits[k].localRotation = Along(n) * Quaternion.Euler(0, 9f * Mathf.Sin(now * 5f + k * 2f), 5f * Mathf.Sin(now * (Calm.On ? 6.5f : 13f) + k));
                        for (int s = 1; s < 3; s++)
                            o.Bits[k].GetChild(s).localRotation = Quaternion.Euler(0, 24f * Mathf.Sin(now * (Calm.On ? 7f : 22f) + k + s * 1.6f), 0);
                    }
                    o.Spray!.Set(_mpb!, now, there, k => { float a = Cyc(now, 1.6f, k / 8f); return (L(at - d * (1.0f + 1.4f * a), 0.1 + 0.4 * a) + Way(n) * (Hh(k, 95) - 0.5f) * 1.6f, 0.16f + 0.4f * a, 0.5f * (1f - a), default); });
                    break;
                }
                case "jammed_door": DoorFrame(o, t, now, warn, on); break;
                case "loose_cabin":
                {
                    float a = on ? u * (float)h.On : 9f;
                    var g = L(p, 0.15);
                    o.Spray!.Set(_mpb!, now, a < 0.9f, k => { float w = k * 0.524f; return (g + new Vector3(Mathf.Cos(w), 0.1f + 0.5f * a, Mathf.Sin(w)) * (1.2f + 3.2f * Mathf.Sqrt(a)), 0.5f + 1.1f * a, 0.85f * (1f - a / 0.9f), default); });
                    break;
                }
            }
        }

        void CarFrame(Act o, double t, float now, bool warn, bool on)
        {
            var h = o.H;
            bool there = BeachMotion.Car(h, t, out double along, out double up);
            var d = Vec2.Normalize(h.B - h.A);
            Shown(o.Body, there);
            var at = h.A + d * (float)along;
            if (there)
            {
                Vector3 a = L(at - d * 1.5f), b = L(at + d * 1.5f);
                float pitch = up < 0 ? (along < 0 ? -16f : 16f) * Mathf.Clamp01((float)-up / 1.2f) : 0f;
                o.Body.localPosition = (a + b) * 0.5f + Vector3.up * ((float)up - 0.0f + 0.02f * Mathf.Sin(now * (Calm.On ? 3f : 33f)));
                o.Body.localRotation = Quaternion.LookRotation(b - a, Vector3.up) * Quaternion.Euler(pitch, 0, 1.4f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f)));
            }
            Glare(o.L, there ? 26f : 0f, L(at + d * 3.4f, 1.0 + Math.Max(-1.0, up)));
            for (int k = 0; k < 2; k++)
            {
                float open = (float)BeachMotion.Hatch(h, t, k == 1);
                Shown(o.Bits[k * 3], open > 0.02f);
                o.Bits[k * 3 + 1].localRotation = Quaternion.Euler(0, 0, 112f * open);
                o.Bits[k * 3 + 2].localRotation = Quaternion.Euler(0, 0, -112f * open);
            }
            double v = Vec2.Distance(h.A, h.B) / h.On;
            o.Spray!.Set(_mpb!, now, on, k => { float a = Cyc(t, 1.5f, k / 12f); return (L(at - d * (float)(2.1 + v * a * 0.6), 0.1 + 0.8 * a), 0.2f + 0.7f * a, 0.5f * (1f - a), default); });
        }

        void SharkFrame(Act o, double t, float now, bool warn, bool on)
        {
            var h = o.H;
            double c = KaboomMotion.Into(h, t);
            int k0 = h.Cycle(t) % h.Spots!.Length;
            var p = h.Pos(t);
            float up = (float)BeachMotion.Shark(h, t), open = (float)BeachMotion.Hole(h, t), bulge = (float)BeachMotion.Bulge(h, t);
            var d = Going(LapNear(p), 2.0);
            Shown(o.Body, up > 0.01f);
            var g = L(p, 0);
            if (up > 0.01f)
            {   // up out of it at whoever's coming: its chin on the boards' level, its mouth as wide as the lane, and back down
                float y = Mathf.Lerp(-4.6f, 1.55f, up), a = on ? (float)(c - h.Warn) : 0f, gape = on ? 30f + 14f * Mathf.Abs(Mathf.Cos(a * 6.3f)) : 14f, over = 34f * Mathf.SmoothStep(0f, 1f, (up - 0.45f) / 0.45f);
                o.Body.localPosition = g + Vector3.up * y - Way(-d) * (1.1f * over / 34f);
                o.Body.localRotation = Along(-d) * Quaternion.Euler(-90f + over, 0, 0) * Quaternion.Euler(0, 0, 9f * Mathf.Sin(a * 9f)) * Quaternion.Euler(5f * Mathf.Sin(a * 14f), 7f * Mathf.Sin(a * 11f), 0);
                o.Bits[0].localRotation = Quaternion.Euler(-gape, 0, 0);
                o.Bits[1].localRotation = Quaternion.Euler(gape * 1.15f, 0, 0);
            }
            // the patch lifts and rattles; then the hole; then it all falls shut
            for (int k = 0; k < _patches.Count; k++)
            {
                bool here = k == k0 && c >= 0.0;
                Shown(_patches[k], !(here && open > 0.35f));
                float b = here ? bulge : 0f;
                _patches[k].localScale = new Vector3(1f, 1f + 9f * b, 1f);
                _patches[k].localPosition = L(h.Spots[k], 0.06 + 0.24 * b + 0.05 * b * Mathf.Sin(now * (Calm.On ? 3f : 44f)));
                _patches[k].localRotation = Along(Going(LapNear(h.Spots[k]), 2.0)) * Quaternion.Euler(3f * b * Mathf.Sin(now * (Calm.On ? 2.6f : 37f)), 0, 3f * b * Mathf.Sin(now * (Calm.On ? 2.2f : 31f)));
            }
            Shown(_hole, open > 0.02f && c >= 0.0);
            _hole.localPosition = L(p, 0.05);
            for (int k = 0; k < _flaps.Count; k++)
                _flaps[k].localRotation = Quaternion.Euler(0, _flaps[k].localEulerAngles.y, 0) * Quaternion.Euler((66f + 26f * Hh(k, 86)) * open, 0, 0);
            float s = on ? (float)(c - h.Warn) : 9f;
            o.Spray!.Set(_mpb!, now, s < 1.5f || warn && bulge > 0.15f, k =>
            {
                if (warn)
                {   // (water squirting up between the boards)
                    float a = Cyc(now, (Calm.On ? 1f : 2.2f), Hh(k, 101)), w = k * 2.4f;
                    return k > 12 ? default : (g + new Vector3(Mathf.Cos(w) * 1.3f, 0.2f + 1.0f * a, Mathf.Sin(w) * 1.3f), 0.12f + 0.3f * a, bulge * (1f - a), default);
                }
                float b = s / 1.5f, ww = k * 2.4f, r = 1.0f + (2.6f + 1.4f * Hh(k, 102)) * Mathf.Sqrt(b);
                r += 0.7f;
                return (g + new Vector3(Mathf.Cos(ww) * r, 0.25f + 1.5f * b * (1f - b) * (1f + Hh(k, 103)), Mathf.Sin(ww) * r), 0.35f + 0.6f * b, 0.85f * (1f - b), default);
            });
            o.Drops!.Set(_mpb!, now, s < 1.1f, k => { float w = k * 2.4f; var v = new Vector3(Mathf.Cos(w) * (2f + 3f * Hh(k, 104)), 6f + 5f * Hh(k, 105), Mathf.Sin(w) * (2f + 3f * Hh(k, 104))); return (g + v * s + Vector3.down * 9f * s * s, 0.07f, 1f - s / 1.1f, (v + Vector3.down * 18f * s) * 0.05f); });
        }

        /// <summary>Between leaps its fin goes up and down beside the pier, from the last hole to the next, on whichever side that is.</summary>
        void FinFrame(double t, float now)
        {
            var h = Haz("shark");
            double c = KaboomMotion.Into(h, t), gone = h.Warn + h.On + BeachMotion.Sink;
            int k = h.Cycle(t), n = h.Spots!.Length;
            // u: 0 as it goes under the last hole, 1 as it goes under the next one's boards
            double span = h.Period - h.On - BeachMotion.Sink - 0.55, u = c < 0.0 ? 0.5 : c < h.Warn - 0.55 ? (c + h.Period - gone) / span : c > gone ? (c - gone) / span : -1.0;
            bool there = u >= 0.0 && u <= 1.0;
            Vec2 a = h.Spots[((c < h.Warn ? k - 1 : k) % n + n) % n], b = h.Spots[(c < h.Warn ? k : k + 1) % n];
            Shown(_fin, there);
            Vec2 At(double q)
            {
                q = Math.Clamp(q, 0.0, 1.0);
                double sa = LapNear(a), sb = LapNear(b), side = k % 2 == 0 ? 1.0 : -1.0, s = GdMath.Lerp(sa, sb, ManorMotion.Smooth(0, 1, q)) + 9.0 * Math.Sin(q * Math.PI * 2.0);
                double la = T.RoadDist(a).D * SideOf(a, sa), lb = T.RoadDist(b).D * SideOf(b, sb);
                return LineAt(s, GdMath.Lerp(GdMath.Lerp(la, lb, q), side * 13.5, Math.Sin(q * Math.PI)));
            }
            Vec2 p = At(u), w = At(u + 0.02) - At(u - 0.02);
            if (there && w.LengthSquared() > 1e-6f)
            {
                _fin.localPosition = U(p, BeachTrack.WaterY + 0.12 + 0.08 * Mathf.Sin(now * 2f) - 1.4 * (1.0 - Math.Min(1.0, Math.Min(u, 1.0 - u) * 9.0)));
                _fin.localRotation = Along(Vec2.Normalize(w)) * Quaternion.Euler(0, 6f * Mathf.Sin(now * 5f), 5f * Mathf.Sin(now * 2.6f));
            }
            _wake!.Set(_mpb!, now, there, q => { float e = Cyc(now, 0.9f, q / 12f); var z = At(u - 0.07 * e); float s = q % 2 == 0 ? 1f : -1f; var o = w.LengthSquared() > 1e-6f ? Vec2.Normalize(w) : V(0, 1); return (U(z + new Vec2(-o.Y, o.X) * (s * (0.15f + 0.9f * e)), BeachTrack.WaterY + 0.16), 0.12f + 0.3f * e, 0.6f * (1f - e), default); });
        }

        double SideOf(Vec2 p, double s) { var d = Going(s, 1.0); var q = p - T.AtLap(s); return d.X * q.Y - d.Y * q.X > 0f ? 1.0 : -1.0; }

        void DoorFrame(Act o, double t, float now, bool warn, bool on)
        {
            var h = o.H;
            if (_staffDoor != null && o == _acts.Find(a => a.H.Id == "jammed_door"))
            {
                float jam = (float)BeachMotion.Jam(h, t), c = (float)KaboomMotion.Into(h, t);
                var g = T.Openings.Find(q => q.Shortcut == 0)!;
                // (shut to within a kart's width of the post, back a bit, shut again)
                float shut = jam * (0.8f + (on ? 0.09f * Mathf.Abs(Mathf.Sin(now * 3.1f)) : 0f));
                _staffDoor.localPosition = U((g.A + g.B) * 0.5f + V(-0.75, 6.4 * (1f - shut)), 0);
                float lamp = warn || on ? Calm.On ? 3.5f : Mathf.Repeat(now * 3f, 1f) < 0.5f ? 5f : 0.4f : 0.3f;
                Emit(_staffLamp!, Color.white * lamp);
                Glare(_staffL, warn || on ? Calm.On ? 36f : 12f * lamp : 0f);
            }
            // the fuses go, all down the passage: arcs right across it while it's shut
            float much = on ? 1f : warn ? 0.25f * (float)h.At(t).U : 0f;
            var mid = L(h.A, 0);
            var q0 = Along(h.Dir);
            float hl = (float)h.HalfL * 0.92f, hw = (float)h.HalfW * 0.95f;
            o.Drops!.Set(_mpb!, now, much > 0.01f, k =>
            {
                if (!Calm.On && Hh(k + 23 * (int)(now * 9f + k * 0.37f), 111) > much) return default;   // (they jump about, nine times a second)
                // (links of crooked arcs from wall to wall; calm: they stand there, glowing, a few in the warning and all of them while it's shut; they don't jump about)
                int arc = k / 5, link = k % 5;
                int aid = arc + 7 * (Calm.On ? 1 : (int)(now * 9f + arc * 0.4f));
                if (Calm.On && !on && Hh(arc, 111) > 0.4f) return default;
                float z = (Hh(aid, 112) - 0.5f) * 2f * hl, y0 = 0.5f + 1.7f * Hh(aid, 113);
                Vector3 J(int i) => new Vector3(Mathf.Lerp(-hw - 0.9f, hw + 0.9f, i / 5f), y0 + (i == 0 || i == 5 ? 0f : 0.9f * (Hh(aid * 5 + i, 114) - 0.5f)), z + (i == 0 || i == 5 ? 0f : 0.9f * (Hh(aid * 5 + i, 115) - 0.5f)));
                Vector3 a = J(link), b = J(link + 1);
                return (mid + q0 * ((a + b) * 0.5f), 0.075f, (Calm.On ? on ? 0.8f : 0.5f : 1f), q0 * ((b - a) * 0.55f));
            });
            Glare(o.L, (Calm.On ? much * 9f : much * 15f * (0.4f + 0.6f * Hh((int)(now * 18f), 116 + (int)h.A.X))));
        }

        // ---- the wheel

        void WheelFrame(double t, float now)
        {
            var w = BeachMotion.Wheel(B, t);
            var e = T.Erupt!;
            double c = KaboomMotion.Into(e, t);
            Shown(_wheel, w.There);
            var axle = Way(new Vec2(-w.D.Y, w.D.X));
            float shake = c >= 0.0 && c < BeachMotion.Shake ? 0.22f * Mathf.Sin(now * (Calm.On ? 3f : 34f)) * (float)(c / BeachMotion.Shake) : 0f;
            var foot = U(w.P, w.Y + (w.Loose && w.Y == 0.0 ? 0.03 : 0.0));
            _wheel.localRotation = Along(w.D) * Quaternion.Euler(0, 0, -(float)w.Lean + shake * 3f);
            _wheel.localPosition = foot + _wheel.localRotation * (Vector3.up * WheelR) + axle * shake;
            // (idle it turns over slowly: the motor's still on. It's back at the same angle when the bolts go)
            double idle = w.Loose || !w.There ? 0.0 : Idle(c);
            float a0 = (float)(w.Rolled / WheelR * Mathf.Rad2Deg + idle);
            _spin.localRotation = Quaternion.Euler(a0, 0, 0);
            for (int k = 0; k < Cabins; k++)
            {
                float a = (a0 + 360f * k / Cabins) * Mathf.Deg2Rad;
                // a cabin that's come off is its hazard's
                int off = Array.IndexOf(Loose, k);
                KartHazard? h = off >= 0 ? _acts.Find(x => x.H.Id == "loose_cabin" && x.K == off)?.H : null;
                double b = h != null ? KaboomMotion.Into(h, t) : -1.0;
                bool gone = h != null && b >= 0.0 && c >= 0.0 && c < BeachMotion.Rise;
                var cab = _cabins[k];
                if (!gone)
                {
                    if (cab.parent != _wheel) cab.SetParent(_wheel, false);
                    Shown(cab, w.There);
                    cab.localPosition = new Vector3(0, Mathf.Cos(a) * CabinR, Mathf.Sin(a) * CabinR);
                    float sway = (w.Loose ? 16f : 3f) * Mathf.Sin(now * (w.Loose ? 4.2f : 1.1f) + k * 1.3f);
                    cab.localRotation = Quaternion.Inverse(_wheel.localRotation) * Along(w.D) * Quaternion.Euler(sway, 0, 0);
                    foreach (Transform child in cab)
                        if (child.name == "wheel_rider") Shown(child, true);
                    continue;
                }
                if (cab.parent != Root) cab.SetParent(Root, false);
                var from = BeachMotion.Wheel(B, h!.Phase + h.Cycle(t) * h.Period);
                double s = LapNear(h.Pos(t));
                Vec2 away = Vec2.Normalize(LineAt(s, SideOf(h.Pos(t), s) * 9.0) - LineAt(s, 0));
                bool there = BeachMotion.Cabin(h, t, from.P, from.Y + WheelR * 1.5, away, out var at, out double up, out double roll);
                Shown(cab, there);
                if (!there)
                    continue;
                bool road = RoadDist(at) < 9.0;
                cab.localPosition = U(at, (road ? Lie(at) : Math.Max(-0.7, Low(at))) + up + 3.05);
                var spinWay = Along(away);
                // (it tumbles about its own middle, not its hook)
                var rot = spinWay * Quaternion.Euler((float)roll, now * 20f % 360f * (up > 0.6 ? 1f : 0f), 0);
                cab.localRotation = rot;
                cab.localPosition += Vector3.down * 1.75f - rot * (Vector3.down * 1.75f);
            }
            // where it lands on the sea and comes off it; where it bites the boards
            double jump = e.Warn - BeachMotion.Shake, splash = c - (BeachMotion.Shake + jump * 0.42), sink = c - (e.Warn + e.On + 1.35);
            bool first = splash >= 0.0 && splash < 1.6, second = sink >= 0.0 && sink < 3.4;
            var here = U(w.P, BeachTrack.WaterY);
            float q = first ? (float)(splash / 1.6) : (float)(sink / 3.4);
            _wheelSpray!.Set(_mpb!, now, first || second, k =>
            {
                float a = second ? Cyc(now, 0.9f, Hh(k, 121)) : q, ww = k * 2.4f, r = 2f + (7f + 5f * Hh(k, 122)) * a;
                return (here + new Vector3(Mathf.Cos(ww) * r * 0.6f, 0.4f + (second ? 9f : 13f) * a * (1f - a) * (1f + Hh(k, 123)), Mathf.Sin(ww) * r) + (second ? Way(w.D) * (6f * (Hh(k, 124) - 0.5f)) : Vector3.zero), 1.2f + 2.4f * a, (1f - a) * (second ? 1f - q * q : 1f), default);
            });
            // the pier feels it: loose boards jump ahead of it and behind it, the bulbs dance on their wires
            bool near = w.Loose && w.There && w.Y > -3.0;
            foreach (var (b, m2) in _dancing)
            {
                float f = near ? Mathf.Clamp01(1f - (Vec2.Distance(m2, w.P) - 8f) / 26f) : 0f;
                b.localPosition = f <= 0f ? Vector3.zero : new Vector3(0.1f * Mathf.Sin(now * (Calm.On ? 2.9f : 29f) + m2.Y), 0.2f * Mathf.Sin(now * (Calm.On ? 2.3f : 23f) + m2.Y * 0.7f), 0.1f * Mathf.Sin(now * (Calm.On ? 3.1f : 31f))) * f;
            }
            for (int k = 0; k < _loose.Count; k++)
            {
                var (b, at, rot) = _loose[k];
                float f = near && w.Y < 0.5 ? Mathf.Clamp01(1f - Vec2.Distance(at, w.P) / 13f) : 0f, hop = f * Mathf.Abs(Mathf.Sin(now * (13f + 5f * Hh(k, 141)) + k));
                b.localPosition = U(at, 0.065 + 0.42 * hop);
                b.localRotation = rot * Quaternion.Euler(16f * hop * (Hh(k, 142) - 0.5f), 9f * f * Mathf.Sin(now * (Calm.On ? 8.5f : 17f) + k), 34f * hop * (Hh(k, 143) - 0.5f));
            }
            // it breaks loose where you can see it from the far end of the pier: rivets, rust and fire off the axle, every bulb on it blazing
            float going = c < 0.0 || c > e.Warn + 0.5 ? 0f : 1f;
            var hub = _wheel.localPosition;
            _rivets!.Set(_mpb!, now, going > 0f, k =>
            {
                float a = Cyc(now, (Calm.On ? 0.7f : 1.1f), Hh(k, 144)), ww = k * 2.4f + Mathf.Floor(now * (Calm.On ? 0.7f : 1.1f) + Hh(k, 144));
                var v = new Vector3(Mathf.Cos(ww) * (5f + 6f * Hh(k, 145)), 5f + 9f * Hh(k, 146), Mathf.Sin(ww) * (5f + 6f * Hh(k, 145)));
                float s = a * 1.5f;
                return (hub + axle * (k % 2 == 0 ? 2.4f : -2.4f) + v * s + Vector3.down * 9f * s * s, 0.22f, 1f - a, (v + Vector3.down * 18f * s) * 0.09f);
            });
            _rust!.Set(_mpb!, now, going > 0f, k => { float a = Cyc(now, 0.7f, k / 12f); return (hub + axle * (k % 2 == 0 ? 2.6f : -2.6f) + new Vector3(Mathf.Cos(k * 2.4f) * 5f, 1f - 7f * a, Mathf.Sin(k * 2.4f) * 5f) * a, 1f + 3.4f * a, 0.9f * (1f - a), default); });
            // LARGE: a lamp of 900 over the pier, flickering six times a second
            Glare(_hubL, (Calm.On ? going * 350f : going * (0.5f + 0.5f * Mathf.Sin(now * 40f)) * 900f), hub + axle * 6f);
            foreach (var r in _wheelBulbs)
            {
                bool wild = c >= 0.0 && c < e.Warn + e.On + 1.4;
                if (!wild) { if (Calm.On) Emit(r, Color.white * BulbLit); else r.SetPropertyBlock(null); continue; }
                // LARGE: the big wheel's bulbs, all of them, when it runs wild
                Emit(r, Color.white * ((Calm.On ? 3.4f : Hh((int)(now * 14f), 147 + r.GetInstanceID() % 7) < 0.7f ? 6f : 0.4f)));
            }
            bool rolls = c >= e.Warn && c < e.Warn + e.On + 1.0;
            var back = Way(w.D) * -1f;
            _wheelDust!.Set(_mpb!, now, rolls, k => { float a = Cyc(now, 1.3f, k / 18f); return (foot + back * (1f + 7f * a) + axle * ((Hh(k, 125) - 0.5f) * (2f + 3f * a)) + Vector3.up * (0.3f + 1.5f * a), 0.5f + 1.3f * a, 0.7f * (1f - a), default); });
            _splinters!.Set(_mpb!, now, rolls, k =>
            {
                float a = Cyc(now, (Calm.On ? 0.9f : 1.9f), k / 22f);
                int id = k + 31 * (int)(now * (Calm.On ? 0.9f : 1.9f) + k / 22f);
                var v = back * (2f + 5f * Hh(id, 126)) + axle * (7f * (Hh(id, 127) - 0.5f)) + Vector3.up * (4f + 4f * Hh(id, 128));
                float s = a * 0.9f;
                return (foot + v * s + Vector3.down * 9f * s * s, 0.045f, 1f - a, (v + Vector3.down * 18f * s).normalized * 0.3f);
            });
        }

        /// <summary>How far round (degrees) the wheel has turned on its stand, c into the event's round: it stops for the bolts.</summary>
        double Idle(double c)
        {
            double p = T.Erupt!.Period, from = BeachMotion.Rise;
            if (c < 0.0)
                return 0.0;
            if (c < from)
                return 0.0;
            double u = (c - from) / (p - from);
            return 36.0 * ManorMotion.Smooth(0.0, 1.0, u);   // (one cabin on: the same picture again)
        }

        /// <summary>The wheel coming; the shark; a cabin landing.</summary>
        public override double ShakeAt(Vec3 p)
        {
            double s = 0.0;
            var q = new Vec2(p.X, p.Z);
            var w = BeachMotion.Wheel(B, _t0);
            if (w.Loose && w.There)
                s += 0.09 * Math.Max(0.0, 1.0 - Vec2.Distance(q, w.P) / 34.0);
            foreach (var h in T.Hazards)
            {
                var (st, u) = h.At(_t0);
                if (st != KartHazardState.Active)
                    continue;
                double d = Vec2.Distance(q, h.Pos(_t0)), a = u * h.On;
                if (h.Id == "shark")
                    s += 0.08 * Math.Exp(-a * 4.0) * Math.Max(0.0, 1.0 - d / 22.0);
                else if (h.Id == "loose_cabin")
                    s += 0.1 * Math.Exp(-a * 5.0) * Math.Max(0.0, 1.0 - d / 24.0);
                else if (h.Id == "coaster_car")
                    s += 0.02 * Math.Max(0.0, 1.0 - d / 16.0);
            }
            return Math.Min(s, 0.13);
        }

        // ------------------------------------------------------------------ sounds (the game's own events)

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
            if (T.Erupt is KartHazard e)
            {
                for (int k = 0; k < 5; k++)   // the bolts: everybody hears them go
                    if (At(e, 0.02 + 0.17 * k)) AudioSystem.Ui("clink", 0.5 + 0.08 * k);
                if (At(e, BeachMotion.Shake)) { AudioSystem.Ui("creak", 0.7); AudioSystem.At("st_collapse", W3(BeachTrack.BigWheel, 8), 1.3, 0.8); }
                if (At(e, BeachMotion.Shake + (e.Warn - BeachMotion.Shake) * 0.42)) AudioSystem.At("splash", W3(V(160, 34), 0), 2.0, 0.55);
                if (At(e, e.Warn)) AudioSystem.At("st_slam", W3(BeachMotion.Wheel(B, t).P, 1), 1.6, 0.7);
                if (At(e, e.Warn + e.On + 1.5)) AudioSystem.At("splash", W3(BeachMotion.Wheel(B, t).P, 0), 2.2, 0.5);
                for (int k = 0; k < 20; k++)   // it rumbles, and the boards crack under it
                    if (At(e, e.Warn + 0.45 * k)) AudioSystem.At(k % 3 == 1 ? "veh_crash_wood" : "veh_rattle", W3(BeachMotion.Wheel(B, t).P, 1), 1.25, 0.6 + 0.1 * (k % 3));
            }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit, vol, pitch) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.7 * vol, pitch);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, vol, pitch);
                }
            if (T.Hazards.Find(h => h.Id == "shark") is KartHazard s && At(s, s.Warn))
                AudioSystem.At("splash", W3(s.Pos(t), 0), 1.3, 0.8);
            if (T.Hazards.Find(h => h.Id == "coaster_car") is KartHazard car)
                for (int k = 0; k < 7; k++)
                    if (At(car, car.Warn + 0.45 * k)) AudioSystem.At("ltw_chain", W3(car.Pos(t), GroundH(car.Pos(t)) + 0.5), 0.7, 1.0);
            // the swell under the pier, the odd gull
            if (Math.Floor(t / 3.7) != Math.Floor(t0 / 3.7))
                AudioSystem.At("ltw_water", W3(LineAt(SPier + 30 + 70 * Hh((int)(t / 3.7), 131), 12), 0), 0.55, 0.6);
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none), how loud, how high.</summary>
        static readonly (string Id, string Warn, string Hit, double Vol, double Pitch)[] Cues =
        {
            ("ice_cream", "oof", "splat", 0.8, 1.1), ("coaster_car", "bell", "veh_rattle", 0.9, 1.0), ("boxing_glove", "creak", "ltw_boing", 1.1, 0.8), ("shark", "creak", "st_roar", 0.9, 1.35),
            ("coffin", "creak", "fil_en_boo", 1.0, 0.7), ("crabs", "fil_en_skitter", "fil_en_skitter", 0.8, 1.2), ("jammed_door", "clunk", "ltw_zap", 0.7, 0.9), ("loose_cabin", "whoosh", "veh_crash_metal", 1.0, 0.9),
        };
    }
}
