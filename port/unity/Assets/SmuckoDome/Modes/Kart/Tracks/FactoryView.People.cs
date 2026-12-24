using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Who works at Boom &amp; Sons: grown men and women in boiler suits who couldn't care less. Stand-ins the size of Core's slots, one mesh
    /// each, until real models take the slots; and the pictures on the walls that tell them to be careful.</summary>
    public sealed partial class FactoryView
    {
        enum Suit { Standing, Smoking, Hammering, Sitting, Sleeping, Lever, Paddle, Cheering, Bandaged, Fat, Shades }

        sealed class Worker
        {
            public Transform Body = null!;
            public Transform? Arm;
            public string Slot = "";
            public int K;
            public Suit Pose;
            /// <summary>Where it stands, how high, which way it looks; where it strolls to when the klaxon goes.</summary>
            public Vec2 At, Face, Door;
            public double Y;
            public bool Walks, Hop;
        }

        readonly List<Worker> _staff = new List<Worker>();
        readonly List<Vec2> _karts = new List<Vec2>();
        readonly List<(Transform T, Vec2 A, Vec2 B, int K)> _rats = new List<(Transform, Vec2, Vec2, int)>();
        readonly List<(Transform T, Vec2 Post, int K)> _dogs = new List<(Transform, Vec2, int)>();
        Puffs? _fags;

        static readonly C[] Skins_ = { C.Skin1, C.Skin2, C.Skin3 };

        /// <summary>Someone 1.8 m tall facing +z: boots, a boiler suit, a big head; the arm that moves comes back too.</summary>
        (Transform Body, Transform? Arm) Man(Transform parent, int seed, Suit pose, C suit, C? hat, Vector3 at = default)
        {
            float H(int k) => RockMesh.Hash(seed, k, 9601);
            var n = Node("man", parent);
            n.localPosition = at;
            var m = new ToyMesh();
            C skin = Skins_[(int)(H(1) * 2.99f)], hair = new[] { C.Black, C.Brown, C.Rust, C.Grey }[(int)(H(2) * 3.99f)];
            bool sits = pose == Suit.Sitting || pose == Suit.Sleeping;
            float fat = pose == Suit.Fat ? 1.45f : 0.95f + 0.35f * H(3), hip = sits ? 0.5f : 0.74f;
            foreach (float x in new[] { -0.12f, 0.12f })
                if (sits)
                    m.Rod(new Vector3(x, hip, 0), new Vector3(x * 1.3f, hip, 0.42f), 0.1f, suit).Rod(new Vector3(x * 1.3f, hip, 0.42f), new Vector3(x * 1.3f, 0.06f, 0.46f), 0.085f, suit).Box(new Vector3(x * 1.3f, 0.06f, 0.54f), new Vector3(0.15f, 0.12f, 0.3f), C.Black);
                else
                    m.Rod(new Vector3(x, 0.05f, 0), new Vector3(x, 0.76f, 0), 0.1f, suit).Box(new Vector3(x, 0.06f, 0.06f), new Vector3(0.16f, 0.13f, 0.32f), C.Black);
            m.Lathe(new Vector3(0, hip - 0.18f, 0), suit, new[] { (0.2f, 0f), (0.24f * fat, 0.22f), (0.25f * fat, 0.42f), (0.25f, 0.62f), (0.11f, 0.78f), (0f, 0.8f) }, 11, null, 0.8f);
            if (pose != Suit.Fat && pose != Suit.Shades && H(4) < 0.4f)   // (a waistcoat for being seen in, filthy)
                m.Lathe(new Vector3(0, hip - 0.02f, 0), C.Orange, new[] { (0.255f * fat, 0.1f), (0.265f * fat, 0.26f), (0.27f, 0.44f), (0.16f, 0.6f) }, 11, null, 0.82f);
            float neck = hip + 0.62f;
            var head = new Vector3(0, neck + 0.2f, pose == Suit.Sleeping ? 0.16f : 0.02f);
            m.Ball(head, 0.21f, skin, 1.1f).Ball(head + new Vector3(0, -0.02f, 0.2f), 0.05f, skin);
            if (pose == Suit.Shades || pose == Suit.Fat && H(5) < 0f)
                m.Box(head + new Vector3(0, 0.05f, 0.17f), new Vector3(0.34f, 0.1f, 0.1f), C.Black);
            else if (pose == Suit.Sleeping)
                m.Box(head + new Vector3(-0.08f, 0.04f, 0.19f), new Vector3(0.09f, 0.02f, 0.03f), C.Black).Box(head + new Vector3(0.08f, 0.04f, 0.19f), new Vector3(0.09f, 0.02f, 0.03f), C.Black);
            else
                foreach (float x in new[] { -0.08f, 0.08f })   // (eyes half shut: it's a long shift)
                    m.Ball(head + new Vector3(x, 0.05f, 0.165f), 0.045f, C.White).Ball(head + new Vector3(x, 0.04f, 0.2f), 0.022f, C.Black).Box(head + new Vector3(x, 0.09f, 0.175f), new Vector3(0.11f, 0.04f, 0.09f), skin);
            if (H(6) < 0.45f && pose != Suit.Bandaged)
                m.Box(head + new Vector3(0, -0.07f, 0.19f), new Vector3(0.2f, 0.06f, 0.08f), hair);
            if (pose == Suit.Bandaged)
                m.Lathe(head + new Vector3(0, 0.02f, 0), C.White, new[] { (0.225f, 0.03f), (0.23f, 0.16f), (0.12f, 0.25f), (0f, 0.26f) }, 12).Rod(new Vector3(-0.42f, 0.02f, 0.1f), new Vector3(-0.3f, neck - 0.02f, 0), 0.03f, C.Tan).Rod(new Vector3(0.42f, 0.02f, 0.1f), new Vector3(0.3f, neck - 0.02f, 0), 0.03f, C.Tan).Box(new Vector3(0.12f, 0.3f, 0), new Vector3(0.26f, 0.5f, 0.26f), C.White);
            else if (hat is C hc)
                m.Lathe(head + new Vector3(0, 0.06f, 0.01f), hc, new[] { (0.3f, 0f), (0.25f, 0.02f), (0.24f, 0.1f), (0.13f, 0.21f), (0f, 0.23f) }, 12);
            else if (pose == Suit.Fat)
                m.Lathe(head + new Vector3(0, 0.1f, 0), C.Black, new[] { (0.34f, 0f), (0.21f, 0.02f), (0.2f, 0.42f), (0f, 0.43f) }, 14);
            else
                m.Lathe(head + new Vector3(0, -0.02f, -0.04f), hair, new[] { (0.2f, H(7) < 0.4f ? -0.12f : 0.04f), (0.23f, 0.1f), (0.17f, 0.22f), (0f, 0.27f) }, 10);
            var sh = new Vector3(0.27f, neck - 0.1f, 0);
            // the left arm: on a hip, in a pocket, hanging
            var elbow = new Vector3(-0.42f, neck - 0.4f, -0.06f);
            m.Rod(new Vector3(-sh.x, sh.y, 0), elbow, 0.075f, suit).Rod(elbow, new Vector3(-0.24f, neck - 0.55f, 0.1f), 0.065f, suit);
            if (pose == Suit.Smoking || pose == Suit.Fat)
                m.Rod(head + new Vector3(0.06f, -0.09f, 0.19f), head + new Vector3(0.1f, -0.1f, pose == Suit.Fat ? 0.42f : 0.36f), pose == Suit.Fat ? 0.035f : 0.016f, pose == Suit.Fat ? C.Brown : C.White, 6).Ball(head + new Vector3(0.1f, -0.1f, pose == Suit.Fat ? 0.43f : 0.365f), pose == Suit.Fat ? 0.04f : 0.022f, C.Lamp);
            m.Put(n, "worker", false);
            var arm = Node("arm", n);
            arm.localPosition = sh;
            var a = new ToyMesh();
            var hand = new Vector3(0.06f, -0.42f, 0.12f);
            a.Rod(Vector3.zero, hand * 0.55f, 0.075f, suit).Rod(hand * 0.55f, hand, 0.065f, suit).Ball(hand, 0.075f, skin);
            switch (pose)
            {
                case Suit.Hammering: a.Rod(hand + new Vector3(0, 0, -0.1f), hand + new Vector3(0, 0.05f, 0.65f), 0.03f, C.Tan).Box(hand + new Vector3(0, 0.05f, 0.65f), new Vector3(0.14f, 0.34f, 0.15f), C.Dark); break;
                case Suit.Lever: a.Lathe(hand + new Vector3(0, -0.02f, 0.03f), C.Green, new[] { (0.05f, -0.2f), (0.05f, 0.05f), (0.02f, 0.12f), (0.02f, 0.2f) }, 8); break;
                case Suit.Paddle: a.Rod(hand, hand + new Vector3(0, -0.5f, 0.1f), 0.025f, C.Tan).Lathe(hand + new Vector3(0, -0.72f, 0.12f), C.White, new[] { (0f, 0f), (0.28f, 0f), (0.28f, 0.04f), (0f, 0.04f) }, 14, Quaternion.Euler(90, 0, 0)); break;
                case Suit.Cheering: break;
                case Suit.Shades: a.Lathe(hand + new Vector3(0, 0.05f, 0.05f), C.Glass, new[] { (0.05f, 0f), (0.06f, 0.13f) }, 8); break;
            }
            a.Put(arm, "arm", false);
            return (n, arm);
        }

        void Hire(string slot, int k, Suit pose, C suit, C? hat, Vec2 at, double y, Vec2 face, Vec2? door = null, bool hop = false)
        {
            var (b, arm) = Man(Root, 700 + slot.Length * 57 + k * 13, pose, suit, hat);
            _staff.Add(new Worker { Body = b, Arm = arm, Slot = slot, K = k, Pose = pose, At = at, Y = y, Face = face, Door = door ?? at, Walks = door != null, Hop = hop });
        }

        void People()
        {
            C Overall(int k) => new[] { C.Navy, C.Grey, C.Brown, C.Navy, C.Beige, C.Dark }[k % 6];
            C? Hat(int k) => k % 5 == 3 ? (C?)null : k % 4 == 0 ? C.White : C.Yellow;
            Vec2 dispatch = V(8.4, 33), north = V(49, -68.5);
            // (the workers: along the lines, out of the runoff; smoking next to anything that says not to)
            var spots = new (double X, double Z, double Fx, double Fz, Suit P)[]
            {
                (-8.8, 21, 1, -0.4, Suit.Smoking), (-8.9, 6.2, 1, 0.2, Suit.Standing), (9.3, 21, -1, 0, Suit.Sitting), (9.5, 11.6, -1, 0.3, Suit.Smoking), (-8.8, -15, 1, 0, Suit.Standing), (9.3, -36.4, -0.3, 1, Suit.Smoking),
                (9.4, -9, -1, 0, Suit.Sitting), (18.3, -30, 1, 0.2, Suit.Smoking), (18.4, -8.0, 1, 0, Suit.Standing), (18.8, 11, 1, -0.3, Suit.Smoking), (1.5, -66.3, 0.3, 1, Suit.Standing), (20.5, -66.2, -0.2, 1, Suit.Smoking),
                (35.8, -48.5, -1, 0, Suit.Standing), (47.0, -49.0, 1, 0.2, Suit.Smoking), (64.8, 8, -1, 0, Suit.Standing), (64.8, -21, -1, 0, Suit.Smoking), (64.9, -33, -1, 0.2, Suit.Sitting), (47.0, 8.2, 1, 0.3, Suit.Smoking), (21.2, 24.5, 0.8, -0.6, Suit.Standing),
            };
            int w = 0;
            foreach (var s in spots)
            {
                if (s.P == Suit.Sitting)
                    Crate(L(V(s.X, s.Z), 0.02), 0.8f, 0.42f, 0.7f, 10, w);
                var home = V(s.X, s.Z);
                Hire("worker", w, s.P, Overall(w), Hat(w), home, 0.02 + (s.P == Suit.Sitting ? 0 : 0), V(s.Fx, s.Fz), Stroll(home, dispatch, north), true);
                w++;
            }
            // the ones on the big one, hitting it with hammers
            foreach (var (x, z, fx) in new[] { (10.9, -29.0, 1.0), (10.9, -16.5, 1.0), (17.1, -25.0, -1.0), (17.1, -18.0, -1.0) })
                Hire("worker", w, Suit.Hammering, Overall(w), Hat(w++), V(x, z), 7.35, V(fx, 0));
            Hire("worker", w, Suit.Sitting, Overall(w), Hat(w++), V(14, -27.5), 7.55, V(-1, 0.4));
            Hire("worker", w, Suit.Sitting, Overall(w), Hat(w++), V(-59.5, -16.6), 8.08, V(1, 0.3));   // (on the crusher)
            Hire("worker", w, Suit.Smoking, Overall(w), Hat(w++), V(40.75, -56.0), 11.1, V(0.4, 1));    // (under the missiles' noses)
            // each slot of Core's by its name
            Hire("ladle_man", 0, Suit.Lever, C.Rust, C.White, V(11, -51.7), 17.1, V(0, -1));
            foreach (int k in new[] { 0, 1 })
                Hire("press_operator", k, Suit.Lever, C.Navy, k == 0 ? C.Yellow : (C?)null, V(PressX - PressLeg - 0.1, (double)T.Hazards.FindAll(h => h.Id == "press")[k * 2].A.Y + 2.1), 2.98, V(1, k == 0 ? -0.5 : -0.4));
            var paints = new[] { C.Red, C.Teal, C.Yellow };
            foreach (var (x, z, k) in new[] { (31.0, 27.9, 0), (46.0, 28.9, 1), (57.8, 23.4, 2) })
                Hire("sprayer", k, Suit.Standing, paints[k], paints[k], V(x, z), 0.02, V(42, 12) - V(x, z), null, true);
            foreach (var (x, z, k) in new[] { (17.5, 4.0, 0), (48.5, -25.0, 1) })
                Hire("foreman", k, Suit.Paddle, C.Beige, C.White, V(x, z), k == 0 ? OfficeY + 4.9 : 8.4, V(1, 0));
            Hire("safety_officer", 0, Suit.Bandaged, C.White, null, V(9.0, 30.2), 0.02, V(-1, -0.2));
            Hire("owner", 0, Suit.Fat, C.Dark, null, V(17.2, 1.8), OfficeY, V(1, 0));
            for (int k = 0; k < 4; k++)
                Hire("buyer", k, Suit.Shades, k % 2 == 0 ? C.Beige : C.Dark, null, V(17.6 - (k % 2) * 0.7, -3.4 + k * 1.1 + (k > 1 ? 4.6 : 0)), OfficeY, V(1, 0.2 * (k - 1.5)));
            for (int k = 0; k < 4; k++)
            {
                var at = V(-47.5 + k * 1.5, 51.6 + k * 1.6);
                Hire("tester", k, Suit.Paddle, C.White, k == 2 ? (C?)null : C.Yellow, at, Lie(at), V(1, -0.35));
            }
            // (their wall of bags)
            var bags = new ToyMesh();
            for (int row = 0; row < 3; row++)
                for (int k = 0; k < 8; k++)
                {
                    var q = V(-46.6 + (k + 0.5 * (row % 2)) * 0.98, 50.2 + (k + 0.5 * (row % 2)) * 1.02);
                    bags.At = Matrix4x4.TRS(L(q, 0.2 + 0.36 * row), Along(V(0.68, 0.73)), new Vector3(0.5f, 0.24f, 0.75f));
                    bags.Ball(Vector3.zero, 1f, (k + row) % 3 == 0 ? C.Beige : C.Tan);
                }
            bags.Put(Root, "dugout");
            _fab.Commit(Root, "seats");
            // rats under the belts, off by the front door before a meltdown
            for (int k = 0; k < 10; k++)
            {
                var a = V(18.9 + 0.3 * (k % 2), -40 + 5.1 * k);
                var g = new ToyMesh().Lathe(new Vector3(0, 0.13f, -0.2f), C.Dark, new[] { (0f, 0f), (0.11f, 0.08f), (0.12f, 0.22f), (0.06f, 0.42f), (0f, 0.47f) }, 8, Quaternion.Euler(90, 0, 0)).Ball(new Vector3(-0.07f, 0.23f, 0.12f), 0.05f, C.Pink)
                    .Ball(new Vector3(0.07f, 0.23f, 0.12f), 0.05f, C.Pink).Rod(new Vector3(0, 0.12f, -0.2f), new Vector3(0, 0.05f, -0.6f), 0.018f, C.Pink, 5).Put(Root, "rat", false)!;
                _rats.Add((g, a, a + V(0, 3.5), k));
            }
            // the yard's dogs, on their chains
            foreach (var (x, z, k) in new[] { (-47.8, 1.5, 0), (-24.2, 9.0, 1) })
            {
                var m = new ToyMesh();
                m.Lathe(new Vector3(0, 0.52f, -0.5f), k == 0 ? C.Brown : C.Dark, new[] { (0f, 0f), (0.17f, 0.06f), (0.19f, 0.5f), (0.23f, 0.85f), (0.1f, 1f) }, 10, Quaternion.Euler(90, 0, 0));
                m.Ball(new Vector3(0, 0.75f, 0.52f), 0.19f, k == 0 ? C.Brown : C.Dark).Box(new Vector3(0, 0.68f, 0.74f), new Vector3(0.18f, 0.15f, 0.26f), k == 0 ? C.Tan : C.Brown).Ball(new Vector3(0, 0.73f, 0.88f), 0.05f, C.Black);
                m.Box(new Vector3(0, 0.6f, 0.72f), new Vector3(0.15f, 0.04f, 0.22f), C.White);
                foreach (float s in new[] { -1f, 1f })
                {
                    m.Box(new Vector3(s * 0.13f, 0.95f, 0.46f), new Vector3(0.07f, 0.16f, 0.06f), C.Black).Ball(new Vector3(s * 0.09f, 0.82f, 0.68f), 0.035f, C.White);
                    foreach (float q in new[] { -0.38f, 0.28f })
                        m.Rod(new Vector3(s * 0.12f, 0.5f, q), new Vector3(s * 0.13f, 0.02f, q + 0.04f), 0.055f, k == 0 ? C.Brown : C.Dark, 6);
                }
                m.Lathe(new Vector3(0, 0.62f, 0.36f), C.Red, new[] { (0.2f, 0f), (0.2f, 0.07f) }, 10, Quaternion.Euler(90, 0, 0));
                _dogs.Add((m.Put(Root, "yard dog")!, V(x, z), k));
            }
            _fags = new Puffs(Root, _smokeM, 26);
        }

        /// <summary>Where someone heads when the klaxon goes: a few unhurried metres toward the nearer door, still out of the karts' way.</summary>
        Vec2 Stroll(Vec2 from, Vec2 a, Vec2 b)
        {
            var d = Vec2.Normalize((Vec2.Distance(from, a) < Vec2.Distance(from, b) ? a : b) - from);
            var to = from;
            foreach (var q in new[] { d, V(0, Math.Sign(d.Y == 0 ? 1 : d.Y)) })
            {
                to = from;
                for (int k = 0; k < 9; k++)
                {
                    var p = to + q * 0.6f;
                    if (RoadDist(p) < W * 0.5 + 3.1 || !InHall(p, -0.8) || ShortcutDist(p) < 4.0 || Array.Exists(Lumps, l => Math.Abs(p.X - l.X) < l.Sx * 0.5 + 0.35 && Math.Abs(p.Y - l.Z) < l.Sz * 0.5 + 0.35))
                        break;
                    to = p;
                }
                if (Vec2.Distance(to, from) > 1.5f)
                    break;
            }
            return to;
        }

        void PeopleFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            var e = T.Erupt;
            double c = e != null ? KaboomMotion.Into(e, t) : -1.0;
            // (they finish the cigarette first; they're back before it's over)
            float go = c < 0 || e == null ? 0f : (float)(ManorMotion.Smooth(1.4, 6.5, c) * (1.0 - ManorMotion.Smooth(e.Warn + e.On + 1.0, e.Warn + e.On + 6.0, c)));
            bool walking = go > 0.01f && go < 0.99f, back = e != null && c > e.Warn + e.On;
            KartHazard shell = T.Hazards.Find(h => h.Id == "test_shell")!, magnet = Magnet, ladle = T.Hazards.Find(h => h.Id == "ladle")!;
            var rams = T.Hazards.FindAll(h => h.Id == "press");
            bool boom = Active(shell, t, 0.8) || T.Hazards.Exists(h => h.Id == "rocket" && KaboomMotion.Since(h, t) >= 0 && KaboomMotion.Since(h, t) < 1.2);
            int fag = 0;
            foreach (var w in _staff)
            {
                float ph = w.K * 1.7f + w.Slot.Length;
                Vec2 at = w.At, face = w.Face;
                double y = w.Y;
                float lean = 0f, bob = 0.012f * Mathf.Sin(now * 2.1f + ph), arm = -8f + 6f * Mathf.Sin(now * 1.1f + ph), roll = 0f;
                if (w.Walks && go > 0.01f && Vec2.Distance(w.At, w.Door) > 0.3f)
                {
                    at = Vec2.Lerp(w.At, w.Door, go);
                    if (walking)
                    {
                        face = (w.Door - w.At) * (back ? -1f : 1f);
                        bob = 0.05f * Mathf.Abs(Mathf.Sin(now * 5f + ph));
                        roll = 3f * Mathf.Sin(now * 5f + ph);
                        arm = 24f * Mathf.Sin(now * 5f + ph);
                    }
                }
                switch (w.Pose)
                {
                    case Suit.Hammering:
                    {
                        float f = Mathf.Repeat((float)(t % 1000.0) / 1.35f + w.K * 0.27f, 1f);
                        arm = _alarm > 0.5f ? -20f : f < 0.2f ? Mathf.Lerp(-150f, -58f, f / 0.2f) : Mathf.Lerp(-58f, -150f, (f - 0.2f) / 0.8f);
                        lean = f < 0.3f ? 9f : 2f;
                        break;
                    }
                    case Suit.Lever:
                    {
                        bool pull = w.Slot == "ladle_man" ? ladle.At(t).S == KartHazardState.Active : w.Slot == "press_operator" && rams.Exists(h => h.At(t).S == KartHazardState.Active);
                        float sip = Mathf.Repeat(now * 0.16f + ph, 1f);
                        arm = pull ? -40f : sip < 0.35f ? -138f : -70f;
                        break;
                    }
                    case Suit.Paddle:
                    {
                        double s = KaboomMotion.Since(shell, t) + shell.On, d = KaboomMotion.ToHit(shell, t);
                        if (w.Slot == "tester")
                        {   // duck, then hold up a score
                            bool duck = d > 0 && d < 0.5 || Active(shell, t, 0.5);
                            y -= duck ? 0.75 : 0;
                            arm = !duck && s > 0.5 && s < 2.4 ? -168f : -12f;
                        }
                        else
                            arm = -100f - 45f * Mathf.Abs(Mathf.Sin(now * 5f + ph));   // (a foreman: faster!)
                        break;
                    }
                    case Suit.Shades: arm = -75f; lean = boom ? 13f * Mathf.Abs(Mathf.Sin(now * 5f)) : 0f; break;   // (they nod at anything that explodes)
                    case Suit.Fat: arm = boom ? -150f : -60f; break;
                    case Suit.Bandaged: arm = -30f; roll = 2.5f * Mathf.Sin(now * 1.7f); break;
                    case Suit.Smoking: arm = Mathf.Repeat(now * 0.12f + ph, 1f) < 0.25f ? -128f : -10f; break;
                    case Suit.Sleeping: lean = 8f + 3f * Mathf.Sin(now * 1.1f); break;
                }
                if (w.Slot == "sprayer")
                    arm = -80f + 14f * Mathf.Sin(now * 3f + ph);
                bool near = w.Hop && _karts.Exists(k => Vec2.DistanceSquared(k, at) < 30f);
                if (near)
                {   // (a step back, no more)
                    lean = -13f;
                    face = OnRoad(at) - at;
                }
                w.Body.localPosition = w.Y > 0.1 || w.Slot == "tester" ? U(at, y + bob) : L(at, 0.02 + bob);
                if (face.LengthSquared() > 1e-4f)
                    w.Body.localRotation = Along(face) * Quaternion.Euler(lean, 0, roll);
                if (w.Arm != null)
                    w.Arm.localRotation = Quaternion.Euler(arm, 0, 0);
                if ((w.Pose == Suit.Smoking || w.Pose == Suit.Fat) && fag < 13)
                    _smokers[fag++] = w.Body.localPosition + w.Body.localRotation * new Vector3(0.1f, 1.45f, 0.4f);
            }
            int n = fag;
            _fags!.Set(_mpb!, now, k => { if (k / 2 >= n) return default; float a = Cyc(now, 0.45f, k * 0.5f + Hh(k / 2, 171)); return (_smokers[k / 2] + new Vector3(0.1f * Mathf.Sin(a * 6f + k), 1.1f * a, 0), 0.06f + 0.2f * a, 0.8f * (1f - a), default); });
            // rats: to and fro; gone by the front door before the steel comes, back when it's cold
            float flee = c < 0 || e == null ? 0f : (float)(ManorMotion.Smooth(0.0, 2.6, c) * (1.0 - ManorMotion.Smooth(e.Warn + e.On + 3.0, e.Warn + e.On + 7.0, c)));
            foreach (var (tr, a, b, k) in _rats)
            {
                float f = Mathf.PingPong(now * 0.6f + k * 0.37f, 1f), hold = Mathf.Repeat(now * 0.21f + k * 0.31f, 1f) < 0.4f ? 0f : 1f;
                bool fwd = Mathf.Repeat(now * 0.6f + k * 0.37f, 2f) < 1f;
                var p = Vec2.Lerp(a, b, f);
                var to = V(18.9, 32.5 - k * 0.4);
                p = Vec2.Lerp(p, to, flee);
                Shown(tr, flee < 0.985f);
                tr.localPosition = L(p, 0.03 + 0.04 * hold * Mathf.Abs(Mathf.Sin(now * (Calm.On ? 6f : 20f) + k)));
                tr.localRotation = Along(flee > 0.01f ? to - a : fwd ? b - a : a - b);
            }
            foreach (var (tr, post, k) in _dogs)
            {   // at a kart, as far as the chain goes
                var want = post + V(Math.Cos(now * 0.4 + k), Math.Sin(now * 0.4 + k)) * 0.8f;
                float best = 14f;
                bool run = false;
                foreach (var q in _karts)
                    if (Vec2.Distance(q, post) < best)
                    {
                        best = Vec2.Distance(q, post);
                        want = post + Vec2.Normalize(q - post) * 2.6f;
                        run = true;
                    }
                var was = V(tr.localPosition.x, -tr.localPosition.z);
                var pos = Vec2.Lerp(was, want, 1f - Mathf.Exp(-(run ? 7f : 1.5f) * Time.deltaTime));
                if (Vec2.Distance(was, post) > 6f)
                    pos = want;
                var look = run ? want - post : pos - was;
                tr.localPosition = L(pos, run ? 0.12f * Mathf.Abs(Mathf.Sin(now * (Calm.On ? 6.5f : 13f))) : 0f);
                if (look.LengthSquared() > 1e-6f)
                    tr.localRotation = Quaternion.Slerp(tr.localRotation, Along(look), 1f - Mathf.Exp(-9f * Time.deltaTime)) ;
            }
        }

        readonly Vector3[] _smokers = new Vector3[13];

        static bool Active(KartHazard h, double t, double secs) { var (s, u) = h.At(t); return s == KartHazardState.Active && u * h.On < secs; }

        // ------------------------------------------------------------------ the pictures on the walls

        /// <summary>A painted picture in an iron frame, w x h m, its middle at p, looking `face`.</summary>
        void Poster(string art, double x, double y, double z, Vec2 face, double w, double h)
        {
            var p = Q(x, y, z);
            var f = Along(face);
            _fab.Box(_iron, p - f * Vector3.forward * 0.06f, new Vector3((float)w + 0.3f, (float)h + 0.3f, 0.12f), f);
            WallPicture(art, V3(x, y, z) + V3(face.X * 0.03, 0, face.Y * 0.03), face, w, h);
        }

        void Signs()
        {
            // the rules, where nobody keeps them
            Poster("pb_works_smoke", -8.85, 5.4, 21, V(1, 0), 4.0, 2.5);
            Poster("pb_works_hat", -8.85, 5.4, -15, V(1, 0), 4.0, 2.5);
            Poster("pb_works_smoke", 17.5, 6.6, -30, V(1, 0), 3.4, 2.1);
            Poster("pb_works_hand", PressX - PressLeg + 0.85, 5.2, -2.6, V(1, 0), 2.6, 1.6);
            Poster("pb_works_hand", 9.9, 5.0, 26, V(-1, 0), 4.0, 2.5);
            Poster("pb_works_smoke", 65.1, 5.0, -21, V(-1, 0), 4.0, 2.5);
            Poster("pb_works_exit", 65.1, 5.0, 8, V(-1, 0), 4.0, 2.5);
            Poster("pb_works_hat", 40.75, 3.3, -50.85, V(0, 1), 3.6, 2.25);
            Poster("pb_works_smoke", 42, 7.0, 29.2, V(0, -1), 4.0, 2.5);
            // the accident board, by the start, always back at nought; the chart; the founder and his boys
            Poster("pb_works_days", 9.85, 6.6, 15.8, V(-1, 0), 5.6, 3.5);
            Poster("pb_works_chart", 56, 17.5, 33.4, V(0, -1), 9.6, 6.0);
            Poster("pb_works_family", 0, 24.5, -69.4, V(0, 1), 14.4, 9.0);
            Poster("pb_works_family", 56, 24.0, -69.4, V(0, 1), 9.6, 6.0);
            // in the tower: he wants you, twelve metres high
            {
                double a = -1.75;
                Vec2 w = OnTower(a, 33.2), look = Vec2.Normalize(Tower - w);
                Poster("pb_works_want", w.X, 21.0, w.Y, look, 9.0, 12.0);
                double a2 = 0.35;
                Vec2 w2 = OnTower(a2, 33.6), look2 = Vec2.Normalize(Tower - w2);
                Poster("pb_works_hat", w2.X, 15.5, w2.Y, look2, 8.0, 5.0);
            }
            // outside: the family again over the dispatch door, and the score at the proving ground
            Poster("pb_works_family", 0, 21.5, 35.7, V(0, 1), 16.0, 10.0);
            Vec2 b = V(-11, 73), f = Vec2.Normalize(V(-26, 53) - b), r = new Vec2(-f.Y, f.X);
            foreach (float s in new[] { -4.4f, 4.4f })
                _fab.Beam(_steel, L(b + r * s - f * 0.4f, -0.5), U(b + r * s - f * 0.4f, 10.5), 0.4f);
            Poster("pb_works_score", b.X, 7.4, b.Y, f, 13.6, 8.5);
            _fab.Commit(Root, "frames");
        }
    }
}
