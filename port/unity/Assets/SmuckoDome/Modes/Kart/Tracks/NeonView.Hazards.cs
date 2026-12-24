using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using SmuckoDome.Modes.Kart.Items;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>NEON CITY's timed hazards as drawn (Core's, on the race clock: <see cref="NeonMotion"/>). Each marks its reach on the road through
    /// its warning, with a beam of light standing on it that's seen from far down the road, and is exactly on it while it's active.</summary>
    public sealed partial class NeonView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor");
        static readonly Color WarnC = new Color(2.8f, 0.9f, 0.08f), HitC = new Color(3.4f, 0.22f, 0.12f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark, Beam;
            public readonly List<Transform> Bits = new List<Transform>();
            public readonly List<LineRenderer> Bolts = new List<LineRenderer>();
            public double Y;
            public float BeamHigh = 7f;
        }

        readonly List<Act> _acts = new List<Act>();
        MaterialPropertyBlock _mpb = null!;
        double _t0;

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        static void Shown(Component? c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on)
                c.gameObject.SetActive(on);
        }

        LineRenderer Line(Transform parent, Material m, float w, int points)
        {
            var l = Node("line", parent).gameObject.AddComponent<LineRenderer>();
            l.sharedMaterial = m;
            l.useWorldSpace = false;
            l.widthMultiplier = w;
            l.positionCount = points;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        void HazardLooks()
        {
            if (!Draws)
                return;
            _mpb = new MaterialPropertyBlock();
            var warn = Mats.Glowing(new Color(0.2f, 0.07f, 0.02f), WarnC, "neon_warn");
            var beam = Mats.Unlit(new Color(1f, 1f, 1f, 0.5f), "neon_warn_beam", true, true);
            beam.SetTexture("_BaseMap", Pic("neon_warn_beam", 64, (x, y) =>
            {
                float k = Mathf.Clamp01(1f - Mathf.Abs((x + 0.5f) / 32f - 1f)), v = (y + 0.5f) / 64f;
                return new Color(1f, 1f, 1f, k * k * (1f - v) * (1f - v));
            }));
            foreach (var h in T.Hazards)
            {
                var o = new Act { H = h, Body = Node("hazard " + h.Id), Y = GroundH(h.Pos(h.Phase + h.Warn + 0.01)) };
                Outline(o, warn);
                if (h.Id != "pixel_bug" && h.Id != "roulette_ball" && h.Id != "shutters")
                {
                    if (RockMesh.Put(Root, "beam", SoftPuff.Quad, beam, false) is GameObject g)
                        o.Beam = g.GetComponent<Renderer>();
                    o.BeamHigh = h.Id == "packet" || h.Id == "firewall" ? 3.2f : 11f;
                }
                switch (h.Id)
                {
                    case "hologram": break;   // (.Stars': the dancer)
                    case "neon_dragon": break;
                    case "roulette_ball": BallLook(o); break;
                    case "jackpot": CoinsLook(o); break;
                    case "pixel_bug": BatLook(o); break;
                    case "packet": PacketLook(o); break;
                    case "firewall": FireLook(o); break;
                    case "dance_floor": TilesLook(o); break;
                    case "champagne": SpillLook(o); break;
                    case "live_line": SparksLook(o); break;
                    case "falling_sign": SignLook(o, _acts.Count); break;
                }
                _acts.Add(o);
            }
            ShuttersLook();
        }

        /// <summary>Its reach on the road: a ring; a frame; or, for one that travels, the whole strip it will sweep with arrows the way it goes.</summary>
        void Outline(Act o, Material warn)
        {
            var h = o.H;
            var m = new RockMesh();
            if (h.R > 0.0 && h.A == h.B)
            {
                Ring(m, Vector3.zero, (float)h.R - 0.22f, (float)h.R, Vector3.up, 40);
                o.Mark = m.Commit(Root, "warning", warn, false)?.GetComponent<Renderer>();
                return;
            }
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            float end = (float)(h.R > 0.0 ? h.R : h.HalfL), half = (float)(h.R > 0.0 ? h.R : h.HalfW);
            Vec2 a = h.A - d * end, b = h.B + d * end, n = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b);
            int parts = Math.Max(1, (int)(len / 1.5f));
            double Y(Vec2 p) => GroundH(p) + 0.1;
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts), mid = (p + q) * 0.5f;
                if (RoadDist(mid) > W * 0.5 + 1.0 && h.Shortcut < 0)
                    continue;
                foreach (float s in new[] { -1f, 1f })
                {
                    m.Quad(U(p + n * s * half, Y(p)), U(q + n * s * half, Y(q)), U(q + n * s * (half - 0.2f), Y(q)), U(p + n * s * (half - 0.2f), Y(p)), Vector3.up);
                    if (k % 2 != 0 || h.A == h.B)
                        continue;
                    Vec2 tip = mid + d * 0.6f, tail = mid - d * 0.3f + n * s * half * 0.6f;
                    m.Quad(U(tip, Y(tip)), U(tail, Y(tip)), U(tail - d * 0.35f, Y(tip)), U(tip - d * 0.35f, Y(tip)), Vector3.up);
                }
            }
            if (h.A == h.B)
                foreach (var p in new[] { a, b })
                {
                    var q = p + (p == a ? d : -d) * 0.2f;
                    m.Quad(U(p - n * half, Y(p)), U(p + n * half, Y(p)), U(q + n * half, Y(q)), U(q - n * half, Y(q)), Vector3.up);
                }
            o.Mark = m.Commit(Root, "warning", warn, false)?.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ the bodies

        void BallLook(Act o)
        {
            var g = Node("ball", o.Body);
            var h = new Heap();
            new ToyMesh().Ball(Vector3.zero, (float)o.H.R, C.White).Put(g, "ball");
            for (int k = 0; k < 24; k++)   // (a gold band, so it's seen to roll)
            {
                float a = k * Mathf.PI / 12f;
                h.Box(Lit("gold", new Color(0.95f, 0.64f, 0.2f), 0.7f, 0.65f), new Vector3(0, Mathf.Cos(a), Mathf.Sin(a)) * (float)o.H.R, new Vector3(0.3f, 0.42f, 0.08f), Quaternion.Euler(a * Mathf.Rad2Deg - 90f, 0, 0));
            }
            h.Put(g, "band");
            o.Bits.Add(g);
            // its groove round the road, always there: two brass lines
            var rail = new RockMesh();
            float r = Vec2.Distance(o.H.A, o.H.Hub), a0 = Mathf.Atan2(-(o.H.A.Y - o.H.Hub.Y), o.H.A.X - o.H.Hub.X);
            foreach (float e in new[] { -1f, 1f })
                Ring(rail, U(o.H.Hub, 0.085), r + e * (float)o.H.R - 0.05f, r + e * (float)o.H.R + 0.05f, Vector3.up, 60, a0, a0 - (float)o.H.Turn * Mathf.Deg2Rad);
            rail.Commit(Root, "groove", Glows("bulb", 3.2f, 2.1f, 0.8f), false);
        }

        /// <summary>The jackpot's coins in the air: how many there are; where the k-th is, seen from the middle of the pile.</summary>
        public const int Coins = 26;
        public static Vector3 CoinAt(KartHazard h, int k, float now)
        {
            float a = Mathf.Repeat(RockMesh.Hash(k, 1, 7631) + now * 0.9f, 1f);
            var to = new Vector3((RockMesh.Hash(k, 2, 7631) - 0.5f) * 2f * (float)h.HalfW, 0.1f, (RockMesh.Hash(k, 3, 7631) - 0.5f) * 2f * (float)h.HalfL);
            return Vector3.Lerp(Mouth + new Vector3(0f, 0f, to.z * 0.15f), to, a) + Vector3.up * (4.5f * a * (1f - a));
        }

        /// <summary>How big a coin d m from the camera is drawn (1 = as it is): they fly where the karts drive, and one in front of the lens hid a third of the road.</summary>
        public static float CoinSize(float d) => NearFade.On ? Mathf.Min(1f, NearFade.Most(d) / KartWeaponArt.CoinR) : 1f;

        /// <summary>The middle of the pile and the way it's turned.</summary>
        public static Pose PileAt(KartHazard h) => new Pose(U(h.A, 0.0), Turned(h.Dir));

        /// <summary>Where the coins come from (as seen from the pile): the mouth of the machine on the pavement.</summary>
        public static readonly Vector3 Mouth = new Vector3(5.7f, 0.95f, -1.7f);   // (just before the pawnbroker's awning)
        Transform? _win;

        /// <summary>Is p where the machine stands, or right before it? (Nobody stands there.)</summary>
        bool AtTheMachine(Vec2 p)
        {
            var h = T.Hazards.Find(x => x.Id == "jackpot");
            if (h == null)
                return false;
            var pile = PileAt(h);
            var d = Quaternion.Inverse(pile.rotation) * (U(p) - pile.position) - Mouth;
            return d.x > -2.5f && d.x < 2.2f && Mathf.Abs(d.z) < 1.7f;
        }

        /// <summary>A slot machine as big as a van's end, wheeled out on the pavement beside the road, its three reels all stars, its mouth to the road. The lamps on it
        /// chase round while it pays.</summary>
        void JackpotMachine(Act o)
        {
            var red = Lit("slot_red", new Color(0.7f, 0.05f, 0.1f), 0.6f);
            var trim = Lit("slot_gold", new Color(0.95f, 0.68f, 0.18f), 0.7f, 0.6f);
            var black = Lit("slot_black", new Color(0.04f, 0.035f, 0.05f), 0.4f);
            var white = Glows("reel", 1.5f, 1.35f, 1.1f);
            var m = Node("jackpot machine", o.Body);
            m.localPosition = new Vector3(Mouth.x + 0.85f, 0f, Mouth.z);
            m.localRotation = Quaternion.Euler(0f, -90f, 0f);   // (its face, +z, to the road)
            var h = new Heap();
            h.Box(red, new Vector3(0, 1.75f, -0.1f), new Vector3(2.1f, 3.1f, 1.2f));
            h.Box(trim, new Vector3(0, 0.12f, 0f), new Vector3(2.3f, 0.24f, 1.5f));
            foreach (float x in new[] { -1f, 1f })
                h.Box(trim, new Vector3(x * 1.05f, 1.75f, 0.45f), new Vector3(0.14f, 3.1f, 0.16f));
            h.Box(trim, new Vector3(0, 3.32f, 0f), new Vector3(2.3f, 0.16f, 1.4f));
            // the reels
            h.Box(black, new Vector3(0, 2.3f, 0.51f), new Vector3(1.85f, 1.15f, 0.05f));
            for (int r = -1; r < 2; r++)
                h.Box(white, new Vector3(r * 0.58f, 2.3f, 0.55f), new Vector3(0.5f, 0.95f, 0.04f));
            // the mouth, open, and its lip
            h.Box(black, new Vector3(0, 0.95f, 0.5f), new Vector3(1.5f, 0.75f, 0.08f));
            h.Box(trim, new Vector3(0, 0.5f, 0.75f), new Vector3(1.75f, 0.12f, 0.6f));
            h.Box(Tube(3), new Vector3(0, 1.37f, 0.56f), new Vector3(1.55f, 0.07f, 0.07f));
            // the arm at its side
            h.Box(trim, new Vector3(1.22f, 1.9f, 0.1f), new Vector3(0.1f, 1.1f, 0.1f));
            h.Box(red, new Vector3(1.22f, 2.55f, 0.1f), new Vector3(0.3f, 0.3f, 0.3f), Quaternion.Euler(45f, 0, 45f));
            h.Put(m, "jackpot machine");
            var stars = KartWeaponArt.Shape(m, "reel stars", kit =>
            {
                for (int r = -1; r < 2; r++)
                    KartWeaponArt.Star(kit, new Vector3(r * 0.58f, 2.3f, 0.585f), Quaternion.identity, 0.23f, new Color(1f, 0.7f, 0.1f));
                KartWeaponArt.Star(kit, new Vector3(0f, 3.95f, 0f), Quaternion.identity, 0.6f, new Color(1f, 0.75f, 0.15f));
                KartWeaponArt.Star(kit, new Vector3(0f, 3.95f, -0.02f), Quaternion.Euler(0f, 180f, 0f), 0.6f, new Color(1f, 0.75f, 0.15f));
            }, false).GetComponent<Renderer>();
            KartKit.Tint(stars, Color.white, new Color(1f, 0.6f, 0.1f) * 0.9f);
            // lamps round the reels, every other one lit in turn while it pays
            _win = Node("lamps", m);
            for (int side = 0; side < 2; side++)
            {
                var lamps = new Heap();
                for (int k = side; k < 18; k += 2)
                {
                    float x = k < 9 ? -1f + 0.25f * k : 1f - 0.25f * (k - 9), y = k < 9 ? 3.02f : 1.6f;
                    lamps.Box(Tube(side == 0 ? 3 : 0), new Vector3(x, y, 0.55f), Vector3.one * 0.12f);
                }
                var n = Node("lamps " + side, _win);
                lamps.Put(n, "lamps");
            }
        }

        void CoinsLook(Act o)
        {
            o.Body.localPosition = U(o.H.A, o.Y);
            o.Body.localRotation = Turned(o.H.Dir);
            var g = Node("pile", o.Body);
            float X = (float)o.H.HalfW - 0.2f, Z = (float)o.H.HalfL - 0.2f;
            var pile = KartWeaponArt.Shape(g, "coin pile", kit =>
            {   // (thicker toward the middle, each lying a little its own way)
                for (int k = 0; k < 120; k++)
                {
                    float a = k * 2.399f, far = Mathf.Sqrt((k + 0.5f) / 120f);
                    var at = new Vector3(Mathf.Cos(a) * far * X, 0.06f + (1f - far) * 0.26f * RockMesh.Hash(k, 3, 7601), Mathf.Sin(a) * far * Z);
                    KartWeaponArt.Coin(kit, at, Quaternion.Euler(90f + 24f * (RockMesh.Hash(k, 1, 7601) - 0.5f), 360f * RockMesh.Hash(k, 2, 7601), 0f), 9);
                }
            }, false).GetComponent<Renderer>();
            KartKit.Tint(pile, Color.white, new Color(0.9f, 0.55f, 0.08f) * 0.3f);
            o.Bits.Add(g);
            JackpotMachine(o);
            for (int k = 0; k < Coins; k++)
            {
                var c = Node("coin", o.Body);
                var r = KartWeaponArt.Shape(c, "slot coin", KartWeaponArt.SlotCoin, false).GetComponent<Renderer>();
                KartKit.Tint(r, Color.white, new Color(0.9f, 0.55f, 0.08f) * 0.3f);   // (it shines a little by itself: the street's dark)
                o.Bits.Add(c);
            }
        }

        void BatLook(Act o)
        {
            for (int k = 0; k < 2; k++)
            {
                var g = PixelArt(o.Body, k == 0 ? 1 : 5, 0.18f);
                o.Bits.Add(g);
            }
            o.Body.localRotation = Turned(Vec2.Normalize(Wp[NeonTrack.ArcadeIn] - Wp[NeonTrack.ArcadeOut]));   // (at the karts)
        }

        void PacketLook(Act o)
        {
            var h = new Heap();
            var core = Glows("packet", 0.5f, 2.6f, 3.2f);
            float L = (float)o.H.HalfL, X = (float)o.H.HalfW;
            for (int k = 0; k < 6; k++)   // (a train of cubes, the biggest in front)
                h.Box(k % 2 == 0 ? core : Tube(1), new Vector3(0, 0.85f, L - 0.4f - 0.8f * k), new Vector3(X * 1.8f, 1.5f - 0.18f * k, 0.6f));
            foreach (float x in new[] { -X, X })
                h.Box(core, new Vector3(x, 0.25f, 0), new Vector3(0.12f, 0.12f, L * 2f));
            h.Put(o.Body, "packet");
            o.Body.localRotation = Turned(Vec2.Normalize(o.H.B - o.H.A));
        }

        void FireLook(Act o)
        {
            o.Body.localPosition = U(o.H.A, o.Y);
            o.Body.localRotation = Turned(o.H.Dir);
            float X = (float)o.H.HalfW;
            new Heap().Box(Lit("club_iron", new Color(0.12f, 0.12f, 0.15f), 0.6f, 0.6f), new Vector3(0, 0.05f, 0), new Vector3(X * 2f, 0.1f, 0.5f)).Box(Tube(5), new Vector3(0, 0.11f, 0), new Vector3(X * 2f, 0.04f, 0.2f)).Put(o.Body, "burner");
            var hot = SoftPuff.Mat((Calm.On ? new Color(1.7f, 0.6f, 0.12f, 0.85f) : new Color(3.2f, 1.1f, 0.2f, 0.85f)), "neon_fire", true);
            var red = SoftPuff.Mat((Calm.On ? new Color(1.5f, 0.15f, 0.3f, 0.8f) : new Color(2.6f, 0.25f, 0.5f, 0.8f)), "neon_fire2", true);
            for (int k = 0; k < 26; k++)
                if (RockMesh.Put(o.Body, "flame", SoftPuff.Quad, k % 3 == 0 ? red : hot, false) is GameObject g)
                    o.Bits.Add(g.transform);
        }

        void TilesLook(Act o)
        {
            o.Body.localPosition = U(o.H.A, o.Y);
            o.Body.localRotation = Turned(o.H.Dir);
            float X = (float)o.H.HalfW, L = (float)o.H.HalfL;
            for (int s = 0; s < 2; s++)
            {
                var m = new RockMesh();
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 8; j++)
                        if ((i + j) % 2 == s)
                        {
                            float x = -X + X * 0.5f * i, z = -L + L * 0.25f * j;
                            m.Quad(new Vector3(x + 0.05f, 0.095f, z + 0.05f), new Vector3(x + X * 0.5f - 0.05f, 0.095f, z + 0.05f), new Vector3(x + X * 0.5f - 0.05f, 0.095f, z + L * 0.25f - 0.05f), new Vector3(x + 0.05f, 0.095f, z + L * 0.25f - 0.05f), Vector3.up);
                        }
                var g = Node("tiles", o.Body);
                m.Commit(g, "tiles", Glows("floor_hazard" + s, s == 0 ? 3f : 1.6f, s == 0 ? 0.3f : 0.4f, s == 0 ? 1.2f : 3f), false);
                o.Bits.Add(g);
            }
            // light standing on it while it bites
            var wall = Mats.Unlit(new Color(1f, 0.25f, 0.65f, 0.4f), "neon_floor_wall", true, true);
            wall.SetTexture("_BaseMap", Pic("neon_wall", 32, (x, y) => new Color(1, 1, 1, Mathf.Pow(1f - (y + 0.5f) / 32f, 2f))));
            var w = Node("curtain", o.Body);
            foreach (var (p, yaw, half) in new[] { (new Vector3(-X, 1.5f, 0), 90f, L), (new Vector3(X, 1.5f, 0), 90f, L), (new Vector3(0, 1.5f, -L), 0f, X), (new Vector3(0, 1.5f, L), 0f, X) })
                if (RockMesh.Put(w, "side", SoftPuff.Quad, wall, false) is GameObject g)
                {
                    g.transform.localPosition = p;
                    g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                    g.transform.localScale = new Vector3(half, 1.5f, 1f);
                }
            o.Bits.Add(w);
        }

        void SpillLook(Act o)
        {
            var pool = Node("spill", o.Body);
            var m = new RockMesh();
            const int N = 40;
            float R(int k) => (float)o.H.R * (0.86f + 0.14f * Mathf.Sin(k * Mathf.PI * 2f / N * 5f));
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N;
                m.Tri(Vector3.up * 0.09f, new Vector3(Mathf.Cos(a) * R(k), 0.09f, Mathf.Sin(a) * R(k)), new Vector3(Mathf.Cos(b) * R(k + 1), 0.09f, Mathf.Sin(b) * R(k + 1)), Vector3.up);
            }
            m.Commit(pool, "champagne", Glows("champagne", 0.75f, 0.55f, 0.2f), false);
            var h = new Heap();
            var foam = Glows("foam", 1.1f, 1.0f, 0.85f);
            for (int k = 0; k < 46; k++)
            {
                float a = k * 2.4f, r = (float)o.H.R * 0.9f * Mathf.Sqrt(RockMesh.Hash(k, 1, 7611));
                h.Box(foam, new Vector3(Mathf.Cos(a) * r, 0.12f, Mathf.Sin(a) * r), Vector3.one * (0.06f + 0.1f * RockMesh.Hash(k, 2, 7611)), Quaternion.Euler(45, a * 50f, 45));
            }
            h.Put(pool, "foam");
            o.Bits.Add(pool);
            var bottle = Node("bottle", o.Body);
            new ToyMesh().Lathe(new Vector3(0, -0.4f, 0), C.Green, new[] { (0f, 0f), (0.17f, 0.02f), (0.17f, 0.5f), (0.07f, 0.72f), (0.07f, 0.95f) }, 12).Lathe(new Vector3(0, 0.3f, 0), C.Gold, new[] { (0.08f, 0f), (0.085f, 0.27f), (0f, 0.28f) }, 10).Put(bottle, "bottle");
            o.Bits.Add(bottle);
            // the waiter, one of him for every spill, there only when it's his
            var man = GridlockView.Person(o.Body, 77, C.White, true, null);
            if (man != null)
            {
                new ToyMesh().Lathe(new Vector3(0.42f, 1.86f, 0.08f), C.Silver, new[] { (0f, 0f), (0.36f, 0.02f), (0.38f, 0.06f) }, 16).Put(man, "tray");
                o.Bits.Add(man);
            }
        }

        void SparksLook(Act o)
        {
            o.Body.localPosition = U(o.H.A, o.Y);
            o.Body.localRotation = Turned(o.H.Dir);
            var white = Mats.Unlit(new Color(0.9f, 1.3f, 1.9f), "neon_spark");
            for (int k = 0; k < 5; k++)
                o.Bolts.Add(Line(o.Body, white, k == 0 ? 0.08f : 0.045f, 18));
            var puff = SoftPuff.Mat((Calm.On ? new Color(0.8f, 1.1f, 1.6f, 0.9f) : new Color(1.2f, 1.7f, 2.6f, 0.9f)), "neon_sparks", true);
            for (int k = 0; k < 20; k++)
                if (RockMesh.Put(o.Body, "spark", SoftPuff.Quad, puff, false) is GameObject g)
                    o.Bits.Add(g.transform);
        }

        void SignLook(Act o, int k)
        {
            _kit ??= new SignKit(Root, 7203);
            var iron = Lit("balcony", new Color(0.05f, 0.05f, 0.07f), 0.5f, 0.4f);
            var h = new Heap();
            float r = (float)o.H.R * 0.74f;
            h.Box(iron, Vector3.zero, new Vector3(r * 2f, r * 2f, 0.3f));
            foreach (float s in new[] { -1f, 1f })
                h.Box(Tube(k), new Vector3(s * r, 0, 0.12f), new Vector3(0.14f, r * 2f, 0.14f)).Box(Tube(k), new Vector3(0, s * r, 0.12f), new Vector3(r * 2f, 0.14f, 0.14f));
            var g = Node("sign", o.Body);
            h.Put(g, "panel");
            var pic = _kit.Neon(new[] { "cherries", "bolt", "skull", "cocktail" }[k % 4], Vector3.zero, Vector3.forward, r * 1.7f);
            pic.SetParent(g, false);
            pic.localPosition = new Vector3(0, -r * 0.85f, 0.1f);
            pic.localRotation = Quaternion.identity;
            o.Bits.Add(g);
            for (int q = 0; q < 2; q++)
                o.Bolts.Add(Line(o.Body, Mats.Unlit(new Color(0.9f, 1.3f, 1.9f), "neon_spark"), 0.04f, 8));
        }

        // ------------------------------------------------------------------ the lounge's shutters

        readonly List<Transform> _shutters = new List<Transform>();
        KartHazard? _shut;

        void ShuttersLook()
        {
            _shut = T.Hazards.Find(x => x.Id == "shutters");
            var ends = Lounge().FindAll(x => x.Out == Vec2.Zero);
            if (_shut == null || ends.Count == 0)
                return;
            foreach (var (p, d) in new[] { (ends[0].A, Vec2.Normalize(ends[0].B - ends[0].A)), (ends[ends.Count - 1].B, Vec2.Normalize(ends[ends.Count - 1].A - ends[ends.Count - 1].B)) })
            {
                var g = Node("shutter");
                g.localPosition = U(p + d * 0.3f);
                g.localRotation = Turned(-d);
                var h = new Heap();
                var steel = Lit("shutter", new Color(0.36f, 0.37f, 0.42f), 0.6f, 0.6f);
                float w = (float)LoungeHalf * 2f;
                for (float y = 0.2f; y < LoungeHigh; y += 0.4f)
                    h.Box(steel, new Vector3(0, y, 0), new Vector3(w, 0.36f, 0.16f), Quaternion.Euler(12f, 0, 0));
                for (int k = -4; k < 5; k++)   // (hazard stripes low down)
                    h.Box(k % 2 == 0 ? Tube(3) : steel, new Vector3(k * w / 9f, 1.5f, 0.14f), new Vector3(w / 9f, 0.5f, 0.05f), Quaternion.Euler(0, 0, 0));
                h.Box(Glows("shut", 3f, 0.15f, 0.12f), new Vector3(0, 0.06f, 0.05f), new Vector3(w, 0.12f, 0.24f));
                h.Put(g, "shutter");
                _shutters.Add(g);
            }
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>A jagged line in b's own space along z from -l to l; a seed's line is always the same.</summary>
        static void Jag(LineRenderer l, int seed, Vector3 from, Vector3 to, float amp)
        {
            int n = l.positionCount;
            for (int k = 0; k < n; k++)
            {
                float e = k == 0 || k == n - 1 ? 0f : amp;
                l.SetPosition(k, Vector3.Lerp(from, to, (float)k / (n - 1)) + new Vector3((RockMesh.Hash(seed, k, 7621) - 0.5f) * 2f, RockMesh.Hash(seed, k, 7622), (RockMesh.Hash(seed, k, 7623) - 0.5f) * 2f) * e);
            }
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, uu) = h.At(t);
            float u = (float)uu;
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active, bug = h.Id == "pixel_bug";
            var p = h.Pos(t);
            bool fixedMark = !(h.R > 0.0 && h.A == h.B);
            float mark = Calm.Mark(h, t), hit = Calm.Hit(h, t);
            if (Calm.On && bug)   // (one a step, every nine tenths of a second: its ring goes along with it, steady, it isn't lit anew at each)
                (mark, hit) = (0.85f * Calm.Level(o, 1f), 0f);
            if (o.Mark != null)
            {
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    if (Calm.On && bug)
                        o.Mark.transform.localPosition = U(NeonMotion.Hopper(h, t).P, o.Y + 0.1);
                    else if ((warn || on) && !fixedMark)
                        o.Mark.transform.localPosition = U(p, o.Y + 0.1);
                    _mpb.Clear();
                    _mpb.SetColor(EmitId, Color.Lerp(WarnC, HitC, hit) * mark);
                    o.Mark.SetPropertyBlock(_mpb);
                }
            }
            if (o.Beam != null)
            {
                Shown(o.Beam, mark > 0.01f);
                if (mark > 0.01f)
                {
                    float half = Mathf.Min(2.4f, (float)(h.R > 0.0 ? h.R : h.HalfW));
                    if (warn || on)
                        o.Beam.transform.localPosition = U(p, GroundH(p) + o.BeamHigh * 0.5);
                    SoftPuff.Lay(o.Beam.transform, Vector3.up, half, o.BeamHigh * 0.5f);
                    _mpb.Clear();
                    var c = Color.Lerp(new Color(2.2f, 1.1f, 0.12f, 0.8f), new Color(1.8f, 0.2f, 0.12f, 0.8f), hit);
                    c.a *= mark;
                    if (Camera.main is Camera cam)   // (for those far off: it's gone by the time they're beside it)
                        c.a *= Calm.On ? Calm.Level(o.Beam, Vector3.Distance(cam.transform.position, o.Beam.transform.position) > 25f ? 1f : 0f) : Mathf.Clamp01((Vector3.Distance(cam.transform.position, o.Beam.transform.position) - 9f) / 16f);
                    _mpb.SetColor(BaseId, c);
                    o.Beam.SetPropertyBlock(_mpb);
                }
            }
            var b = o.Body;
            int flick = Calm.On ? 0 : (int)(now * 18f);
            switch (h.Id)
            {
                case "roulette_ball":
                {
                    var (at, y) = NeonMotion.Ball(h, t);
                    b.localPosition = U(at, y);
                    b.localRotation = Turned(new Vec2(-(at - h.Hub).Y, (at - h.Hub).X) + new Vec2(0.0001f, 0)) * Quaternion.Euler((float)(-t * 500.0 % 360.0), 0, 0);
                    break;
                }
                case "jackpot":
                {
                    float f = (float)ManorMotion.Out(h, t, 0.8, 0.5);
                    Shown(o.Bits[0], f > 0.01f);
                    o.Bits[0].localScale = new Vector3(Mathf.Max(0.01f, f), 1f, Mathf.Max(0.01f, f));
                    // (the sign's two pictures take turns; calm: both stay lit)
                    for (int s = 0; _win != null && s < 2; s++)
                        Shown(_win.GetChild(s), Calm.On || !(warn || on) || flick / 2 % 2 == s);
                    for (int k = 1; k < o.Bits.Count; k++)
                    {   // (out of the machine at the side, in arcs)
                        Shown(o.Bits[k], warn || on);
                        if (!warn && !on)
                            continue;
                        o.Bits[k].localPosition = CoinAt(h, k, now);
                        if (Camera.main is Camera lens)
                            o.Bits[k].localScale = Vector3.one * CoinSize(Vector3.Distance(lens.transform.position, o.Bits[k].position));
                        o.Bits[k].localRotation = Quaternion.Euler(now * (Calm.On ? 90f : 400f) + k * 40f, k * 70f, 0);
                    }
                    break;
                }
                case "pixel_bug":
                {
                    var (at, y) = NeonMotion.Hopper(h, t);
                    b.localPosition = U(at, y + 0.95);
                    Shown(o.Bits[0], Calm.On || !warn);
                    Shown(o.Bits[1], !Calm.On && warn);   // (it hops with its wings as they are: two bright pictures in turn, once a second, blink)
                    break;
                }
                case "packet":
                {
                    float f = (float)ManorMotion.Out(h, t, h.Warn * 0.8, 0.12);
                    Shown(b, f > 0.02f);
                    b.localPosition = U(p, GroundH(p));
                    b.localScale = Vector3.one * Mathf.Max(0.02f, on ? 1f : (Calm.On ? f : f * (0.9f + 0.1f * Mathf.Sin(now * 40f))));
                    break;
                }
                case "firewall":
                {
                    float f = Mathf.Max((float)ManorMotion.Out(h, t, 0.2, 0.25), warn ? 0.16f : 0.04f);
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        float a = Mathf.Repeat(RockMesh.Hash(k, 1, 7641) + now * (Calm.On ? 0.8f : 1.8f), 1f), x = ((k + 0.5f) / o.Bits.Count * 2f - 1f) * (float)h.HalfW;
                        o.Bits[k].localPosition = new Vector3(x + 0.12f * Mathf.Sin(now * 9f + k), 0.2f + (0.4f + 2.8f * a) * f, 0.25f * Mathf.Sin(k * 2.1f));
                        SoftPuff.Lay(o.Bits[k], Vector3.up, 0.42f * (1.15f - a) * (0.35f + 0.65f * f), 0.95f * (1.2f - a) * Mathf.Max(0.15f, f));
                    }
                    break;
                }
                case "dance_floor":
                {
                    // (all its tiles come up with the warning and stay; the light over them rises as it bites)
                    for (int s = 0; s < 2; s++)
                    {
                        Shown(o.Bits[s], Calm.On ? mark > 0.01f : on || warn && Mathf.Repeat(u * 4f, 1f) < 0.5f == (s == 0));   // (lively: the two halves of the chequers by turns)
                        foreach (var q in o.Bits[s].GetComponentsInChildren<Renderer>())
                        {
                            _mpb.Clear();
                            _mpb.SetColor(EmitId, q.sharedMaterial.GetColor(EmitId) * (Calm.On ? 0.6f * mark : 1f));
                            q.SetPropertyBlock(_mpb);
                        }
                    }
                    float rise = Calm.Level(o.Bits[2], on ? 1f : 0f);
                    Shown(o.Bits[2], rise > 0.01f);
                    o.Bits[2].localScale = new Vector3(1f, Mathf.Max(0.01f, rise), 1f);
                    break;
                }
                case "champagne":
                {
                    float f = (float)ManorMotion.Out(h, t, 0.35, 0.5);
                    bool his = f > 0.01f || warn;
                    b.localPosition = U(p, o.Y);
                    Shown(o.Bits[0], f > 0.01f);
                    o.Bits[0].localScale = new Vector3(Mathf.Max(0.01f, f), 1f, Mathf.Max(0.01f, f));
                    Shown(o.Bits[1], his);
                    float drop = Mathf.Clamp01((float)(1.0 - (KaboomMotion.ToHit(h, t) - 0.3) / 0.6));
                    var side = U(OutOfTheWay(p)) - U(p);
                    o.Bits[1].localPosition = Vector3.Lerp(side + Vector3.up * 2f, new Vector3(0.6f, 0.26f, 0.3f), drop) + Vector3.up * (3f * drop * (1f - drop));
                    o.Bits[1].localRotation = Quaternion.Euler(drop * 450f, drop * 200f, 0);
                    if (o.Bits.Count > 2)
                    {
                        Shown(o.Bits[2], his);
                        o.Bits[2].localPosition = side;
                        o.Bits[2].localRotation = Quaternion.LookRotation(-side) * Quaternion.Euler(warn ? 22f * Mathf.Sin(u * (Calm.On ? 4f : 14f)) * u : 0f, 0, 0);
                    }
                    break;
                }
                case "live_line":
                {
                    Shown(b, warn || on);
                    if (!b.gameObject.activeSelf)
                        break;
                    float L = (float)h.HalfL, X = (float)h.HalfW, power = on ? 1f : 0.3f * u;
                    for (int k = 0; k < o.Bolts.Count; k++)
                    {
                        // (each line lies still: the middle one in the warning, all of them, swelling up, while it's live)
                        float lit = Calm.Level(o.Bolts[k], on || k == 0 || !Calm.On && flick % 5 == k ? 1f : 0f);
                        Shown(o.Bolts[k], lit > 0.02f);
                        o.Bolts[k].widthMultiplier = (k == 0 ? 0.08f : 0.045f) * lit;
                        float x = (k == 0 ? 0f : RockMesh.Hash(k, flick / 3, 7651) * 2f - 1f) * X * 0.8f;
                        Jag(o.Bolts[k], flick * 7 + k, new Vector3(x, 0.15f, -L), new Vector3(k == 0 ? 0f : -x, 0.15f, L), 0.2f + 0.7f * power);
                    }
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        float a = Mathf.Repeat(RockMesh.Hash(k, 1, 7652) + now * (Calm.On ? 0.8f : 1.6f), 1f);
                        int born = (int)Mathf.Floor(RockMesh.Hash(k, 1, 7652) + now * (Calm.On ? 0.8f : 1.6f));
                        var way = new Vector3((RockMesh.Hash(k, born, 7653) - 0.5f) * 3f, 3.6f - 6.5f * a, (RockMesh.Hash(k, born, 7654) - 0.5f) * 3f);
                        o.Bits[k].localPosition = new Vector3((RockMesh.Hash(k, born, 7655) * 2f - 1f) * X, 0.15f, (RockMesh.Hash(k, born, 7656) * 2f - 1f) * L) + new Vector3(way.x * a, (3.6f * a - 3.25f * a * a) * power, way.z * a) * 0.8f;
                        SoftPuff.Lay(o.Bits[k], b.TransformDirection(way), 0.05f * power + 0.01f, 0.3f * (1f - a) * power + 0.01f);
                    }
                    break;
                }
                case "falling_sign":
                {
                    double since = KaboomMotion.Since(h, t);
                    bool there = warn || on || since >= 0.0 && since < 0.6;
                    Shown(b, there);
                    if (!there)
                        break;
                    float y = (float)NeonMotion.SignY(h, t), gone = on || warn ? 1f : 1f - (float)since / 0.6f, tip = warn ? y / (float)NeonMotion.SignHigh : 0f;
                    b.localPosition = U(p, o.Y);
                    o.Bits[0].localPosition = Vector3.up * (y + 0.32f);
                    // (hanging by a corner and swinging; flat on its back once it's down)
                    o.Bits[0].localRotation = Quaternion.Euler(-90f * (1f - tip), h.Cycle(t) * 70f + 30f, tip * 14f * Mathf.Sin(now * 9f));
                    o.Bits[0].localScale = Vector3.one * Mathf.Max(0.02f, gone);
                    for (int k = 0; k < o.Bolts.Count; k++)
                    {
                        float lit = Calm.Level(o.Bolts[k], gone > 0.9f && (Calm.On || (flick + k) % 3 != 0) ? 1f : 0f);   // (two torn wires glowing, still)
                        Shown(o.Bolts[k], lit > 0.02f);
                        o.Bolts[k].widthMultiplier = 0.04f * lit;
                        float a = RockMesh.Hash(k, flick / 4, 7661) * 6.28f;
                        Jag(o.Bolts[k], flick * 3 + k, new Vector3(0, y + 0.4f, 0), new Vector3(Mathf.Cos(a) * 1.8f, y + 0.2f, Mathf.Sin(a) * 1.8f), 0.4f);
                    }
                    break;
                }
            }
        }

        /// <summary>A place beside the road by p, clear of the karts.</summary>
        Vec2 OutOfTheWay(Vec2 p)
        {
            var away = p - NeonTrack.DanceFloor;
            return NeonTrack.DanceFloor + Vec2.Normalize(away) * (float)(NeonTrack.RingR + W * 0.5 + 1.6);
        }

        void HazardFrame(double t)
        {
            float now = Time.time;
            foreach (var o in _acts)
                ActFrame(o, t, now);
            if (_shut != null)
            {
                float f = (float)ManorMotion.Out(_shut, t, 0.9, 0.7);
                foreach (var g in _shutters)
                {
                    Shown(g, f > 0.01f);
                    var p = g.localPosition;
                    g.localPosition = new Vector3(p.x, (1f - f) * (float)LoungeHigh, p.z);
                    g.localScale = new Vector3(1f, Mathf.Max(0.02f, f), 1f);   // (rolled up over the door)
                }
            }
            Sounds(_t0, t);
            _t0 = t;
        }

        // ------------------------------------------------------------------ the power surge

        readonly List<(Material M, Color Glow, Color Base, bool Emits)> _powered = new List<(Material, Color, Color, bool)>();
        readonly List<(Light L, float Full)> _bulbs = new List<(Light, float)>();
        readonly HashSet<Material> _always = new HashSet<Material>();
        readonly List<(Material M, Color Glow)> _edges = new List<(Material, Color)>();
        float _power = 1f;

        /// <summary>How much of <see cref="TrackView.Mine"/> was there when the hazards began.</summary>
        int _hazardsFrom;

        /// <summary>Everything in the town that's on the mains: what glows, what's its own light, every lamp (not the road's edges, the warnings,
        /// the karts, or what the hazards are made of).</summary>
        void Mains()
        {
            var seen = new HashSet<Material>(_always);
            foreach (var m in _always)
                if (m != null && m.HasProperty(EmitId))
                    _edges.Add((m, m.GetColor(EmitId)));
            for (int i = 0; i < _hazardsFrom; i++)
            {
                if (i >= GateFrom && i < GateTo)
                    continue;   // (the start gate has its own)
                if (Mine[i] == null)
                    continue;
                foreach (var r in Mine[i].GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !seen.Add(m))
                            continue;
                        bool emits = m.IsKeywordEnabled("_EMISSION") && m.HasProperty(EmitId);
                        bool own = m.shader.name.Contains("Unlit") && m.HasProperty(BaseId) && m.name != "neon_rain";
                        if (emits || own)
                            _powered.Add((m, emits ? m.GetColor(EmitId) : Color.black, own ? m.GetColor(BaseId) : Color.white, emits));
                    }
                foreach (var l in Mine[i].GetComponentsInChildren<Light>(true))
                    _bulbs.Add((l, l.intensity));
            }
        }

        void SetPower(float k)
        {
            if (Mathf.Abs(k - _power) < 0.004f)
                return;
            _power = k;
            foreach (var (m, glow, bas, emits) in _powered)
            {
                if (m == null)
                    continue;
                if (emits)
                    m.SetColor(EmitId, glow * k);
                else
                    m.SetColor(BaseId, new Color(bas.r * k, bas.g * k, bas.b * k, bas.a));
            }
            // with the mains off the lamps fall back to a third, and the road's own lines burn brighter: the next bend always shows
            float off = Mathf.Clamp01(1f - k * 1.4f);
            foreach (var (l, full) in _bulbs)
                if (l != null)
                    l.intensity = full * Mathf.Max(k, 0.34f);
            foreach (var (m, glow) in _edges)
                if (m != null)
                    m.SetColor(EmitId, glow * (1f + 0.9f * off));
        }

        // ------------------------------------------------------------------ sounds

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
            if (T.Erupt is KartHazard e && Camera.main is Camera cam)
                foreach (var (ev, at, loud) in Surge)
                    if (At(e, at))
                    {
                        var c = Root.InverseTransformPoint(cam.transform.position);
                        float a = RockMesh.Hash((int)(at * 10.0), 2, 7671) * 6.28f;
                        AudioSystem.At(ev, new Vec3(c.x + Mathf.Cos(a) * 9f, 4f, -c.z + Mathf.Sin(a) * 9f), loud, 0.9 + 0.2 * RockMesh.Hash((int)(at * 10.0), 3, 7671));
                    }
            foreach (var h in T.Hazards)
                foreach (var (id, w, hit, loud) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (w != "" && At(h, 0.0)) AudioSystem.At(w, p, loud * 0.8, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, loud, 1.0);
                }
        }

        static readonly (string Event, double At, double Loud)[] Surge =
        {
            ("ltw_zap", 0.1, 0.45), ("pb_drop", 0.9, 0.5), ("ltw_zap", 1.7, 0.6), ("lw_tower_charge", 2.2, 0.7), ("ltw_zap", 3.0, 0.9), ("ltw_zap", 4.7, 0.5), ("ltw_zap", 6.6, 0.55), ("ltw_zap", 8.9, 0.5), ("dl_down", 11.0, 0.6),
        };

        static readonly (string Id, string Warn, string Hit, double Loud)[] Cues =
        {
            ("hologram", "whoosh", "ltw_chill", 0.8), ("roulette_ball", "click", "cs_roulette", 0.9), ("jackpot", "slot_bigwin", "slot_coins", 0.8), ("pixel_bug", "", "pb_tick", 0.3),
            ("neon_dragon", "fil_en_hiss", "whoosh", 0.9), ("packet", "lw_tower_charge", "pb_launch", 0.7), ("firewall", "ltw_fire", "dl_flame", 0.8), ("dance_floor", "pb_lane", "st_beat", 0.6),
            ("champagne", "kart_pop", "splash", 0.7), ("live_line", "", "ltw_zap", 0.7), ("falling_sign", "creak", "veh_crash_metal", 0.9),
        };
    }
}
