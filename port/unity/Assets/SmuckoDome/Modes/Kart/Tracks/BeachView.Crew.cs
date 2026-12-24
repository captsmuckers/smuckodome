using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Who's at Sunny Boardwalk on the last night: grown men and women who've had a few, and the staff, who've had enough. STAND-INS at Core's
    /// sizes, by slot: to put a model in, change what <see cref="Rig"/> makes for that slot's id and leave the rest (a <see cref="Soul"/> is moved only by its own
    /// transform, its head and its two arms).
    /// </summary>
    public sealed partial class BeachView
    {
        enum Who { Drinker, Lady, Staff, Crooner, Player, Teller, Angler, Fitter, Waiter }

        sealed class Soul
        {
            public string Slot = "";
            public int K;
            public Transform Body = null!;
            public Transform? Head, ArmL, ArmR;
            public Vec2 At;
            public Vector3 Home;
            public Quaternion Face = Quaternion.identity;
            public float Near;
            public bool Sit;
        }

        readonly List<Soul> _souls = new List<Soul>();
        readonly List<Vec2> _karts = new List<Vec2>();
        readonly Dictionary<(Who, int, bool), Action<PaintMesh>[]> _looks = new Dictionary<(Who, int, bool), Action<PaintMesh>[]>();
        readonly Dictionary<(Who, int, bool), Mesh?[]> _figures = new Dictionary<(Who, int, bool), Mesh?[]>();

        static readonly Color[] Burnt = { C3(0.95, 0.5, 0.42), C3(0.93, 0.6, 0.48), C3(0.72, 0.42, 0.3), C3(0.9, 0.42, 0.36), C3(0.48, 0.3, 0.22) };

        /// <summary>One person for a slot: THE place to swap a stand-in for a model. Feet at the origin, looking along +z, about 1.8 m; sitting: the seat's 0.46 m up.</summary>
        Soul Rig(string slot, int k, Who who, bool sit, Transform? parent = null)
        {
            var s = new Soul { Slot = slot, K = k, Body = Node(slot, parent), Sit = sit };
            _souls.Add(s);
            var key = (who, who == Who.Drinker || who == Who.Lady ? k % 6 : who == Who.Player ? k % 3 : 0, sit);
            if (!_figures.TryGetValue(key, out var m))
                _figures[key] = m = Figure(key.Item1, key.Item2, sit);
            Transform Part(string n, Vector3 at, int q)
            {
                var t = Node(n, s.Body);
                t.localPosition = at;
                RockMesh.Put(t, n, m[q]!, _folkM!, q < 1);
                return t;
            }
            float drop = sit ? 0.36f : 0f;
            RockMesh.Put(s.Body, slot, m[0]!, _folkM!, true);
            s.Head = Part("head", new Vector3(0, 1.42f - drop, 0), 1);
            s.ArmL = Part("arm", new Vector3(-0.25f, 1.32f - drop, 0), 2);
            s.ArmR = Part("arm", new Vector3(0.25f, 1.32f - drop, 0), 3);
            return s;
        }

        Material? _folkM;

        /// <summary>Body, head, left arm, right arm.</summary>
        Mesh?[] Figure(Who who, int seed, bool sit)
        {
            float H(int k) => Hs(seed, k, 301 + (int)who);
            var skin = Burnt[(int)(H(1) * 4.99f)];
            Color top, legs, hair = new[] { C3(0.2, 0.14, 0.12), C3(0.5, 0.3, 0.16), C3(0.85, 0.66, 0.36), C3(0.75, 0.72, 0.7) }[(int)(H(2) * 3.99f)];
            bool belly = who == Who.Drinker && H(3) < 0.6f, sleeves = true;
            switch (who)
            {
                case Who.Drinker: top = new[] { WhiteP, Teal, Coral, Butter, Navy, Rose }[seed % 6]; legs = new[] { C3(0.72, 0.62, 0.46), Navy, C3(0.55, 0.2, 0.2) }[(int)(H(4) * 2.99f)]; sleeves = H(5) < 0.5f; break;
                case Who.Lady: top = new[] { Coral, Mint, Butter, Sky_, Rose, WhiteP }[seed % 6]; legs = top * 0.9f; sleeves = false; break;
                case Who.Crooner: top = C3(1.0, 0.72, 0.2); legs = C3(0.1, 0.08, 0.12); skin = C3(0.86, 0.6, 0.48); hair = C3(0.08, 0.06, 0.1); break;
                case Who.Player: top = C3(0.62, 0.12, 0.14); legs = C3(0.1, 0.08, 0.12); break;
                case Who.Teller: top = C3(0.4, 0.16, 0.46); legs = top; skin = C3(0.8, 0.56, 0.42); break;
                case Who.Angler: top = C3(0.42, 0.44, 0.28); legs = C3(0.26, 0.3, 0.3); break;
                case Who.Fitter: top = C3(0.2, 0.32, 0.5); legs = top; break;
                case Who.Waiter: top = WhiteP; legs = C3(0.14, 0.13, 0.18); break;
                default: top = WhiteP; legs = Navy; break;
            }
            Mesh? Done(PaintMesh m, string n)
            {
                var g = m.Commit(Root, n, false);
                if (g == null) return null;
                _folkM = g.GetComponent<MeshRenderer>().sharedMaterial;
                var mesh = g.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(g);
                return mesh;
            }
            float d = sit ? 0.36f : 0f;
            var b = new PaintMesh();
            b.At(Matrix4x4.identity);
            var shoe = who == Who.Drinker || who == Who.Lady ? C3(0.7, 0.45, 0.28) : C3(0.12, 0.1, 0.1);
            bool shorts = who == Who.Drinker;
            // legs
            foreach (float x in new[] { -0.11f, 0.11f })
            {
                if (sit)
                {
                    b.Bar(new Vector3(x, 0.5f, 0), new Vector3(x * 1.3f, 0.52f, 0.42f), 0.115f, 0.1f, legs, 8);
                    b.Bar(new Vector3(x * 1.3f, 0.52f, 0.42f), new Vector3(x * 1.3f, 0.08f, 0.46f), 0.08f, 0.06f, shorts || who == Who.Lady ? skin : legs, 7);
                    b.Ball(new Vector3(x * 1.3f, 0.05f, 0.53f), new Vector3(0.075f, 0.06f, 0.15f), shoe, 7, 5);
                }
                else
                {
                    b.Bar(new Vector3(x, 0.88f, 0), new Vector3(x * 1.1f, 0.46f, 0), 0.125f, 0.1f, legs, 8);
                    b.Bar(new Vector3(x * 1.1f, 0.48f, 0), new Vector3(x * 1.15f, 0.07f, 0), 0.075f, 0.055f, shorts || who == Who.Lady ? skin : legs, 7);
                    b.Ball(new Vector3(x * 1.15f, 0.05f, 0.05f), new Vector3(0.075f, 0.06f, 0.15f), shoe, 7, 5);
                }
            }
            if ((who == Who.Lady || who == Who.Teller) && !sit)
                b.Bar(new Vector3(0, 0.34f, 0), new Vector3(0, 0.95f, 0), 0.36f, 0.2f, top, 12);
            // the body: hips, a waist or a belly, shoulders
            float w = belly ? 0.29f : who == Who.Lady ? 0.18f : 0.22f;
            var prof = new[] { (0.0f, 0.84f), (0.2f, 0.86f), (w, 1.0f), (belly ? 0.27f : 0.215f, 1.16f), (0.225f, 1.3f), (0.11f, 1.4f), (0.06f, 1.44f) };
            b.Skin(12, prof.Length, (i, j) => { float a = i * Mathf.PI / 6f; var (r, y) = prof[j]; return new Vector3(Mathf.Cos(a) * r * 1.08f, y - d, Mathf.Sin(a) * r * 0.82f + (belly && j == 2 ? 0.07f : 0f)); },
                (i, j) => j == 0 ? legs : who == Who.Drinker && seed % 3 == 1 && j % 2 == 0 ? WhiteP : who == Who.Crooner && (i == 2 || i == 3) ? C3(0.95, 0.93, 0.9) : top, j => new Vector3(0, prof[j].Item2 - d, 0));
            if (who == Who.Crooner)
            {
                b.Box(new Vector3(0, 1.33f - d, 0.2f), new Vector3(0.18f, 0.07f, 0.05f), C3(0.1, 0.06, 0.1), true);
                foreach (float x in new[] { -0.09f, 0.09f })
                    b.Box(new Vector3(x, 1.18f - d, 0.175f), new Vector3(0.08f, 0.32f, 0.04f), C3(0.1, 0.06, 0.1), true);
            }
            if (who == Who.Waiter)
                b.Box(new Vector3(0, 0.8f - d, 0.19f), new Vector3(0.4f, 0.55f, 0.04f), WhiteP * 0.96f, true);
            if (who == Who.Drinker && seed % 6 == 3)   // (braces)
                foreach (float x in new[] { -0.1f, 0.1f })
                    b.Box(new Vector3(x, 1.12f - d, 0.19f), new Vector3(0.04f, 0.42f, 0.03f), Coral, true);
            // the head, on its own neck
            var h = new PaintMesh();
            h.At(Matrix4x4.identity);
            h.Bar(new Vector3(0, -0.06f, 0), new Vector3(0, 0.08f, 0), 0.07f, 0.065f, skin, 7);
            h.Ball(new Vector3(0, 0.2f, 0), new Vector3(0.155f, 0.19f, 0.165f), skin, 12, 9);
            h.Ball(new Vector3(0, 0.18f, 0.165f), new Vector3(0.036f, 0.04f, 0.04f), Color.Lerp(skin, C3(0.9, 0.25, 0.2), 0.5f), 7, 5);
            foreach (float x in new[] { -0.058f, 0.058f })
            {
                if (who == Who.Drinker && seed % 2 == 0 || who == Who.Lady && seed % 3 == 0)
                    h.Ball(new Vector3(x, 0.235f, 0.148f), new Vector3(0.05f, 0.036f, 0.022f), C3(0.08, 0.07, 0.1), 8, 5);
                else
                {
                    h.Ball(new Vector3(x, 0.235f, 0.14f), new Vector3(0.032f, 0.026f, 0.018f), Color.white, 7, 5);
                    h.Ball(new Vector3(x, 0.23f, 0.155f), new Vector3(0.013f, 0.015f, 0.01f), C3(0.08, 0.05, 0.05), 5, 4);
                    h.Ball(new Vector3(x, 0.252f, 0.146f), new Vector3(0.036f, 0.014f, 0.02f), skin * 0.9f, 6, 4);   // (heavy lids)
                }
                h.Ball(new Vector3(x * 2.65f, 0.2f, 0), new Vector3(0.025f, 0.045f, 0.03f), skin, 6, 4);
            }
            h.Box(new Vector3(0, 0.1f, 0.142f), new Vector3(0.09f, 0.018f, 0.02f), who == Who.Lady || who == Who.Teller ? C3(0.8, 0.1, 0.14) : skin * 0.6f, true);
            if (who == Who.Drinker && H(7) < 0.45f || who == Who.Crooner || who == Who.Fitter)
                h.Box(new Vector3(0, 0.135f, 0.158f), new Vector3(0.12f, 0.03f, 0.03f), hair, true);
            // hair and hats
            void Hair(float back) => h.Ball(new Vector3(0, 0.24f, -0.02f - back), new Vector3(0.166f, 0.172f, 0.165f), hair, 12, 7, (i, j) => hair);
            switch (who)
            {
                case Who.Drinker:
                    if (seed % 3 == 0)   // a knotted handkerchief
                    {
                        h.Ball(new Vector3(0, 0.3f, 0), new Vector3(0.165f, 0.115f, 0.17f), WhiteP, 12, 6);
                        for (int k = 0; k < 4; k++)
                            h.Ball(new Vector3(k < 2 ? -0.14f : 0.14f, 0.31f, k % 2 == 0 ? 0.11f : -0.11f), Vector3.one * 0.035f, WhiteP, 6, 4);
                    }
                    else if (seed % 3 == 1)   // straw
                    {
                        h.Bar(new Vector3(0, 0.29f, 0), new Vector3(0, 0.31f, 0), 0.33f, 0.32f, C3(0.9, 0.7, 0.4), 14, true);
                        h.Bar(new Vector3(0, 0.3f, 0), new Vector3(0, 0.42f, 0), 0.17f, 0.14f, C3(0.9, 0.7, 0.4), 12, true);
                        h.Bar(new Vector3(0, 0.31f, 0), new Vector3(0, 0.345f, 0), 0.175f, Coral, 12);
                    }
                    else   // what's left of his hair
                        h.Ball(new Vector3(0, 0.2f, -0.03f), new Vector3(0.17f, 0.12f, 0.155f), hair, 10, 5);
                    break;
                case Who.Lady:
                    Hair(0.02f);
                    if (seed % 2 == 0)
                    {
                        h.Bar(new Vector3(0, 0.3f, 0), new Vector3(0, 0.33f, 0), 0.4f, 0.36f, seed % 4 == 0 ? WhiteP : Butter, 16, true);
                        h.Ball(new Vector3(0, 0.33f, 0), new Vector3(0.18f, 0.12f, 0.18f), seed % 4 == 0 ? WhiteP : Butter, 12, 6);
                    }
                    else
                        h.Ball(new Vector3(0, 0.4f, -0.05f), new Vector3(0.13f, 0.13f, 0.13f), hair, 9, 6);   // (a beehive that has settled)
                    break;
                case Who.Crooner: Hair(0.0f); h.Ball(new Vector3(0.03f, 0.37f, 0.08f), new Vector3(0.12f, 0.07f, 0.11f), hair, 9, 6); break;
                case Who.Teller:
                    h.Ball(new Vector3(0, 0.26f, -0.02f), new Vector3(0.18f, 0.17f, 0.18f), Coral, 12, 7);
                    foreach (float x in new[] { -0.17f, 0.17f })
                        h.Bar(new Vector3(x, 0.13f, 0.02f), new Vector3(x, 0.06f, 0.02f), 0.04f, C3(1.0, 0.75, 0.25), 8);
                    break;
                case Who.Angler:
                    h.Bar(new Vector3(0, 0.28f, 0), new Vector3(0, 0.26f, 0), 0.16f, 0.29f, C3(0.32, 0.36, 0.24), 12);
                    h.Ball(new Vector3(0, 0.3f, 0), new Vector3(0.17f, 0.12f, 0.17f), C3(0.32, 0.36, 0.24), 12, 6);
                    break;
                default:
                    Hair(0.01f);
                    h.Bar(new Vector3(0, 0.29f, 0), new Vector3(0, 0.38f, 0), 0.17f, 0.18f, who == Who.Waiter ? WhiteP : who == Who.Fitter ? C3(0.18, 0.28, 0.44) : Coral, 12, true);
                    break;
            }
            // the arms, hanging from the shoulder; what they hold is in the right one
            PaintMesh Arm(bool right)
            {
                var m = new PaintMesh();
                m.At(Matrix4x4.identity);
                m.Ball(Vector3.zero, new Vector3(0.085f, 0.085f, 0.085f), top, 8, 5);
                m.Bar(Vector3.zero, new Vector3(0, -0.28f, 0.02f), 0.068f, 0.056f, sleeves ? top : skin, 7);
                m.Bar(new Vector3(0, -0.27f, 0.02f), new Vector3(0, -0.52f, 0.08f), 0.054f, 0.045f, sleeves && who != Who.Drinker ? top : skin, 7);
                m.Ball(new Vector3(0, -0.57f, 0.09f), new Vector3(0.055f, 0.065f, 0.055f), skin, 7, 5);
                if (!right)
                    return m;
                var hand = new Vector3(0, -0.58f, 0.14f);
                switch (who)
                {
                    case Who.Drinker:   // a pint (held level when the arm's straight out in front)
                        m.Bar(hand + new Vector3(0, -0.1f, 0.02f), hand + new Vector3(0, 0.0f, 0.2f) * 0f + new Vector3(0, -0.1f, 0.24f), 0.06f, 0.075f, C3(0.96, 0.62, 0.14), 9);
                        m.Ball(hand + new Vector3(0, -0.1f, 0.25f), new Vector3(0.085f, 0.085f, 0.04f), WhiteP, 8, 5);
                        break;
                    case Who.Lady:
                        m.Bar(hand + new Vector3(0, -0.06f, 0), hand + new Vector3(0, -0.06f, 0.1f), 0.012f, WhiteP, 4);
                        m.Bar(hand + new Vector3(0, -0.06f, 0.1f), hand + new Vector3(0, -0.06f, 0.2f), 0.02f, 0.09f, PinkB * 0.9f, 9);
                        break;
                    case Who.Crooner:
                        m.Bar(hand + new Vector3(0, -0.02f, -0.08f), hand + new Vector3(0, -0.02f, 0.1f), 0.022f, C3(0.2, 0.2, 0.22), 7);
                        m.Ball(hand + new Vector3(0, -0.02f, 0.13f), new Vector3(0.05f, 0.05f, 0.055f), C3(0.75, 0.75, 0.78), 9, 6);
                        break;
                    case Who.Fitter:
                        m.Bar(hand + new Vector3(0, 0.05f, 0), hand + new Vector3(0, -0.4f, 0.04f), 0.025f, C3(0.72, 0.72, 0.75), 6);
                        m.Box(hand + new Vector3(0, -0.44f, 0.04f), new Vector3(0.14f, 0.12f, 0.05f), C3(0.72, 0.72, 0.75), true);
                        break;
                }
                return m;
            }
            return new[] { Done(b, "body"), Done(h, "head"), Done(Arm(false), "arm"), Done(Arm(true), "arm") };
        }

        Soul Stand(string slot, int k, Who who, Vec2 p, double y, Vec2 face, bool sit = false)
        {
            var s = Rig(slot, k, who, sit);
            s.At = p;
            s.Home = U(p, y);
            s.Face = Along(face);
            s.Body.localPosition = s.Home;
            s.Body.localRotation = s.Face;
            return s;
        }

        readonly List<(Transform T, Transform L, Transform R, int K, Vector3 Perch)> _gulls = new List<(Transform, Transform, Transform, int, Vector3)>();
        Soul? _waiter, _fitter, _teller, _crooner;
        Transform? _tray;
        readonly List<Soul> _riders = new List<Soul>();

        int Count(string slot) => T.Slots.Find(s => s.Id == slot)!.Count;

        void Crew()
        {
            var rnd = new System.Random(1958);
            // round the bar
            for (int k = 0; k < Count("drinker") && k < _seats.Count; k++)
            {
                var (p, y, f, sit) = _seats[k * 7 % _seats.Count];
                Stand("drinker", k, k % 3 == 1 ? Who.Lady : Who.Drinker, p, y + (sit && y > 0.3 ? 0.32 : 0.0), f, sit);
            }
            for (int k = 0; k < Count("sunbather") && k < _beds.Count; k++)
            {
                var (p, y, f) = _beds[(k * 5 + 1) % _beds.Count];
                var s = Rig("sunbather", k, k % 3 == 2 ? Who.Lady : Who.Drinker, true);
                s.At = p;
                s.Home = U(p, y + 0.02);
                s.Face = Along(f) * Quaternion.Euler(-28, 0, 0);
                s.Body.localPosition = s.Home;
                s.Body.localRotation = s.Face;
                s.ArmL!.localRotation = Quaternion.Euler(-12, 0, 14);
                s.ArmR!.localRotation = Quaternion.Euler(-18, 0, -14);
                s.Head!.localRotation = Quaternion.Euler(18, 0, 6f * (Hs(k, 1, 311) - 0.5f) * 4f);
            }
            // on the bandstand: him, and three who've stopped listening
            var c = BeachTrack.Bandstand;
            _crooner = Stand("crooner", 0, Who.Crooner, c + V(3.0, 0), 1.14, V(1, 0));
            Stand("player", 0, Who.Player, c + V(-0.6, 2.4), 1.14, V(1, -0.2));
            Stand("player", 1, Who.Player, c + V(-1.6, -2.0), 1.14, V(1, 0.3), true);
            Stand("player", 2, Who.Player, c + V(-2.8, 0.6), 1.14, V(1, 0), true);
            var m = new PaintMesh();
            m.At(U(c + V(0.1, 2.5), 1.14), Way(V(1, -0.2)));   // the double bass
            m.Ball(new Vector3(0, 0.55f, 0.12f), new Vector3(0.36f, 0.42f, 0.16f), C3(0.5, 0.24, 0.12), 14, 8);
            m.Ball(new Vector3(0, 1.05f, 0.12f), new Vector3(0.27f, 0.32f, 0.14f), C3(0.5, 0.24, 0.12), 14, 8);
            m.Bar(new Vector3(0, 1.2f, 0.18f), new Vector3(0, 2.05f, 0.16f), 0.04f, C3(0.2, 0.12, 0.1));
            m.At(U(c + V(-0.7, -1.7), 1.14), Way(V(1, 0.3)));   // an upright piano, a glass on it
            m.Box(new Vector3(0, 0.6f, 0.1f), new Vector3(1.5f, 1.2f, 0.5f), C3(0.26, 0.14, 0.1));
            m.Box(new Vector3(0, 0.72f, -0.24f), new Vector3(1.4f, 0.08f, 0.28f), WhiteP, true);
            m.Bar(new Vector3(0.5f, 1.2f, 0.1f), new Vector3(0.5f, 1.42f, 0.1f), 0.07f, C3(0.95, 0.62, 0.14), 8);
            m.At(U(c + V(-2.0, 0.6), 1.14), Way(V(1, 0)));   // drums
            m.Bar(new Vector3(0, 0.42f, -0.2f), new Vector3(0, 0.42f, 0.2f), 0.42f, 0.42f, C3(0.95, 0.68, 0.22), 16, true);
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                m.Bar(new Vector3(x, 0.55f, -0.2f), new Vector3(x, 0.75f, -0.2f), 0.22f, 0.22f, C3(0.62, 0.12, 0.14), 12, true);
                m.Bar(new Vector3(x * 1.7f, 1.05f, -0.1f), new Vector3(x * 1.7f, 1.07f, -0.1f), 0.28f, 0.02f, C3(0.95, 0.75, 0.3), 14);
                m.Bar(new Vector3(x * 1.7f, 0, -0.1f), new Vector3(x * 1.7f, 1.05f, -0.1f), 0.02f, C3(0.6, 0.6, 0.62), 5);
            }
            m.At(U(c + V(3.5, 0), 1.14), Quaternion.identity);
            m.Bar(Vector3.zero, new Vector3(0, 1.35f, 0), 0.02f, C3(0.7, 0.7, 0.72), 5);
            m.Commit(Root, "the band");
            for (int k = 0; k < 3; k++)
                Stand("audience", k, k == 1 ? Who.Lady : Who.Drinker, V(-11.0 + 0.02 * k, -23.0 + 3.1 * k), 0.0, V(-1, 0), true).Head!.localRotation = Quaternion.Euler(38, 0, 12);
            // the promenade: couples on the pavement, leaning on the rail
            for (int k = 0; k < 22; k++)
            {
                double z = 58 - 6.6 * k + 2.0 * Hs(k, 1, 312);
                if (Math.Abs(z) < 3 || Math.Abs(z + 44.4) < 3.5)
                    continue;
                bool rail = k % 3 == 0;
                Stand("stroller", k, k % 2 == 0 ? Who.Lady : Who.Drinker, V(rail ? -9.95 : -11.0 - 2.2 * Hs(k, 2, 312), z), 0.0, rail ? V(1, 0.3 * (Hs(k, 3, 312) - 0.5)) : Vec2.Normalize(V(0.9, Hs(k, 3, 312) < 0.5f ? 1 : -1)));
            }
            // the ice cream man, his spot by the rail
            var ice = Haz("ice_cream");
            _waiter = Stand("ice_cream_man", 0, Who.Waiter, V(10.15, ice.A.Y), 0.0, V(-1, 0));
            _tray = Node("tray");
            var tm = new PaintMesh();
            tm.At(Matrix4x4.identity);
            tm.Box(Vector3.zero, new Vector3(0.95f, 0.05f, 0.6f), C3(0.95, 0.68, 0.22), true);
            for (int k = 0; k < 12; k++)
                Cone(tm, new Vector3(-0.36f + 0.24f * (k % 4), 0.02f, -0.2f + 0.2f * (k / 4)), k);
            tm.Commit(_tray, "tray");
            // the fortune teller
            var (bp, bf, _) = _booths[0];
            _teller = Stand("fortune_teller", 0, Who.Teller, bp - bf * 0.1f, 0.0, bf);
            // the anglers: along the pier's landward rail
            for (int k = 0; k < Count("angler"); k++)
            {
                double s = SPier + 28 + 15.5 * k, lat = k == 2 ? -10.6 : 10.6;
                var p = LineAt(s, lat);
                Vec2 o = Vec2.Normalize(p - LineAt(s, 0));
                _fab.Box(_oldWood, U(p + o * 0.2f, -0.09), new Vector3(2.0f, 0.18f, 1.8f), Along(o));
                _fab.Beam(Painted(WhiteP), U(p, -0.1), U(p - o * 0.6f, -1.0), 0.12f);
                var a = Stand("angler", k, Who.Angler, p, 0.0, o);
                a.ArmL!.localRotation = Quaternion.Euler(-62, 14, 0);
                a.ArmR!.localRotation = Quaternion.Euler(-70, -14, 0);
                var rod = new PaintMesh();
                rod.At(U(p, 0), Way(o));
                Vector3 tip = new Vector3(0, 3.1f, 3.6f);
                rod.Bar(new Vector3(0, 0.95f, 0.3f), tip, 0.03f, 0.012f, C3(0.4, 0.26, 0.16), 5);
                rod.Bar(tip, new Vector3(0, -0.7f, 4.2f), 0.008f, WhiteP, 3);
                rod.Bar(new Vector3(0.75f, 0, 0.1f), new Vector3(0.75f, 0.4f, 0.1f), 0.17f, 0.22f, Coral, 10);
                if (k == 3)   // (he hasn't looked at what he's caught: a fin as big as he is)
                    rod.Quad(new Vector3(0, -0.8f, 3.7f), new Vector3(0, -0.8f, 5.1f), new Vector3(0, 0.55f, 4.4f), new Vector3(0, 0.55f, 4.4f), Vector3.right, C3(0.3, 0.36, 0.44));
                rod.Commit(Root, "rod");
            }
            // the wheel's own man
            _fitter = Rig("wheel_man", 0, Who.Fitter, false);
            _fitter.Home = _leverAt;
            _fitter.Body.localPosition = _leverAt;
            // riders, two to each cabin that comes loose
            for (int k = 0; k < Count("wheel_rider"); k++)
            {
                var r = Rig("wheel_rider", k, k % 2 == 0 ? Who.Drinker : Who.Lady, true, _cabins[Loose[k / 2]]);
                r.Body.localPosition = new Vector3(0, -2.78f, k % 2 == 0 ? -0.62f : 0.62f);
                r.Body.localRotation = Quaternion.Euler(0, k % 2 == 0 ? 0 : 180, 0);
                r.ArmR!.localRotation = Quaternion.Euler(-95, 0, 0);
                _riders.Add(r);
            }
            // asleep in the chair-o-plane
            for (int k = 0; k < _swings.Count; k += 2)
            {
                var r = Rig("flyer", k, k % 4 == 0 ? Who.Drinker : Who.Lady, true, _swings[k]);
                r.Body.localPosition = new Vector3(0, -5.45f, 0);
                r.Body.localRotation = Quaternion.Euler(0, 90, 0);
                r.Head!.localRotation = Quaternion.Euler(34, 0, 18);
                r.ArmL!.localRotation = Quaternion.Euler(0, 0, -22);
                r.ArmR!.localRotation = Quaternion.Euler(0, 0, 22);
            }
            Gulls();
            _fab.Commit(Root, "crew things");
        }

        static void Cone(PaintMesh m, Vector3 at, int k)
        {
            m.Bar(at + Vector3.up * 0.0f, at + Vector3.up * 0.16f, 0.008f, 0.055f, C3(0.86, 0.6, 0.3), 7);
            m.Ball(at + Vector3.up * 0.2f, new Vector3(0.07f, 0.07f, 0.07f), new[] { C3(1.0, 0.93, 0.8), C3(1.0, 0.6, 0.68), C3(0.56, 0.34, 0.22), C3(0.62, 0.9, 0.7) }[k % 4], 8, 5);
        }

        void Gulls()
        {
            var body = new PaintMesh();
            body.At(Matrix4x4.identity);
            body.Ball(Vector3.zero, new Vector3(0.11f, 0.11f, 0.27f), WhiteP, 10, 7);
            body.Ball(new Vector3(0, 0.1f, 0.22f), new Vector3(0.075f, 0.075f, 0.085f), WhiteP, 9, 6);
            body.Bar(new Vector3(0, 0.09f, 0.29f), new Vector3(0, 0.06f, 0.42f), 0.028f, 0.008f, C3(1.0, 0.68, 0.12), 6);
            body.Box(new Vector3(0, 0.02f, -0.32f), new Vector3(0.14f, 0.02f, 0.16f), C3(0.6, 0.62, 0.66), true);
            foreach (float x in new[] { -0.05f, 0.05f })
            {
                body.Ball(new Vector3(x, 0.13f, 0.27f), Vector3.one * 0.015f, C3(0.05, 0.04, 0.05), 5, 4);
                body.Bar(new Vector3(x, -0.09f, 0), new Vector3(x, -0.22f, 0.02f), 0.011f, C3(1.0, 0.6, 0.15), 4);
            }
            PaintMesh Wing(float s)
            {
                var m = new PaintMesh();
                m.At(Matrix4x4.identity);
                m.Sheet(new Vector3(0, 0, 0.11f), new Vector3(0, 0, -0.12f), new Vector3(s * 0.42f, 0.05f, -0.1f), new Vector3(s * 0.42f, 0.05f, 0.09f), C3(0.68, 0.7, 0.74));
                m.Sheet(new Vector3(s * 0.42f, 0.05f, 0.09f), new Vector3(s * 0.42f, 0.05f, -0.1f), new Vector3(s * 0.8f, 0.0f, -0.12f), new Vector3(s * 0.78f, 0.0f, -0.04f), C3(0.3, 0.3, 0.34));
                return m;
            }
            var perches = new List<Vector3>();
            foreach (var r in _rails)
                if (r.K == Kind.Pier || r.K == Kind.Prom)
                    perches.Add(U(r.A, r.Y0 + 1.66));
            for (int k = 0; k < Count("gull"); k++)
            {
                var g = Node("gull");
                body.Commit(g, "gull", false);
                Transform l = Node("wing", g), rr = Node("wing", g);
                l.localPosition = new Vector3(-0.07f, 0.05f, 0.02f);
                rr.localPosition = new Vector3(0.07f, 0.05f, 0.02f);
                Wing(-1).Commit(l, "wing", false);
                Wing(1).Commit(rr, "wing", false);
                g.localScale = Vector3.one * 1.25f;
                _gulls.Add((g, l, rr, k, perches[(k * 37 + 5) % perches.Count]));
            }
        }

        // ------------------------------------------------------------------ every frame

        static void Turn(Transform? t, float x, float y = 0f, float z = 0f)
        {
            if (t != null)
                t.localRotation = Quaternion.Euler(x, y, z);
        }

        void CrewFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            var cam = Camera.main;
            Vector3 eye = cam != null ? Root.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            float dt = Time.deltaTime;
            foreach (var s in _souls)
            {
                bool own = s.Slot == "wheel_rider" || s.Slot == "flyer" || s.Slot == "sunbather";
                if (s.Slot != "wheel_rider" && s.Slot != "flyer")
                {
                    bool there = (s.Body.localPosition - eye).sqrMagnitude < (s.Body.gameObject.activeSelf ? 93f * 93f : 85f * 85f);   // (not in and out at the edge)
                    Shown(s.Body, there);
                    if (!there)
                        continue;
                }
                float ph = s.K * 1.7f;
                if (s.Slot == "flyer")
                    continue;
                if (s.Slot == "wheel_rider")
                {
                    Turn(s.ArmL, -120f + 18f * Mathf.Sin(now * 7f + ph), 0, 20);
                    Turn(s.Head, -8f + 9f * Mathf.Sin(now * 3f + ph), 12f * Mathf.Sin(now * 2f + ph));
                    continue;
                }
                if (own)
                    continue;
                bool near = _karts.Exists(k => Vec2.DistanceSquared(k, s.At) < 17f * 17f);
                s.Near = Mathf.MoveTowards(s.Near, near ? 1f : 0f, dt * 2.6f);
                switch (s.Slot)
                {
                    case "drinker": case "stroller":
                    {   // a sip now and then; glasses up for the karts
                        float sip = Mathf.Clamp01(Mathf.Sin(now * 0.55f + ph) * 4f - 3f);
                        Turn(s.ArmR, Mathf.Lerp(-82f - 38f * sip, -158f + 9f * Mathf.Sin(now * 9f + ph), s.Near), 0, -8f);
                        Turn(s.ArmL, Mathf.Lerp(-14f, -34f, s.Near), 0, 12f + 5f * Mathf.Sin(now * 1.2f + ph));
                        Turn(s.Head, -14f * s.Near - 16f * sip + 3f * Mathf.Sin(now * 0.9f + ph), 14f * Mathf.Sin(now * 0.4f + ph), 6f * Mathf.Sin(now * 0.8f + ph));
                        s.Body.localRotation = s.Face * Quaternion.Euler(0, 0, 3.5f * Mathf.Sin(Beat(s.Body, now, 0.8f + 1.8f * s.Near) + ph));
                        break;
                    }
                    case "crooner":
                        Turn(s.ArmR, -128f + 4f * Mathf.Sin(now * 1.1f), -24f);
                        Turn(s.ArmL, -54f + 34f * Mathf.Sin(now * 0.62f), 0, 38f + 24f * Mathf.Sin(now * 0.62f));
                        Turn(s.Head, -10f + 7f * Mathf.Sin(now * 1.24f), 10f * Mathf.Sin(now * 0.31f), 8f * Mathf.Sin(now * 0.62f));
                        s.Body.localRotation = s.Face * Quaternion.Euler(0, 0, 5f * Mathf.Sin(now * 1.24f));
                        break;
                    case "player":
                        Turn(s.ArmR, -58f + 16f * Mathf.Sin(now * 4.96f + ph));
                        Turn(s.ArmL, -62f + 14f * Mathf.Sin(now * 4.96f + ph + 1.6f));
                        Turn(s.Head, 16f + 4f * Mathf.Sin(now * 2.48f + ph));
                        break;
                    case "fortune_teller":   // no. No. No.
                        Turn(s.Head, 6f, (4f + 18f * s.Near) * Mathf.Sin(Beat(s.Body, now, 1f + 2.6f * s.Near)));
                        Turn(s.ArmL, -72f + 8f * Mathf.Sin(now * 1.3f), 0, 6f);
                        Turn(s.ArmR, -72f + 8f * Mathf.Sin(now * 1.3f + 2f), 0, -6f);
                        break;
                    case "angler":
                        Turn(s.Head, 8f, 24f * s.Near * Mathf.Sin(now * 0.7f + ph));
                        break;
                }
            }
            WaiterFrame(t, now);
            FitterFrame(t, now);
            // gulls: some on the rails until you come by, the rest going round
            for (int k = 0; k < _gulls.Count; k++)
            {
                var (g, l, r, id, perch) = _gulls[k];
                bool flies = id % 3 == 0;
                float up = flies ? 1f : 0f;
                Vector3 p;
                if (flies)
                {
                    float w = now * (0.16f + 0.05f * Hs(id, 1, 321)) + id * 2.1f, rad = 16f + 26f * Hs(id, 2, 321);
                    var mid = id % 2 == 0 ? P(150, 0, -10) : P(26, 0, 10);
                    p = mid + new Vector3(Mathf.Cos(w) * rad, 13f + 9f * Hs(id, 3, 321) + 1.5f * Mathf.Sin(now * 0.4f + id), Mathf.Sin(w) * rad);
                    g.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(w), 0, Mathf.Cos(w))) * Quaternion.Euler(0, 0, -20f);
                }
                else
                {
                    float d = 99f;
                    foreach (var q in _karts)
                        d = Mathf.Min(d, Vec2.Distance(q, V(perch.x, -perch.z)));
                    up = Mathf.Clamp01((9f - d) / 5f);
                    p = perch + new Vector3(0, 2.6f * up, 0) + new Vector3(Mathf.Sin(now + id), 0, Mathf.Cos(now + id)) * (1.2f * up);
                    g.localRotation = Quaternion.Euler(-6f, id * 77f + 25f * Mathf.Sin(now * 0.5f + id), 0);
                }
                g.localPosition = p;
                float flap = flies ? (Mathf.Repeat(now * 0.22f + id * 0.3f, 1f) < 0.35f ? 34f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f) + id) : 7f) : 46f * Mathf.Sin(now * (Calm.On ? 7.5f : 15f) + id);
                bool folded = !flies && up < 0.03f;
                l.localRotation = folded ? Quaternion.Euler(0, 70f, 24f) : Quaternion.Euler(0, 0, -flap);
                r.localRotation = folded ? Quaternion.Euler(0, -70f, -24f) : Quaternion.Euler(0, 0, flap);
            }
        }

        /// <summary>He walks up with a full tray, trips on the same board, and there it goes.</summary>
        void WaiterFrame(double t, float now)
        {
            if (_waiter == null || _tray == null)
                return;
            var h = Haz("ice_cream");
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0) c = h.Period - 0.01;
            float w = (float)h.Warn, walk = Mathf.SmoothStep(0f, 1f, (float)(c / (w - 0.5))), trip = Mathf.SmoothStep(0f, 1f, (float)((c - w + 0.5) / 0.3)) * (1f - Mathf.SmoothStep(0f, 1f, (float)((c - w - 1.0) / 0.8))),
                back = Mathf.SmoothStep(0f, 1f, (float)((c - h.Period + 2.4) / 1.6));
            float far = c < w + 2.0 ? 5.0f * (1f - walk) : 5.0f * back;
            _waiter.Body.localPosition = _waiter.Home + Vector3.right * (far + 0.25f);
            _waiter.Body.localRotation = (c > w + 2.4 && c < h.Period - 0.9 ? Quaternion.Euler(0, 180, 0) * _waiter.Face : _waiter.Face) * Quaternion.Euler(34f * trip, 0, 0);
            bool has = c < w - 0.42 || c > h.Period - 0.7;
            Turn(_waiter.ArmL, has ? -84f : trip > 0.1f ? -150f : -8f, 0, 6);
            Turn(_waiter.ArmR, has ? -84f : trip > 0.1f ? -150f : -8f, 0, -6);
            // the tray: in his hands, then through the air on to the spot, then the slick
            float fly = Mathf.Clamp01((float)((c - w + 0.42) / 0.42));
            Shown(_tray, has || fly < 1f && c < w);
            var hold = _waiter.Body.localPosition + _waiter.Body.localRotation * new Vector3(0, 1.32f, 0.62f);
            _tray.localPosition = fly > 0f && c < w ? Vector3.Lerp(hold, L(h.A, 0.1), fly) + Vector3.up * (4f * 1.1f * fly * (1f - fly)) : hold;
            _tray.localRotation = (fly > 0f && c < w ? Quaternion.Euler(0, 90, 0) * Quaternion.Euler(-400f * fly, 0, 0) : Quaternion.Euler(0, 90, 4f * Mathf.Sin(now * 5f)));
        }

        /// <summary>He's at the lever. The bolts go. He looks up; he looks at the spanner; he walks away, not fast.</summary>
        void FitterFrame(double t, float now)
        {
            if (_fitter == null)
                return;
            double c = KaboomMotion.Into(T.Erupt!, t);
            Vector3 d = (_leverTo - _leverAt).normalized;
            var toLever = Quaternion.LookRotation(-d);
            if (c < 0.0 || c > 31.0)
            {
                _fitter.Body.localPosition = _leverAt;
                _fitter.Body.localRotation = toLever;
                Turn(_fitter.ArmR, -70f + 8f * Mathf.Sin(now * 2f));
                Turn(_fitter.ArmL, -10f);
                Turn(_fitter.Head, 10f);
                return;
            }
            float up = Mathf.Clamp01((float)c * 3f) * (1f - Mathf.Clamp01(((float)c - 0.9f) * 4f)), look = Mathf.Clamp01(((float)c - 1.0f) * 4f) * (1f - Mathf.Clamp01(((float)c - 1.8f) * 4f));
            float away = Mathf.Clamp01(((float)c - 1.9f) / 5.5f) * (1f - Mathf.SmoothStep(0f, 1f, ((float)c - 24f) / 6f));
            bool walks = c > 1.9 && c < 7.4 || c > 24 && c < 30;
            _fitter.Body.localPosition = Vector3.Lerp(_leverAt, _leverTo, away) + Vector3.up * (walks ? 0.04f * Mathf.Abs(Mathf.Sin(now * 5f)) : 0f);
            _fitter.Body.localRotation = c < 1.9 ? toLever : c < 24 ? Quaternion.LookRotation(d) : toLever;
            Turn(_fitter.Head, -48f * up + 40f * look, 0);
            Turn(_fitter.ArmR, -96f * look + (walks ? 22f * Mathf.Sin(now * 5f) : 0f));
            Turn(_fitter.ArmL, walks ? -22f * Mathf.Sin(now * 5f) : -6f);
        }
    }
}
