using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Pirate Cove's people and beasts, on Core's named slots. They're STAND-INS (cartoon shapes at Core's sizes): to put a model in, change
    /// what <see cref="Rig"/> makes for that slot's id and leave the rest. A <see cref="Hand"/> is moved only by its own transform and its
    /// four limbs (any of which may be null). The kraken has its own file.
    /// </summary>
    public sealed partial class HarbourView
    {
        sealed class Hand
        {
            public string Slot = "";
            public int K;
            /// <summary>Feet at its origin, looking along +z.</summary>
            public Transform Body = null!;
            /// <summary>Joints at the shoulders and hips (a bird's wings: the arms).</summary>
            public Transform? ArmL, ArmR, LegL, LegR;
            /// <summary>Where it belongs and which way it looks there.</summary>
            public Vector3 Home;
            public Quaternion Face = Quaternion.identity;
            public Vec2 At;
            public float Busy;
        }

        enum Who { Pirate, Redcoat, Captain, Admiral, Wife, Ghost, Bones }

        readonly List<Hand> _hands = new List<Hand>();
        readonly Dictionary<(Who, int), Mesh[]> _figures = new Dictionary<(Who, int), Mesh[]>();
        readonly Dictionary<string, Mesh[]> _beastMesh = new Dictionary<string, Mesh[]>();
        Material? _ghostM;

        /// <summary>One person or animal for a slot: THE place to swap a stand-in for a model.</summary>
        Hand Rig(string slot, int k, Transform? parent = null)
        {
            var h = new Hand { Slot = slot, K = k, Body = Node(slot, parent) };
            _hands.Add(h);
            switch (slot)
            {
                case "gull": Winged(h, false); break;
                case "parrot": Winged(h, true); break;
                case "rat":
                    One(h, "rat", () => new ToyMesh().Lathe(new Vector3(0, 0.13f, -0.2f), C.Dark, new[] { (0f, 0f), (0.11f, 0.08f), (0.12f, 0.22f), (0.06f, 0.42f), (0f, 0.47f) }, 8, Quaternion.Euler(90, 0, 0)).Ball(new Vector3(-0.07f, 0.23f, 0.12f), 0.05f, C.Pink).Ball(new Vector3(0.07f, 0.23f, 0.12f), 0.05f, C.Pink)
                        .Ball(new Vector3(0.04f, 0.19f, 0.19f), 0.02f, C.Eye).Ball(new Vector3(-0.04f, 0.19f, 0.19f), 0.02f, C.Eye).Rod(new Vector3(0, 0.12f, -0.2f), new Vector3(0, 0.06f, -0.55f), 0.018f, C.Pink, 5));
                    h.Body.localScale = Vector3.one * 1.5f;
                    break;
                case "shark":
                    One(h, "shark", () => new ToyMesh().Lathe(new Vector3(0, -0.7f, -2f), C.Grey, new[] { (0f, 0f), (0.16f, 0.3f), (0.5f, 1.4f), (0.62f, 2.4f), (0.42f, 3.4f), (0f, 4f) }, 12, Quaternion.Euler(90, 0, 0), 0.85f).Lathe(new Vector3(0, -0.3f, 0.35f), C.Grey, new[] { (0.5f, 0f), (0.36f, 0.45f), (0.14f, 0.95f), (0f, 1.15f) }, 10, Quaternion.Euler(-24, 0, 0) * Quaternion.Euler(0, 90, 0), 0.16f)
                        .Lathe(new Vector3(0, -0.6f, -1.8f), C.Grey, new[] { (0.3f, 0f), (0.18f, 0.5f), (0f, 1.05f) }, 8, Quaternion.Euler(-30, 0, 0) * Quaternion.Euler(0, 90, 0), 0.2f));
                    break;
                case "redcoat": case "gunner": Person(h, Who.Redcoat, k); break;
                case "captain": Person(h, k == 0 ? Who.Captain : Who.Admiral, k); break;
                case "fishwife": Person(h, Who.Wife, k); break;
                case "ghost_crew": Person(h, Who.Ghost, k); break;
                case "hanged_skeleton": Person(h, Who.Bones, k); break;
                default: Person(h, Who.Pirate, (k * 3 + slot.Length) % 9); break;
            }
            return h;
        }

        void One(Hand h, string kind, Func<ToyMesh> make)
        {
            if (!_beastMesh.TryGetValue(kind, out var m))
                _beastMesh[kind] = m = new[] { make().Done(kind) };
            RockMesh.Put(h.Body, kind, m[0], ToyMesh.Mat, true);
        }

        /// <summary>A gull or a parrot: a body and two wings (0.9 to 1.2 m across).</summary>
        void Winged(Hand h, bool parrot)
        {
            string kind = parrot ? "parrot" + h.K % 3 : "gull";
            if (!_beastMesh.TryGetValue(kind, out var m))
            {
                C a = parrot ? new[] { C.Red, C.Green, C.Blue }[h.K % 3] : C.White, b = parrot ? new[] { C.Yellow, C.Red, C.Gold }[h.K % 3] : C.Grey, tip = parrot ? C.Blue : C.Dark;
                var body = new ToyMesh().Lathe(new Vector3(0, 0, -0.22f), a, new[] { (0f, 0f), (0.07f, 0.05f), (0.12f, 0.22f), (0.08f, 0.38f), (0f, 0.42f) }, 9, Quaternion.Euler(parrot ? 50 : 82, 0, 0)).Ball(new Vector3(0, parrot ? 0.3f : 0.07f, 0.2f), 0.095f, a)
                    .Lathe(new Vector3(0, parrot ? 0.31f : 0.06f, 0.27f), C.Yellow, new[] { (0.045f, 0f), (0f, 0.15f) }, 6, Quaternion.Euler(parrot ? 130 : 95, 0, 0)).Box(new Vector3(0, parrot ? -0.1f : 0.0f, -0.36f), new Vector3(0.09f, 0.02f, parrot ? 0.4f : 0.2f), tip, Quaternion.Euler(parrot ? 40 : 0, 0, 0));
                foreach (float x in new[] { -1f, 1f })
                    body.Ball(new Vector3(x * 0.06f, parrot ? 0.34f : 0.1f, 0.25f), 0.022f, C.Black);
                ToyMesh Wing(float x) => new ToyMesh().Box(new Vector3(x * 0.17f, 0, 0.02f), new Vector3(0.34f, 0.03f, 0.2f), b, Quaternion.Euler(0, x * 8f, 0)).Box(new Vector3(x * 0.44f, 0, -0.02f), new Vector3(0.3f, 0.025f, 0.14f), tip, Quaternion.Euler(0, x * 22f, 0));
                _beastMesh[kind] = m = new[] { body.Done(kind), Wing(-1f).Done(kind), Wing(1f).Done(kind) };
            }
            RockMesh.Put(h.Body, kind, m[0], ToyMesh.Mat, false);
            h.ArmL = Node("wing", h.Body);
            h.ArmR = Node("wing", h.Body);
            foreach (var (w, x, q) in new[] { (h.ArmL, -0.07f, 1), (h.ArmR, 0.07f, 2) })
            {
                w.localPosition = new Vector3(x, parrot ? 0.1f : 0.03f, 0);
                RockMesh.Put(w, "wing", m[q], ToyMesh.Mat, false);
            }
        }

        const float Shoulder = 1.3f, Hip = 0.78f;

        void Person(Hand h, Who who, int seed)
        {
            if (!_figures.TryGetValue((who, seed), out var m))
                _figures[(who, seed)] = m = Figure(who, seed);
            var mat = who == Who.Ghost ? _ghostM ??= Ghostly() : ToyMesh.Mat;
            RockMesh.Put(h.Body, h.Slot, m[0], mat, who != Who.Ghost);
            Transform Joint(string n, Vector3 at, int q)
            {
                var j = Node(n, h.Body);
                j.localPosition = at;
                RockMesh.Put(j, n, m[q], mat, false);
                return j;
            }
            h.ArmL = Joint("arm", new Vector3(-0.27f, Shoulder, 0), 1);
            h.ArmR = Joint("arm", new Vector3(0.27f, Shoulder, 0), 2);
            if (who != Who.Wife)
            {
                h.LegL = Joint("leg", new Vector3(-0.12f, Hip, 0), 3);
                h.LegR = Joint("leg", new Vector3(0.12f, Hip, 0), 4);
            }
        }

        static Material Ghostly()
        {
            var m = Mats.Unlit(new Color(0.28f, 1f, 0.66f, 0.5f), "cove_ghost", true);
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetFloat("_ZWrite", 1f);   // (you see its near side only, not every bone of it)
            return m;
        }

        /// <summary>Body, left arm, right arm, left leg, right leg: about 1.8 m, each limb hanging from its own joint.</summary>
        static Mesh[] Figure(Who who, int seed)
        {
            float H1(int k) => Hs(seed, k, 9701 + (int)who);
            var skin = new[] { C.Skin1, C.Skin2, C.Skin3 }[(int)(H1(1) * 2.99f)];
            if (who == Who.Bones)
            {
                var b = new ToyMesh();
                Skeleton(b, C.Cream, false);
                ToyMesh Bone(float len) => new ToyMesh().Rod(Vector3.zero, new Vector3(0, -len * 0.5f, 0), 0.035f, C.Cream, 6).Ball(new Vector3(0, -len * 0.5f, 0), 0.05f, C.Cream).Rod(new Vector3(0, -len * 0.5f, 0), new Vector3(0, -len, 0.04f), 0.03f, C.Cream, 6).Ball(new Vector3(0, -len, 0.05f), 0.06f, C.Cream);
                return new[] { b.Done("bones"), Bone(0.62f).Done("arm"), Bone(0.62f).Done("arm"), Bone(0.74f).Done("leg"), Bone(0.74f).Done("leg") };
            }
            var m = new ToyMesh();
            C coat, legs, sleeve;
            switch (who)
            {
                case Who.Redcoat: coat = C.Red; legs = C.White; break;
                case Who.Captain: coat = C.Wine; legs = C.Black; break;
                case Who.Admiral: coat = C.Navy; legs = C.White; break;
                case Who.Wife: coat = C.Teal; legs = C.Dark; break;
                default: coat = new[] { C.White, C.Beige, C.Red, C.Navy, C.Rust, C.Teal, C.Cream, C.Wine }[(int)(H1(2) * 7.99f)]; legs = new[] { C.Brown, C.Dark, C.Navy, C.Tan }[(int)(H1(3) * 3.99f)]; break;
            }
            sleeve = coat;
            bool fat = who == Who.Admiral || who == Who.Wife || who == Who.Pirate && H1(4) < 0.35f;
            float belly = fat ? 0.34f : 0.23f;
            m.Lathe(new Vector3(0, 0.66f, 0), coat, new[] { (0f, 0f), (belly * 0.95f, 0.04f), (belly, 0.25f), (0.27f, 0.55f), (0.17f, 0.68f), (0f, 0.72f) }, 12, null, 0.78f);
            if (who == Who.Pirate || who == Who.Ghost)
            {
                if (H1(5) < 0.55f)   // (a striped shirt)
                    for (int k = 0; k < 3; k++)
                        m.Lathe(new Vector3(0, 0.84f + 0.13f * k, 0), coat == C.White || coat == C.Cream || coat == C.Beige ? C.Red : C.Cream, new[] { (Mathf.Lerp(belly, 0.27f, k / 2f) * 1.03f, 0f), (Mathf.Lerp(belly, 0.27f, k / 2f) * 1.03f, 0.055f) }, 12, null, 0.79f);
                m.Lathe(new Vector3(0, 0.72f, 0), C.Gold, new[] { (belly * 1.05f, 0f), (belly * 1.05f, 0.07f) }, 12, null, 0.8f);
            }
            if (who == Who.Redcoat)
                foreach (float x in new[] { -1f, 1f })
                    m.Box(new Vector3(0, 1.05f, 0.2f), new Vector3(0.07f, 0.62f, 0.03f), C.White, Quaternion.Euler(-6, 0, x * 32f));
            if (who == Who.Captain || who == Who.Admiral)
            {   // (coat tails, gold down the front, epaulettes)
                m.Lathe(new Vector3(0, 0.25f, -0.02f), coat, new[] { (0.34f, 0f), (0.27f, 0.5f) }, 12, null, 0.8f);
                foreach (float x in new[] { -1f, 1f })
                {
                    m.Box(new Vector3(x * 0.09f, 1.0f, 0.215f), new Vector3(0.04f, 0.6f, 0.03f), C.Gold).Lathe(new Vector3(x * 0.27f, 1.32f, 0), C.Gold, new[] { (0.11f, 0f), (0.1f, 0.05f), (0f, 0.07f) }, 9);
                }
            }
            if (who == Who.Wife)
                m.Lathe(new Vector3(0, 0.02f, 0), C.Rust, new[] { (0.42f, 0f), (0.36f, 0.4f), (0.3f, 0.75f) }, 12, null, 0.9f).Box(new Vector3(0, 0.55f, 0.3f), new Vector3(0.42f, 0.8f, 0.05f), C.White, Quaternion.Euler(-10, 0, 0)).Ball(new Vector3(0, 1.16f, 0.13f), 0.21f, coat, 0.8f);
            // the head
            m.Ball(new Vector3(0, 1.52f, 0), 0.21f, skin, 1.1f).Ball(new Vector3(0, 1.49f, 0.21f), who == Who.Pirate ? 0.06f : 0.045f, who == Who.Pirate && H1(6) < 0.6f ? C.Pink : skin);
            foreach (float x in new[] { -1f, 1f })
            {
                bool patch = x < 0 && (who == Who.Captain || who == Who.Pirate && H1(7) < 0.35f);
                if (patch)
                    m.Ball(new Vector3(x * 0.085f, 1.57f, 0.17f), 0.062f, C.Black);
                else
                    m.Ball(new Vector3(x * 0.085f, 1.57f, 0.165f), 0.05f, C.White).Ball(new Vector3(x * 0.085f, 1.57f, 0.205f), 0.024f, C.Black);
                m.Box(new Vector3(x * 0.09f, 1.645f, 0.19f), new Vector3(0.11f, 0.03f, 0.04f), C.Dark, Quaternion.Euler(0, 0, x * 16f));
            }
            if (who == Who.Captain || (who == Who.Pirate || who == Who.Ghost) && H1(8) < 0.55f)   // (a beard)
                m.Lathe(new Vector3(0, who == Who.Captain ? 1.08f : 1.22f, 0.1f), who == Who.Captain ? C.Black : new[] { C.Rust, C.Black, C.Grey }[(int)(H1(9) * 2.99f)], new[] { (0f, 0f), (0.12f, 0.12f), (0.19f, who == Who.Captain ? 0.36f : 0.22f), (0.15f, who == Who.Captain ? 0.42f : 0.28f) }, 9, null, 0.8f);
            // hats: a tricorn, a kerchief, a cap
            void Tricorn(C felt, C trim, float r)
            {
                m.Lathe(new Vector3(0, 1.66f, 0), felt, new[] { (0.23f, 0f), (0.21f, 0.14f), (0f, 0.2f) }, 12);
                for (int k = 0; k < 3; k++)
                {
                    var q = Quaternion.Euler(0, 60f + 120f * k, 0);
                    m.Box(new Vector3(0, 1.75f, 0) + q * new Vector3(0, 0, r * 0.62f), new Vector3(r * 1.7f, 0.17f, 0.04f), felt, q * Quaternion.Euler(-16, 0, 0)).Box(new Vector3(0, 1.835f, 0) + q * new Vector3(0, 0, r * 0.66f), new Vector3(r * 1.72f, 0.035f, 0.055f), trim, q * Quaternion.Euler(-16, 0, 0));
                }
            }
            if (who == Who.Redcoat)
                Tricorn(C.Black, C.White, 0.27f);
            else if (who == Who.Captain || who == Who.Admiral)
            {
                Tricorn(C.Black, C.Gold, 0.36f);
                m.Lathe(new Vector3(0.18f, 1.8f, -0.1f), who == Who.Captain ? C.Red : C.White, new[] { (0.05f, 0f), (0.1f, 0.18f), (0.07f, 0.36f), (0f, 0.46f) }, 7, Quaternion.Euler(-48, 0, -20));
            }
            else if (who == Who.Wife)
                m.Lathe(new Vector3(0, 1.58f, -0.02f), C.White, new[] { (0.24f, 0f), (0.25f, 0.09f), (0.16f, 0.22f), (0f, 0.26f) }, 12).Ball(new Vector3(0, 1.62f, -0.2f), 0.12f, C.Grey);
            else if (H1(10) < 0.3f)
                Tricorn(C.Brown, C.Tan, 0.28f);
            else
            {
                var k = new[] { C.Red, C.Blue, C.Gold, C.Purple }[(int)(H1(11) * 3.99f)];
                m.Lathe(new Vector3(0, 1.6f, 0), k, new[] { (0.225f, 0f), (0.22f, 0.06f), (0.15f, 0.15f), (0f, 0.18f) }, 12).Ball(new Vector3(0.08f, 1.62f, -0.2f), 0.06f, k).Box(new Vector3(0.12f, 1.5f, -0.24f), new Vector3(0.08f, 0.22f, 0.03f), k, Quaternion.Euler(10, 0, 14));
            }
            ToyMesh Arm(bool right)
            {
                var a = new ToyMesh().Rod(new Vector3(0, 0.02f, 0), new Vector3(0, -0.32f, 0), 0.075f, sleeve, 8).Rod(new Vector3(0, -0.3f, 0), new Vector3(0, -0.56f, 0.06f), 0.062f, who == Who.Pirate ? skin : sleeve, 8);
                if (who == Who.Pirate && !right && seed % 4 == 1)   // (a hook)
                    a.Lathe(new Vector3(0, -0.62f, 0.07f), C.Silver, new[] { (0.07f, 0f), (0.06f, 0.07f) }, 8).Rod(new Vector3(0, -0.6f, 0.07f), new Vector3(0, -0.74f, 0.09f), 0.022f, C.Silver).Rod(new Vector3(0, -0.74f, 0.09f), new Vector3(0, -0.76f, 0.19f), 0.022f, C.Silver).Rod(new Vector3(0, -0.76f, 0.19f), new Vector3(0, -0.68f, 0.23f), 0.02f, C.Silver);
                else
                    a.Ball(new Vector3(0, -0.6f, 0.08f), 0.085f, skin);
                if (who == Who.Captain || who == Who.Admiral)
                {
                    a.Lathe(new Vector3(0, -0.52f, 0.05f), C.Gold, new[] { (0.09f, 0f), (0.09f, 0.08f) }, 9);
                    if (right)   // (a sword)
                        a.Rod(new Vector3(0, -0.62f, 0.02f), new Vector3(0, -0.62f, 0.2f), 0.028f, C.Gold).Box(new Vector3(0, -0.62f, 0.22f), new Vector3(0.2f, 0.05f, 0.03f), C.Gold).Box(new Vector3(0, -0.62f, 0.72f), new Vector3(0.03f, 0.07f, 1.0f), C.Silver);
                }
                if (who == Who.Pirate && right && seed % 3 == 0)   // (a mug, never far away)
                    a.Lathe(new Vector3(0, -0.68f, 0.18f), C.Gold, new[] { (0.07f, 0f), (0.075f, 0.18f), (0.06f, 0.18f) }, 9);
                return a;
            }
            ToyMesh Leg(bool right)
            {
                if (who == Who.Pirate && right && seed % 5 == 2)   // (a peg)
                    return new ToyMesh().Rod(new Vector3(0, 0, 0), new Vector3(0, -0.36f, 0), 0.09f, legs, 8).Rod(new Vector3(0, -0.34f, 0), new Vector3(0, -0.78f, 0), 0.045f, C.Tan, 7);
                var l = new ToyMesh().Rod(new Vector3(0, 0.02f, 0), new Vector3(0, -0.42f, 0), 0.095f, legs, 8).Rod(new Vector3(0, -0.4f, 0), new Vector3(0, -0.74f, 0), 0.075f, who == Who.Pirate ? skin : C.Black, 8);
                return l.Box(new Vector3(0, -0.72f, 0.05f), new Vector3(0.15f, 0.11f, 0.28f), C.Black);
            }
            return new[] { m.Done("figure"), Arm(false).Done("arm"), Arm(true).Done("arm"), Leg(false).Done("leg"), Leg(true).Done("leg") };
        }

        /// <summary>A skeleton's skull, spine and ribs (arms: also its arms, thrown wide, and legs together: a figurehead).</summary>
        static void Skeleton(ToyMesh m, C c, bool arms)
        {
            m.Ball(new Vector3(0, 1.55f, 0), 0.19f, c, 1.08f).Box(new Vector3(0, 1.38f, 0.07f), new Vector3(0.2f, 0.12f, 0.2f), c).Rod(new Vector3(0, 0.75f, -0.03f), new Vector3(0, 1.4f, -0.03f), 0.045f, c, 6);
            foreach (float x in new[] { -1f, 1f })
                m.Ball(new Vector3(x * 0.075f, 1.56f, 0.15f), 0.06f, C.Black);
            m.Box(new Vector3(0, 1.37f, 0.175f), new Vector3(0.16f, 0.02f, 0.02f), C.Black);
            for (int k = 0; k < 4; k++)
                m.Lathe(new Vector3(0, 0.98f + 0.1f * k, 0), c, new[] { (0.16f + 0.018f * k, 0f), (0.18f + 0.018f * k, 0.022f), (0.16f + 0.018f * k, 0.045f) }, 11, null, 0.75f);
            m.Lathe(new Vector3(0, 0.7f, 0), c, new[] { (0.1f, 0f), (0.18f, 0.06f), (0.12f, 0.12f) }, 9, null, 0.7f).Rod(new Vector3(-0.27f, 1.32f, 0), new Vector3(0.27f, 1.32f, 0), 0.035f, c, 6);
            if (!arms)
                return;
            foreach (float x in new[] { -1f, 1f })
                m.Rod(new Vector3(x * 0.27f, 1.32f, 0), new Vector3(x * 0.5f, 1.5f, -0.12f), 0.035f, c, 6).Rod(new Vector3(x * 0.5f, 1.5f, -0.12f), new Vector3(x * 0.46f, 1.85f, 0.02f), 0.03f, c, 6).Ball(new Vector3(x * 0.46f, 1.9f, 0.04f), 0.06f, c)
                    .Rod(new Vector3(x * 0.1f, 0.75f, 0), new Vector3(x * 0.08f, 0.35f, -0.05f), 0.04f, c, 6).Rod(new Vector3(x * 0.08f, 0.35f, -0.05f), new Vector3(x * 0.05f, -0.1f, -0.12f), 0.035f, c, 6);
            // (a gilt coat blown back off it, down into the beak)
            m.Lathe(new Vector3(0, -0.35f, -0.22f), c, new[] { (0.1f, 0f), (0.34f, 0.5f), (0.3f, 1.2f), (0.22f, 1.6f) }, 10, null, 0.5f);
        }

        // ------------------------------------------------------------------ where they are

        void Set(Hand h, Vector3 at, Quaternion face)
        {
            h.Home = at;
            h.Face = face;
            h.Body.localPosition = at;
            h.Body.localRotation = face;
        }

        void Crew()
        {
            var ship = _ships[0].Body;
            var navy = _ships[1].Body;
            var hull = Shell("galleon");
            double len = hull.S1 - hull.S0;
            foreach (var slot in T.Slots)
                for (int k = 0; k < slot.Count; k++)
                    switch (slot.Id)
                    {
                        case "drunk":
                        {
                            var h = Rig(slot.Id, k);
                            if (k == 0)
                            {   // (asleep in the trough)
                                Set(h, U(_trough - _troughD * 0.9f, Lie(_trough) + 0.62), Along(_troughD) * Quaternion.Euler(-82, 0, 0));
                                h.LegL!.localRotation = Quaternion.Euler(-22, 0, -6);
                                h.LegR!.localRotation = Quaternion.Euler(-34, 0, 8);
                                h.ArmL!.localRotation = Quaternion.Euler(-10, 0, -62);
                                h.ArmR!.localRotation = Quaternion.Euler(-120, 0, 20);
                                break;
                            }
                            double s = Sm(4, 0.35) + 14.0 * k;
                            float side = k % 2 == 0 ? 1f : -1f;
                            Vec2 p = Q(s, side * 8.45, 3.0), f = Vec2.Normalize(T.AtLap(s) - p);
                            Set(h, L(p, 0.02), Along(f + Going(s) * 0.5f));
                            break;
                        }
                        case "redcoat":
                        {
                            var h = Rig(slot.Id, k);
                            var y = HarbourTrack.FortYard;
                            h.At = V(y.Position.X + 6 + 32.0 * (k + 0.5) / slot.Count, y.End.Y - 1.7);
                            Set(h, U(h.At, WallTop + 0.05), Along(V(1, 0)));
                            break;
                        }
                        case "smuggler":
                        {
                            var h = Rig(slot.Id, k);
                            var sh = Shell("cave");
                            double s = sh.S0 + 19.0 + (k % 4) * 2.4 + (k / 4) * 13.5;
                            h.At = Q(s, -8.35 + 0.15 * (k % 2), 4.0);
                            Set(h, U(h.At, GroundH(T.AtLap(s)) + 0.08), Along(k % 4 == 0 ? Q(s, -12.0, 4.0) - h.At : Going(s, 4.0) * (k % 2 == 0 ? 1f : -1f)));
                            break;
                        }
                        case "rat":
                        {
                            var h = Rig(slot.Id, k);
                            h.At = V(6.0 + 5.2 * k, k % 2 == 0 ? 9.0 : -9.0);   // (metres along the gallery's rail, which side)
                            break;
                        }
                        case "ghost_crew":
                        {
                            var h = Rig(slot.Id, k);
                            bool helm = k == 6;
                            double z = helm ? len - 9.0 : 13.5 + 8.0 * k;
                            float side = k % 2 == 0 ? 1f : -1f;
                            var p = Q(hull.S0 + z, helm ? -8.0 : side * 8.35, 4.0);
                            Set(h, U(p, GroundH(T.AtLap(hull.S0 + z)) + (helm ? 0.4 : 0.15)), Along(helm ? -Going(hull.S0 + z) : p - T.AtLap(hull.S0 + z)));
                            h.At = p;
                            if (helm)
                            {   // (a ghost of a wheel too)
                                var w = new WildMesh();
                                for (int q = 0; q < 12; q++)
                                {
                                    float a = q * Mathf.PI / 6f, b = a + Mathf.PI / 6f;
                                    w.Limb(new Vector3(Mathf.Cos(a) * 0.8f, Mathf.Sin(a) * 0.8f, 0), new Vector3(Mathf.Cos(b) * 0.8f, Mathf.Sin(b) * 0.8f, 0), 0.06f, 0.06f, S.Trim, 5);
                                    if (q % 2 == 0)
                                        w.Limb(Vector3.zero, new Vector3(Mathf.Cos(a) * 1.05f, Mathf.Sin(a) * 1.05f, 0), 0.04f, 0.04f, S.Trim, 5);
                                }
                                _wheel = RockMesh.Put(h.Body, "wheel", w.ToMesh("wheel"), _ghostM!, false)!.transform;
                                _wheel.localPosition = new Vector3(0, 1.15f, 0.75f);
                            }
                            break;
                        }
                        case "ship_crew":
                        {
                            var h = Rig(slot.Id, k, ship);
                            float side = k % 2 == 0 ? -1f : 1f, z = 17f + (_ships[0].Len - 24f) * (k + 0.5f) / slot.Count;
                            Set(h, new Vector3(side * 4.05f, SideTop, z), Quaternion.Euler(0, side < 0 ? 90 : -90, 0));
                            break;
                        }
                        case "captain":
                        {
                            var h = Rig(slot.Id, k, k == 0 ? ship : navy);
                            // (each on his own stern, facing the other's ship)
                            Set(h, k == 0 ? new Vector3(3.2f, 13.05f, 3f) : new Vector3(-4.5f, 16.55f, 4f), Quaternion.Euler(0, k == 0 ? 82f : -80f, 0));
                            h.Body.localScale = Vector3.one * 1.12f;
                            break;
                        }
                        case "gull":
                        {
                            var h = Rig(slot.Id, k);
                            h.Body.localScale = Vector3.one * 1.35f;
                            break;
                        }
                        case "parrot":
                        {
                            if (_signs.Count == 0)
                                break;
                            var h = Rig(slot.Id, k);
                            Set(h, _signs[(k * 3 + 1) % _signs.Count] + Vector3.up * 0.12f, Quaternion.Euler(0, 90f * k, 0));
                            h.Body.localScale = Vector3.one * 1.05f;
                            break;
                        }
                        case "shark": Rig(slot.Id, k); break;
                    }
        }

        Transform? _wheel;
        readonly List<Vec2> _karts = new List<Vec2>();

        /// <summary>How near the nearest kart is to p.</summary>
        float KartNear(Vec2 p)
        {
            float best = 1e9f;
            foreach (var k in _karts)
                best = Mathf.Min(best, Vec2.Distance(k, p));
            return best;
        }

        static void Swing(Transform? t, float x, float y = 0f, float z = 0f)
        {
            if (t != null)
                t.localRotation = Quaternion.Euler(x, y, z);
        }

        static float Sq(float d) => d * d;

        void CrewFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            var e = T.Erupt!;
            float fire = (float)CoveMotion.Fire(e, t), drums = (float)ManorMotion.Warned(e, t);
            var eye = Camera.main;
            foreach (var h in _hands)
            {
                float ph = h.K * 1.7f;
                if (eye != null && (h.Slot == "drunk" || h.Slot == "smuggler" || h.Slot == "ghost_crew" || h.Slot == "rat" || h.Slot == "redcoat" || h.Slot == "ship_crew" || h.Slot == "captain"))
                {   // (nobody that's a dot is drawn)
                    bool seen = (Root.TransformPoint(h.Body.parent == Root ? h.Body.localPosition : Root.InverseTransformPoint(h.Body.position)) - eye.transform.position).sqrMagnitude < Sq((h.Slot == "captain" ? 120f : 85f) + (h.Body.gameObject.activeSelf ? 8f : 0f));   // (gone a good way farther off than it came: not in and out at the edge)
                    Shown(h.Body, seen);
                    if (!seen && h.Slot != "smuggler" && h.Slot != "redcoat" && h.Slot != "rat")
                        continue;
                }
                switch (h.Slot)
                {
                    case "drunk":
                        if (h.K == 0)
                        {
                            h.Body.localScale = Vector3.one * (1f + 0.025f * Mathf.Sin(now * 1.6f));
                            break;
                        }
                        // swaying, singing, a mug going up and down
                        h.Body.localRotation = h.Face * Quaternion.Euler(6f * Mathf.Sin(now * 1.1f + ph), 12f * Mathf.Sin(now * 0.7f + ph), 9f * Mathf.Sin(now * 1.4f + ph));
                        Swing(h.ArmR, -75f - 55f * Mathf.Max(0f, Mathf.Sin(now * 1.4f + ph)));
                        Swing(h.ArmL, -30f + 25f * Mathf.Sin(now * 2.1f + ph), 0f, -25f);
                        Swing(h.LegL, 8f * Mathf.Sin(now * 1.1f + ph));
                        Swing(h.LegR, -8f * Mathf.Sin(now * 1.1f + ph));
                        break;
                    case "redcoat":
                    {
                        // up and down the wall; flat behind it when the shooting starts
                        float duck = Mathf.Clamp01(fire * 3f), span = 5.4f, u = now * 1.2f + ph * 2f, go = Mathf.PingPong(u, span), st = Mathf.Sin(u * 5f) * (1f - duck);
                        bool back = Mathf.Repeat(u, span * 2f) > span;
                        h.Body.localPosition = U(h.At + V(Mathf.Lerp(go, Mathf.Round(go), duck) - span * 0.5f, 0), WallTop + 0.05 - 0.75 * duck);
                        h.Body.localRotation = Along(duck > 0.5f ? V(0, 1) : V(back ? -1 : 1, 0)) * Quaternion.Euler(24f * duck, 0, 0);
                        Swing(h.LegL, 28f * st - 70f * duck);
                        Swing(h.LegR, -28f * st - 70f * duck);
                        Swing(h.ArmL, -24f * st - 140f * duck);
                        Swing(h.ArmR, 24f * st - 140f * duck);
                        break;
                    }
                    case "smuggler":
                    {
                        // passing crates along; into the water when a kart comes through, and out again
                        bool near = KartNear(h.At) < 11f;
                        h.Busy = Mathf.MoveTowards(h.Busy, near ? 1f : 0f, Time.deltaTime * (near ? 2.6f : 0.55f));
                        float b = h.Busy, jump = Mathf.Sin(Mathf.PI * Mathf.Min(1f, b * 1.1f));
                        var off = h.At - T.AtLap(LapNear(h.At));
                        var o = Vec2.Normalize(off) * (3.1f * b);
                        h.Body.localPosition = h.Home + Way(o) + Vector3.up * (1.3f * jump - 1.9f * b * b);
                        h.Body.localRotation = Quaternion.Slerp(h.Face * Quaternion.Euler(0, 42f * Mathf.Sin(now * 1.3f + ph), 0), Along(o + off * 0.001f) * Quaternion.Euler(80f * b, 0, 0), Mathf.Clamp01(b * 2f));
                        float a = b > 0.05f ? -165f : -62f + 14f * Mathf.Sin(now * 2.6f + ph);
                        Swing(h.ArmL, a, 0f, 8f);
                        Swing(h.ArmR, a, 0f, -8f);
                        break;
                    }
                    case "rat":
                    {
                        // along the gallery's rail, ahead of the loose cannon
                        var sh = Shell("galleon");
                        var gun = _loose!;
                        double out_ = ManorMotion.Out(gun, t, 0.9, 2.2), len = sh.S1 - sh.S0;
                        float dir = h.At.X * 1f < 20f ? -1f : 1f, z = Mathf.Repeat(h.At.X + dir * (float)(KaboomMotion.Into(gun, t) < 0.0 ? 0.0 : (gun.Cycle(t) + ManorMotion.Smooth(0.6, 5.5, KaboomMotion.Into(gun, t))) * 9.0), (float)len - 12f) + 6f;
                        var p = Q(sh.S0 + z, h.At.Y, 4.0);
                        h.Body.localPosition = U(p, HarbourTrack.GunDeckY + 6.6 + 1.12 + 0.05 * Math.Abs(Math.Sin(now * (Calm.On ? 7.5 : 15) + ph)) * out_);
                        h.Body.localRotation = Along(Going(sh.S0 + z) * dir);
                        break;
                    }
                    case "ghost_crew":
                    {
                        float near = KartNear(h.At);
                        var look = h.Face;
                        if (near < 15f)
                        {   // (it turns to watch the karts go by)
                            Vec2 best = h.At;
                            float d = 1e9f;
                            foreach (var k in _karts)
                                if (Vec2.Distance(k, h.At) < d)
                                    (best, d) = (k, Vec2.Distance(k, h.At));
                            if (d > 0.5f)
                                look = Along(best - h.At);
                        }
                        h.Body.localRotation = Quaternion.RotateTowards(h.Body.localRotation, look, 160f * Time.deltaTime);
                        h.Body.localPosition = h.Home + Vector3.up * (0.16f + 0.12f * Mathf.Sin(now * 1.2f + ph));
                        float ram = Mathf.Sin(now * 2.4f + ph);
                        Swing(h.ArmL, -78f + 18f * ram, 0f, 12f);
                        Swing(h.ArmR, -78f + 18f * ram, 0f, -12f);
                        Swing(h.LegL, 14f * Mathf.Sin(now * 0.9f + ph) + 8f);
                        Swing(h.LegR, 14f * Mathf.Sin(now * 0.9f + ph + 1f) + 14f);
                        if (h.K == 6 && _wheel != null)
                            _wheel.localRotation = Quaternion.Euler(0, 0, 60f * Mathf.Sin(now * 0.5f));
                        break;
                    }
                    case "ship_crew":
                    {
                        // over the rail, cheering who comes; bent to their guns when the drums beat
                        float duty = Mathf.Max(drums > 0f ? Mathf.Clamp01(drums * 3f) : 0f, Mathf.Clamp01(fire * 2f)), cheer = (1f - duty) * Mathf.Max(0f, Mathf.Sin(now * 5.5f + ph));
                        float side = h.Home.x < 0f ? -1f : 1f;
                        h.Body.localPosition = h.Home + Vector3.up * (0.14f * cheer) + Vector3.right * (side * 1.5f * duty);
                        h.Body.localRotation = Quaternion.Slerp(h.Face * Quaternion.Euler(10f, 14f * Mathf.Sin(now + ph), 0), Quaternion.Euler(18f, side * 90f, 0), duty);
                        Swing(h.ArmL, Mathf.Lerp(-150f + 24f * Mathf.Sin(now * 8f + ph), -165f, duty), 0f, Mathf.Lerp(-10f, 48f, duty));
                        Swing(h.ArmR, Mathf.Lerp(-60f - 90f * cheer, -165f, duty), 0f, Mathf.Lerp(10f, -48f, duty));
                        Swing(h.LegL, 0f);
                        Swing(h.LegR, -14f * (1f - duty));
                        break;
                    }
                    case "captain":
                        // shouting across the water, sword going
                        h.Body.localRotation = h.Face * Quaternion.Euler(8f * Mathf.Sin(now * 3f + ph), 10f * Mathf.Sin(now * 1.3f + ph), 0);
                        Swing(h.ArmR, -115f + 40f * Mathf.Sin(Beat(h.Body, now, fire > 0.2f ? 9f : 4.2f) + ph), 14f * Mathf.Sin(now * 3f));
                        Swing(h.ArmL, -40f - 40f * Mathf.Max(0f, Mathf.Sin(now * 2.2f + ph + 2f)), 0f, -20f);
                        break;
                    case "gull": Gull(h, now, fire); break;
                    case "parrot": Parrot(h, now); break;
                    case "shark":
                    {
                        // round the warship; along the causeway
                        float w = now * 0.16f + h.K * 2.1f;
                        Vec2 P(float a) => h.K == 2 ? V(-52 + Math.Sin(a) * 26, 134.5 + 2.5 * Math.Sin(a * 3)) : h.K == 1 ? V(-72 + Math.Cos(a) * 12, 104 + Math.Sin(a) * 6) : V(-34 + Math.Cos(a) * 14, 91 + Math.Sin(a) * 6.5);
                        Vec2 p = P(w), q = P(w + 0.02f);
                        h.Body.localPosition = U(p, SeaY - 0.28 + 0.1 * Math.Sin(now * 0.8 + ph));
                        h.Body.localRotation = Along(q - p) * Quaternion.Euler(0, 7f * Mathf.Sin(now * 3.5f + ph), 0);
                        break;
                    }
                }
            }
        }

        double LapNear(Vec2 p)
        {
            var (_, i, _) = Near(p);
            return Sm(i, Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T);
        }

        void Gull(Hand h, float now, float fire)
        {
            // four little flocks wheeling: over the fish market, both ships' masts, the bay; at the first gun they all go up, screaming
            var mid = (h.K % 4) switch { 0 => U(V(-6, 72), 11), 1 => U(V(-56, 76), 27), 2 => U(V(-60, 160), 34), _ => U(V(-20, -30), 15) };
            h.Busy = Mathf.MoveTowards(h.Busy, fire > 0.05f ? 1f : 0f, Time.deltaTime * (fire > 0.05f ? 0.9f : 0.12f));
            float r = (6f + 9f * Hs(h.K, 1, 9751)) * (1f + 1.8f * h.Busy), sp = (0.35f + 0.25f * Hs(h.K, 2, 9751)) * (1f + 0.5f * h.Busy), a = Beat(h.Body, now, sp) * (h.K % 2 == 0 ? 1f : -1f) + h.K * 2.4f;
            Vector3 P(float b) => mid + new Vector3(Mathf.Cos(b) * r, 3f * Mathf.Sin(b * 1.7f + h.K) + 5f * Hs(h.K, 3, 9751) + 16f * h.Busy, Mathf.Sin(b) * r * 0.8f);
            Vector3 p = P(a), q = P(a + (h.K % 2 == 0 ? 0.03f : -0.03f));
            h.Body.localPosition = p;
            h.Body.localRotation = Quaternion.LookRotation(q - p, Vector3.up) * Quaternion.Euler(0, 0, h.K % 2 == 0 ? 22f : -22f);
            float flap = Mathf.Sin(Beat(h.Body, now, h.Busy > 0.3f ? (Calm.On ? 12f : 15f) : 7f, 1) + h.K) * (h.Busy > 0.3f || Mathf.Sin(now * 0.7f + h.K) > 0f ? 34f : 5f) + 8f;
            Swing(h.ArmL, 0, 0, -flap);
            Swing(h.ArmR, 0, 0, flap);
        }

        void Parrot(Hand h, float now)
        {
            // off its sign after a kart that comes by, alongside it a few metres, back again
            var home = V(h.Home.x, h.Home.z * Mathf.Sign(Way(V(0, 1)).z));
            Vec2 best = home;
            float d = 1e9f;
            foreach (var k in _karts)
                if (Vec2.Distance(k, home) < d)
                    (best, d) = (k, Vec2.Distance(k, home));
            h.Busy = Mathf.MoveTowards(h.Busy, d < 17f ? 1f : 0f, Time.deltaTime * 1.6f);
            float f = Mathf.SmoothStep(0f, 1f, h.Busy);
            var by = d < 40f ? U(best, GroundH(best) + 2.9 + 0.35 * Math.Sin(now * 5 + h.K)) + Way(Going(LapNear(best))) * (2.5f + 0.7f * Mathf.Sin(now * 2f + h.K)) + Way(new Vec2(-Going(LapNear(best)).Y, Going(LapNear(best)).X)) * ((h.K % 2 == 0 ? 1f : -1f) * (2.7f + 0.5f * Mathf.Sin(now * 1.7f))) : h.Home;
            var at = Vector3.Lerp(h.Home, by, f);
            var was = h.Body.localPosition;
            h.Body.localPosition = Vector3.Lerp(was, at, 1f - Mathf.Exp(-9f * Time.deltaTime));
            var way = h.Body.localPosition - was;
            if (f > 0.05f && way.sqrMagnitude > 1e-6f)
                h.Body.localRotation = Quaternion.Slerp(h.Body.localRotation, Quaternion.LookRotation(way, Vector3.up), 0.25f);
            float flap = (h.Body.localPosition - h.Home).sqrMagnitude > 0.05f ? 45f * Mathf.Sin(now * (Calm.On ? 6f : 24f) + h.K) : -78f;
            Swing(h.ArmL, 0, 0, -flap);
            Swing(h.ArmR, 0, 0, flap);
        }
    }
}
