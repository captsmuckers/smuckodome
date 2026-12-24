using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Jungle Ruins' animals and people on Core's named slots (its snakes are in .Snakes). STAND-INS, simple cartoon shapes: to put a
    /// model in, change what <see cref="Rig"/> makes for that slot's id and leave the rest. Everything here moves a
    /// <see cref="Beast"/> only by its own transform and its parts (head or upper jaw, fore, hind; a bird's: left wing, right).
    /// </summary>
    public sealed partial class JungleView
    {
        sealed class Beast
        {
            public string Slot = "";
            public int K;
            /// <summary>Feet at its origin, nose along +z, Core's size.</summary>
            public Transform Body = null!;
            public Transform? Head, Fore, Hind;
            public Vec2 Home, Face = V(0, 1), Else;
            public double Y;
            /// <summary>0..1: how far gone (into the water, up a tree, aside); a flier's way round.</summary>
            public float Busy, Angle = -1f;
        }

        readonly List<Beast> _beasts = new List<Beast>();
        readonly Dictionary<string, Mesh[]> _parts = new Dictionary<string, Mesh[]>();
        readonly List<Vec2> _karts = new List<Vec2>();

        /// <summary>One animal or person for a slot: THE place to swap a stand-in for a model.</summary>
        Beast Rig(string slot, int k, Transform? parent = null)
        {
            var b = new Beast { Slot = slot, K = k, Body = Node(slot, parent) };
            switch (slot)
            {
                case "crocodile": case "stray_crocodile": case "basking_crocodile": Four(b, "crocodile", new Vector3(0, 0.62f, 1.0f), null, new Vector3(0, 0.5f, -1.0f), CrocParts); break;
                case "electric_eel": Four(b, slot, new Vector3(0, 0.3f, 1.2f), null, new Vector3(0, 0.3f, -0.5f), EelParts); break;
                case "howler_monkey": Four(b, slot, new Vector3(0, 0.62f, 0.1f), new Vector3(0, 0.52f, 0.05f), null, MonkeyParts); break;
                case "macaw": Four(b, "macaw" + k % 2, new Vector3(0, 0.1f, 0.24f), new Vector3(-0.07f, 0.05f, 0), new Vector3(0.07f, 0.05f, 0), () => MacawParts(k % 2 == 0)); break;
                case "bat": Four(b, slot, new Vector3(0, 0.05f, 0.08f), new Vector3(-0.05f, 0, 0), new Vector3(0.05f, 0, 0), BatParts); break;
                case "jaguar": Four(b, slot, new Vector3(0, 0.55f, 0.72f), null, new Vector3(0, 0.36f, -0.85f), JaguarParts); break;
                case "hornet": Four(b, slot, new Vector3(0, 0, 0), null, null, HornetParts); break;
                case "skeleton": Four(b, slot, new Vector3(0, 0.86f, -0.05f), null, null, SkeletonParts); break;
                case "camp_boss":
                    GridlockView.Person(b.Body, 411, C.Cream, false, C.Tan);
                    b.Head = Node("cigar arm", b.Body);
                    b.Head.localPosition = new Vector3(0.24f, 1.18f, 0.05f);
                    new ToyMesh().Rod(Vector3.zero, new Vector3(0.12f, 0.12f, 0.5f), 0.075f, C.Cream).Ball(new Vector3(0.12f, 0.12f, 0.52f), 0.09f, C.Skin2).Rod(new Vector3(0.12f, 0.18f, 0.5f), new Vector3(0.12f, 0.26f, 0.72f), 0.035f, C.Brown, 6).Ball(new Vector3(0.12f, 0.27f, 0.74f), 0.04f, C.TailLamp).Put(b.Head, "cigar", false);
                    break;
                default:   // the treasure hunters, arms full of gold
                {
                    var coats = new[] { C.Tan, C.Beige, C.Rust, C.Green, C.Brown };
                    GridlockView.Person(b.Body, 420 + k * 3, coats[k % coats.Length], false, k % 3 == 2 ? (C?)null : C.Brown);
                    b.Head = Node("loot", b.Body);
                    b.Head.localPosition = new Vector3(0, 1.02f, 0.34f);
                    var t = new ToyMesh().Rod(new Vector3(-0.26f, 0.16f, -0.3f), new Vector3(-0.2f, -0.06f, 0.06f), 0.075f, coats[k % coats.Length]).Rod(new Vector3(0.26f, 0.16f, -0.3f), new Vector3(0.2f, -0.06f, 0.06f), 0.075f, coats[k % coats.Length]);
                    for (int q = 0; q < 7; q++)
                        t.Ball(new Vector3(0.13f * (q % 3 - 1), 0.05f + 0.1f * (q / 3), 0.07f * (q % 2)), 0.105f, C.Gold, 0.75f);
                    t.Lathe(new Vector3(0.05f, 0.25f, 0), C.Gold, new[] { (0.08f, 0f), (0.03f, 0.07f), (0.12f, 0.2f), (0.1f, 0.3f) }, 9).Put(b.Head, "loot", false);
                    break;
                }
            }
            return b;
        }

        void Four(Beast b, string kind, Vector3 neck, Vector3? fore, Vector3? hind, Func<ToyMesh[]> make)
        {
            if (!_parts.TryGetValue(kind, out var p))
                _parts[kind] = p = Array.ConvertAll(make(), t => t.Done(kind));
            bool big = kind != "hornet" && kind != "bat";
            RockMesh.Put(b.Body, kind, p[0], ToyMesh.Mat, big);
            Transform? J(string n, Vector3? at, int i)
            {
                if (at is not Vector3 v || i >= p.Length)
                    return null;
                var g = Node(n, b.Body);
                g.localPosition = v;
                RockMesh.Put(g, n, p[i], ToyMesh.Mat, big);
                return g;
            }
            b.Head = J("head", neck, 1);
            b.Fore = fore == null ? null : J("fore", fore, 2);
            b.Hind = J("hind", hind, fore == null ? 2 : 3);
        }

        // ------------------------------------------------------------------ the stand-ins

        static readonly Quaternion Lying = Quaternion.Euler(90, 0, 0);

        /// <summary>Body with its lower jaw, upper jaw, tail; 6 m from nose (z 3) to tail tip.</summary>
        static ToyMesh[] CrocParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 0.5f, -1.2f), C.Gator, new[] { (0f, 0f), (0.5f, 0.12f), (0.68f, 0.9f), (0.6f, 1.8f), (0.42f, 2.3f), (0f, 2.45f) }, 14, Lying, 0.72f);
            b.Lathe(new Vector3(0, 0.34f, -1.1f), C.GatorPale, new[] { (0f, 0f), (0.42f, 0.2f), (0.56f, 0.9f), (0.42f, 2.0f), (0f, 2.3f) }, 12, Lying, 0.6f);
            b.Lathe(new Vector3(0, 0.44f, 0.95f), C.GatorPale, new[] { (0.36f, 0f), (0.34f, 0.8f), (0.26f, 1.7f), (0.2f, 1.95f), (0f, 2.02f) }, 12, Lying, 0.36f).Box(new Vector3(0, 0.54f, 1.9f), new Vector3(0.42f, 0.05f, 1.7f), C.Wine);
            for (int k = 0; k < 6; k++)
                foreach (float x in new[] { -1f, 1f })
                {
                    b.Lathe(new Vector3(x * 0.2f, 0.92f - 0.012f * k * k, -1.0f + 0.38f * k), C.Green, new[] { (0.12f, 0f), (0f, 0.24f) }, 5);
                    b.Lathe(new Vector3(x * (0.29f - 0.022f * k), 0.5f, 1.35f + 0.26f * k), C.White, new[] { (0.055f, 0f), (0f, 0.17f) }, 5);
                }
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -0.75f, 0.75f })
                    b.Rod(new Vector3(x * 0.5f, 0.42f, z), new Vector3(x * 0.95f, 0.1f, z + 0.2f), 0.14f, C.Gator).Box(new Vector3(x * 0.98f, 0.06f, z + 0.34f), new Vector3(0.3f, 0.1f, 0.4f), C.Gator);
            var h = new ToyMesh();
            h.Lathe(new Vector3(0, 0.04f, -0.12f), C.Gator, new[] { (0.44f, 0f), (0.42f, 0.5f), (0.3f, 1.2f), (0.26f, 1.85f), (0.2f, 2.05f), (0f, 2.12f) }, 12, Lying, 0.42f).Box(new Vector3(0, -0.06f, 0.95f), new Vector3(0.46f, 0.05f, 1.8f), C.Wine);
            foreach (float x in new[] { -1f, 1f })
            {
                h.Ball(new Vector3(x * 0.24f, 0.25f, 0.18f), 0.17f, C.Gator).Ball(new Vector3(x * 0.27f, 0.3f, 0.27f), 0.115f, C.Eye).Box(new Vector3(x * 0.285f, 0.3f, 0.375f), new Vector3(0.035f, 0.17f, 0.03f), C.Black).Ball(new Vector3(x * 0.09f, 0.13f, 1.85f), 0.07f, C.Dark);
                for (int k = 0; k < 7; k++)
                    h.Lathe(new Vector3(x * (0.33f - 0.02f * k), -0.04f, 0.4f + 0.24f * k), C.White, new[] { (0.06f, 0f), (0f, 0.2f) }, 5, Quaternion.Euler(180, 0, 0));
            }
            var tail = new ToyMesh();
            tail.Lathe(new Vector3(0, 0, 0.1f), C.Gator, new[] { (0.46f, 0f), (0.34f, 0.7f), (0.17f, 1.5f), (0f, 2.1f) }, 10, Quaternion.Euler(-90, 0, 0), 0.8f);
            for (int k = 0; k < 6; k++)
                tail.Lathe(new Vector3(0, 0.3f - 0.05f * k, -0.2f - 0.3f * k), C.Green, new[] { (0.1f, 0f), (0f, 0.26f) }, 4);
            return new[] { b, h, tail };
        }

        static ToyMesh[] EelParts()
        {
            var b = new ToyMesh().Rod(new Vector3(0, 0.3f, -0.5f), new Vector3(0, 0.3f, 1.2f), 0.24f, C.Navy, 10).Box(new Vector3(0, 0.55f, 0.3f), new Vector3(0.05f, 0.3f, 1.6f), C.Teal);
            var h = new ToyMesh().Ball(new Vector3(0, 0, 0.1f), 0.28f, C.Navy).Rod(new Vector3(0, -0.05f, 0.2f), new Vector3(0, -0.05f, 0.5f), 0.17f, C.Teal, 9);
            Eyes(h, 0.16f, 0.16f, 0.28f, 0.08f, true);
            var t = new ToyMesh().Lathe(Vector3.zero, C.Navy, new[] { (0.24f, 0f), (0.18f, 0.8f), (0f, 1.8f) }, 10, Quaternion.Euler(-90, 0, 0)).Box(new Vector3(0, 0.12f, -0.8f), new Vector3(0.04f, 0.4f, 1.4f), C.Teal);
            return new[] { b, h, t };
        }

        static ToyMesh[] MonkeyParts()
        {
            var b = new ToyMesh().Lathe(new Vector3(0, 0.05f, 0), C.Rust, new[] { (0f, 0f), (0.22f, 0.08f), (0.2f, 0.35f), (0.15f, 0.56f), (0f, 0.6f) }, 10);
            foreach (float s in new[] { -1f, 1f })
                b.Rod(new Vector3(s * 0.15f, 0.14f, 0.05f), new Vector3(s * 0.24f, 0.3f, 0.26f), 0.075f, C.Rust).Rod(new Vector3(s * 0.24f, 0.3f, 0.26f), new Vector3(s * 0.22f, 0.04f, 0.32f), 0.06f, C.Rust).Box(new Vector3(s * 0.22f, 0.04f, 0.38f), new Vector3(0.1f, 0.06f, 0.18f), C.Black);
            for (int k = 0; k < 9; k++)
                b.Ball(new Vector3(0.05f * k * Mathf.Sin(k * 0.7f), 0.1f + 0.008f * k * k, -0.2f - 0.07f * k), 0.05f, C.Rust);
            var h = new ToyMesh().Ball(new Vector3(0, 0.12f, 0.02f), 0.18f, C.Rust).Ball(new Vector3(0, 0.1f, 0.13f), 0.13f, C.Black, 0.95f).Ball(new Vector3(0, 0.03f, 0.2f), 0.09f, C.Dark).Box(new Vector3(0, 0.0f, 0.285f), new Vector3(0.1f, 0.05f, 0.03f), C.Wine);
            Eyes(h, 0.06f, 0.16f, 0.22f, 0.036f);
            var a = new ToyMesh();
            foreach (float s in new[] { -1f, 1f })
                a.Rod(new Vector3(s * 0.17f, 0, 0), new Vector3(s * 0.26f, -0.26f, 0.12f), 0.055f, C.Rust).Rod(new Vector3(s * 0.26f, -0.26f, 0.12f), new Vector3(s * 0.2f, -0.44f, 0.28f), 0.048f, C.Rust).Ball(new Vector3(s * 0.2f, -0.46f, 0.3f), 0.055f, C.Black);
            return new[] { b, h, a };
        }

        static ToyMesh[] MacawParts(bool red)
        {
            C c = red ? C.Red : C.Blue, d = red ? C.Yellow : C.Yellow, e = red ? C.Blue : C.Teal;
            var b = new ToyMesh().Lathe(new Vector3(0, 0, -0.24f), c, new[] { (0f, 0f), (0.08f, 0.08f), (0.11f, 0.3f), (0.08f, 0.5f), (0f, 0.56f) }, 9, Lying).Box(new Vector3(0, 0, -0.5f), new Vector3(0.09f, 0.03f, 0.62f), e).Box(new Vector3(0, -0.005f, -0.38f), new Vector3(0.14f, 0.025f, 0.35f), c);
            if (!red) b.Ball(new Vector3(0, -0.04f, 0.1f), 0.09f, d);
            var h = new ToyMesh().Ball(new Vector3(0, 0, 0.05f), 0.105f, c).Ball(new Vector3(0, -0.01f, 0.1f), 0.08f, C.White).Lathe(new Vector3(0, 0.02f, 0.14f), C.Black, new[] { (0.055f, 0f), (0.04f, 0.07f), (0f, 0.14f) }, 7, Quaternion.Euler(125, 0, 0));
            ToyMesh Wing(float s) => new ToyMesh().Box(new Vector3(s * 0.14f, 0, 0), new Vector3(0.28f, 0.03f, 0.26f), c).Box(new Vector3(s * 0.34f, 0, -0.03f), new Vector3(0.16f, 0.025f, 0.24f), d).Box(new Vector3(s * 0.48f, 0, -0.06f), new Vector3(0.18f, 0.02f, 0.2f), e);
            return new[] { b, h, Wing(-1f), Wing(1f) };
        }

        static ToyMesh[] BatParts()
        {
            var b = new ToyMesh().Ball(Vector3.zero, 0.09f, C.Dark, 0.9f);
            var h = new ToyMesh().Ball(new Vector3(0, 0.02f, 0.02f), 0.065f, C.Dark).Ball(new Vector3(-0.025f, 0.03f, 0.08f), 0.014f, C.TailLamp).Ball(new Vector3(0.025f, 0.03f, 0.08f), 0.014f, C.TailLamp);
            foreach (float s in new[] { -1f, 1f })
                h.Lathe(new Vector3(s * 0.04f, 0.06f, 0.01f), C.Dark, new[] { (0.025f, 0f), (0f, 0.09f) }, 4);
            ToyMesh Wing(float s) => new ToyMesh().Box(new Vector3(s * 0.12f, 0, 0), new Vector3(0.24f, 0.015f, 0.2f), C.Black).Box(new Vector3(s * 0.3f, 0, -0.03f), new Vector3(0.16f, 0.012f, 0.13f), C.Dark);
            return new[] { b, h, Wing(-1f), Wing(1f) };
        }

        static ToyMesh[] JaguarParts()
        {
            var b = new ToyMesh().Lathe(new Vector3(0, 0.36f, -0.95f), C.Orange, new[] { (0f, 0f), (0.24f, 0.1f), (0.29f, 0.6f), (0.28f, 1.2f), (0.2f, 1.65f), (0f, 1.75f) }, 14, Lying, 0.9f);
            foreach (float s in new[] { -1f, 1f })
                b.Rod(new Vector3(s * 0.2f, 0.12f, 0.5f), new Vector3(s * 0.2f, 0.09f, 1.15f), 0.09f, C.Orange).Ball(new Vector3(s * 0.2f, 0.09f, 1.18f), 0.11f, C.Cream, 0.8f).Ball(new Vector3(s * 0.26f, 0.22f, -0.6f), 0.2f, C.Orange);
            for (int k = 0; k < 34; k++)
            {
                float a = -0.4f + 3.9f * Hs(k, 1, 7431), z = -0.8f + 1.4f * Hs(k, 2, 7431);
                b.Ball(new Vector3(Mathf.Cos(a) * 0.265f, 0.36f + Mathf.Sin(a) * 0.24f, z), 0.045f, C.Black, 0.8f);
            }
            var h = new ToyMesh().Ball(new Vector3(0, 0.08f, 0.1f), 0.22f, C.Orange).Ball(new Vector3(0, 0.0f, 0.28f), 0.12f, C.Cream, 0.85f).Ball(new Vector3(0, 0.05f, 0.39f), 0.045f, C.Black);
            foreach (float s in new[] { -1f, 1f })
                h.Ball(new Vector3(s * 0.16f, 0.27f, 0.04f), 0.075f, C.Orange).Ball(new Vector3(s * 0.16f, 0.275f, 0.08f), 0.045f, C.Black).Ball(new Vector3(s * 0.09f, 0.13f, 0.275f), 0.04f, C.Eye).Ball(new Vector3(s * 0.09f, 0.13f, 0.31f), 0.018f, C.Black);
            var t = new ToyMesh();
            for (int k = 0; k < 12; k++)
                t.Ball(new Vector3(0, -0.13f * k, -0.05f - 0.03f * k), 0.065f, k % 3 == 2 || k > 9 ? C.Black : C.Orange);
            return new[] { b, h, t };
        }

        static ToyMesh[] HornetParts()
        {
            var b = new ToyMesh().Ball(new Vector3(0, 0, 0.05f), 0.075f, C.Yellow).Ball(new Vector3(0, 0, -0.04f), 0.08f, C.Black).Ball(new Vector3(0, -0.01f, -0.12f), 0.07f, C.Yellow).Lathe(new Vector3(0, -0.01f, -0.17f), C.Black, new[] { (0.04f, 0f), (0f, 0.11f) }, 5, Quaternion.Euler(-90, 0, 0)).Ball(new Vector3(0, 0.01f, 0.13f), 0.055f, C.Black);
            foreach (float s in new[] { -1f, 1f })
                b.Box(new Vector3(s * 0.1f, 0.09f, -0.02f), new Vector3(0.18f, 0.008f, 0.08f), C.White, Quaternion.Euler(0, 0, s * 24f));
            return new[] { b };
        }

        /// <summary>Sitting against something, hat over one eye.</summary>
        static ToyMesh[] SkeletonParts()
        {
            var b = new ToyMesh().Rod(new Vector3(0, 0.12f, 0), new Vector3(0, 0.82f, -0.06f), 0.04f, C.Cream).Box(new Vector3(0, 0.13f, 0), new Vector3(0.3f, 0.12f, 0.16f), C.Cream);
            for (int k = 0; k < 4; k++)
                b.Box(new Vector3(0, 0.42f + 0.1f * k, 0.03f), new Vector3(0.3f + 0.02f * k, 0.035f, 0.22f), C.Cream);
            foreach (float s in new[] { -1f, 1f })
                b.Rod(new Vector3(s * 0.1f, 0.13f, 0.05f), new Vector3(s * 0.2f, 0.36f, 0.45f), 0.035f, C.Cream).Rod(new Vector3(s * 0.2f, 0.36f, 0.45f), new Vector3(s * 0.22f, 0.05f, 0.75f), 0.03f, C.Cream).Box(new Vector3(s * 0.22f, 0.05f, 0.84f), new Vector3(0.1f, 0.07f, 0.24f), C.Brown)
                    .Rod(new Vector3(s * 0.2f, 0.74f, 0), new Vector3(s * 0.36f, 0.42f, 0.12f), 0.03f, C.Cream).Rod(new Vector3(s * 0.36f, 0.42f, 0.12f), new Vector3(s * 0.3f, 0.16f, 0.36f), 0.026f, C.Cream);
            b.Ball(new Vector3(0.34f, 0.1f, 0.46f), 0.1f, C.Gold).Ball(new Vector3(0.24f, 0.07f, 0.52f), 0.07f, C.Gold);
            var h = new ToyMesh().Ball(new Vector3(0, 0.15f, 0.02f), 0.15f, C.Cream).Box(new Vector3(0, 0.02f, 0.08f), new Vector3(0.17f, 0.08f, 0.14f), C.Cream).Ball(new Vector3(-0.055f, 0.15f, 0.14f), 0.04f, C.Black).Ball(new Vector3(0.055f, 0.15f, 0.14f), 0.04f, C.Black)
                .Lathe(new Vector3(0, 0.23f, 0), C.Brown, new[] { (0.29f, 0f), (0.17f, 0.02f), (0.15f, 0.14f), (0f, 0.17f) }, 12, Quaternion.Euler(8, 0, 14));
            return new[] { b, h };
        }

        // ------------------------------------------------------------------ who's where

        /// <summary>Those that are nobody's hazard (the hazards' own are made with them, in .Hazards).</summary>
        void Beasts()
        {
            var heads = new List<(Vec2 P, Vec2 To, int K)>(StoneHeads());
            foreach (var slot in T.Slots)
            {
                if (slot.Id is "great_snake" or "temple_snake" or "hanging_snake" or "crocodile" or "stray_crocodile" or "electric_eel" or "hornet")
                    continue;
                for (int k = 0; k < slot.Count; k++)
                {
                    var b = Rig(slot.Id, k);
                    _beasts.Add(b);
                    switch (slot.Id)
                    {
                        case "basking_crocodile":
                            foreach (var (n, p, f) in new[] { (0, V(64.5, -71), V(1, 0.3)), (1, V(63.6, -66), V(1, -0.2)), (2, V(95, -71.5f), V(-1, 0.2)), (3, V(96, -66), V(-1, -0.3)), (4, V(98.5, -105), V(-1, 0.1)) })
                                if (n == k)
                                    (b.Home, b.Face) = (p, Vec2.Normalize(f));
                            break;
                        case "howler_monkey":
                            if (k < 8) (b.Home, b.Face, b.Y) = (heads[k].P + V(0, 0.5), heads[k].To, 6.35);
                            else (b.Home, b.Face, b.Y) = (V(33 - 4f * (k - 8), k == 8 ? -131 : -176), V(1, 0), 7.0 * (k - 7));
                            b.Else = _trunks.Count > 0 ? _trunks[0] : b.Home + V(6, 0);
                            foreach (var q in _trunks)
                                if (Vec2.Distance(q, b.Home) < Vec2.Distance(b.Else, b.Home))
                                    b.Else = q;
                            break;
                        case "macaw":
                        {
                            double[] at = { 60, 150, 180, 220, 246, 612, 690 };
                            double s = at[k / 2 % at.Length];
                            b.Home = By(s, (k / 2 % 2 == 0 ? 1 : -1) * 13.0) + V(k % 2 * 0.8, 0);
                            b.Face = Vec2.Normalize(OnRoad(b.Home) - b.Home);
                            b.Y = 9.5 + k % 3;
                            break;
                        }
                        case "bat":
                            b.Home = V(_cut.Roof0 + 10 + 30 * Hs(k, 1, 7441), 16 * (Hs(k, 2, 7441) - 0.5));   // (metres round the lap, across)
                            break;
                        case "jaguar":
                            (b.Home, b.Face, b.Y) = (V(GateOut - 0.1f, -156.5f), V(1, 0.25f), GateHigh + 1.4);
                            break;
                        case "treasure_hunter":
                            if (k < 5)
                                (b.Home, b.Face) = (new[] { V(-22, 15.5), V(-27.5f, 24.5f), V(-22.3f, 26), V(-20.5f, 21), V(-28, 16.4f) }[k], new[] { V(-0.6, 0.8), V(0.4, 1), V(1, 0.6), V(-1, -0.4), V(0.9, 0.5) }[k]);
                            else
                            {
                                double s = _cut.Roof0 + new[] { 17.0, 31.0, 45.0 }[k - 5];
                                b.Home = By(s, (k % 2 == 0 ? 1 : -1) * 8.4);
                                b.Face = Vec2.Normalize(OnRoad(b.Home) - b.Home);
                            }
                            b.Face = Vec2.Normalize(b.Face);
                            break;
                        case "camp_boss":
                            (b.Home, b.Face, b.Y) = (V(-17.4f, 13.2f), Vec2.Normalize(V(-1, 0.8f)), 0.93);
                            b.Else = V(-20.9f, 30);   // (the truck's bed)
                            break;
                        case "skeleton":
                        {
                            double s = _cut.Roof0 + 14.0 + k * 9.6, w = s > Shell("flooded_tunnel").S0 - 1 ? 7.6 : 9.3;
                            b.Home = By(s, (k % 2 == 0 ? -1 : 1) * w);
                            b.Face = Vec2.Normalize(OnRoad(b.Home) - b.Home);
                            break;
                        }
                    }
                }
            }
        }

        float _bats = -1f;

        void BeastFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            float dt = Time.deltaTime, gong = T.Erupt == null ? 0f : (float)ManorMotion.Out(T.Erupt, t, 2.2, 2.0);
            bool Near(Vec2 p, float r) => _karts.Exists(k => Vec2.DistanceSquared(k, p) < r * r);
            if (_bats < 0f && Near(T.AtLap(_cut.Roof0 + 8.0), 12f))
                _bats = 0f;
            else if (_bats >= 0f && (_bats += dt / 7f) > 3f)
                _bats = -1f;
            foreach (var b in _beasts)
            {
                float ph = b.K * 1.7f;
                switch (b.Slot)
                {
                    case "basking_crocodile":
                    {
                        bool near = Near(b.Home, 13f) || gong > 0.4f;
                        b.Busy = Mathf.MoveTowards(b.Busy, near ? 1f : 0f, dt * (near ? 0.75f : 0.16f));
                        var p = b.Home + b.Face * (5.5f * b.Busy);
                        double y = GdMath.Lerp(Lie(p), JungleTrack.WaterY - 0.62, Soft(0.3, 0.9, b.Busy));
                        b.Body.localPosition = U(p, y);
                        b.Body.localRotation = Along(b.Face) * Quaternion.Euler(0, b.Busy > 0.02f && b.Busy < 0.98f ? 8f * Mathf.Sin(now * 9f) : 0f, 0);
                        b.Head!.localRotation = Quaternion.Euler(-(1f - b.Busy) * (26f + 3f * Mathf.Sin(now * 0.9f + ph)), 0, 0);
                        b.Hind!.localRotation = Quaternion.Euler(0, 14f * Mathf.Sin(Beat(b.Body, now, b.Busy > 0.02f ? 8f : 0.6f) + ph), 0);
                        break;
                    }
                    case "howler_monkey":
                    {
                        // it howls through the gong, then away up a tree until the water's gone
                        float up = Soft(0.55, 1.0, gong);
                        float d = Vec2.Distance(b.Home, b.Else);
                        var p = Vec2.Lerp(b.Home, b.Else + Vec2.Normalize(b.Home - b.Else) * Mathf.Min(1.1f, d * 0.5f), Mathf.Min(1f, up * 1.7f));
                        double y = b.Y + (11.0 - b.Y) * up + 2.5 * Math.Sin(Math.PI * Math.Min(1.0, up * 1.7));
                        float howl = gong > 0.02f && up < 0.05f ? 1f : Mathf.Max(0f, Mathf.Sin(now * 0.5f + ph * 3f) * 6f - 5f);
                        b.Body.localPosition = U(p, y + 0.06 * howl * Math.Abs(Math.Sin(now * (Calm.On ? 6.5 : 13.0))));
                        b.Body.localRotation = Along(up > 0.05f ? Vec2.Normalize(b.Else - b.Home) : b.Face) * Quaternion.Euler(up > 0.5f ? -55f : 0f, 8f * Mathf.Sin(now * 0.7f + ph), 0);
                        b.Head!.localRotation = Quaternion.Euler(-34f * howl + 6f * Mathf.Sin(now + ph), 25f * (1f - howl) * Mathf.Sin(now * 0.6f + ph), 0);
                        b.Fore!.localRotation = Quaternion.Euler(-150f * howl * (0.8f + 0.2f * Mathf.Sin(now * (Calm.On ? 8f : 16f))), 0, 0);
                        break;
                    }
                    case "macaw":
                    {
                        if (b.Angle < 0f && (Near(b.Home, 17f) || gong > 0.5f))
                            b.Angle = 0f;
                        else if (b.Angle >= 0f && (b.Angle += dt / 6.5f) > 1.6f)
                            b.Angle = -1f;
                        float f = Mathf.Clamp01(b.Angle);
                        bool fly = f > 0f && f < 1f;
                        Vec2 At(float u)
                        {
                            float a = u * Mathf.PI * 2f, r = 15f + 3f * (b.K % 2);
                            var side = new Vec2(-b.Face.Y, b.Face.X);
                            return b.Home + b.Face * (r * (1f - Mathf.Cos(a))) + side * (r * 0.9f * Mathf.Sin(a));
                        }
                        var p = At(f);
                        b.Body.localPosition = U(p, b.Y + 2.5 * Math.Sin(Math.PI * f) + (fly ? 0.12 * Math.Sin(now * (Calm.On ? 9 : 18.0) + ph) : 0.0));
                        b.Body.localScale = Vector3.one * 1.5f;
                        b.Body.localRotation = Along(fly ? Vec2.Normalize(At(f + 0.01f) - p) : b.Face) * Quaternion.Euler(fly ? 0f : -52f, 0, fly ? 18f : 0f);
                        float w = fly ? 55f * Mathf.Sin(now * (Calm.On ? 9f : 18f) + ph) : -78f;
                        b.Fore!.localRotation = Quaternion.Euler(0, 0, -w);
                        b.Hind!.localRotation = Quaternion.Euler(0, 0, w);
                        break;
                    }
                    case "bat":
                    {
                        float f = _bats < 0f ? -1f : _bats * 1.6f - 0.025f * b.K;
                        bool fly = f > 0f && f < 1.2f;
                        double s = b.Home.X + (fly ? f * 118.0 : 0.0), lat = b.Home.Y * (fly ? 0.7 : 1.0) + (fly ? 1.3 * Math.Sin(now * 5.0 + ph) : 0.0);
                        Shown(b.Body, f < 1.2f);
                        var p = By(Math.Min(s, T.LapLen - 1), lat);
                        double floor = -_cut.Dip.DepthAt(Math.Clamp(s, _cut.Dip.S0 + 0.1, _cut.Dip.S1 - 0.1)), y = fly ? floor + 5.0 + 0.5 * Math.Sin(now * 7.0 + ph) + Math.Max(0.0, f - 0.8) * 34.0 : VaultRoof - 0.12;
                        b.Body.localPosition = U(p, y);
                        b.Body.localScale = Vector3.one * 1.7f;
                        b.Body.localRotation = fly ? Along(Going(Math.Min(s, T.LapLen - 2))) : Quaternion.Euler(90, ph * 60f, 0);
                        float w = fly ? 50f * Mathf.Sin(now * (Calm.On ? 6f : 26f) + ph) : -80f;
                        b.Fore!.localRotation = Quaternion.Euler(0, 0, -w);
                        b.Hind!.localRotation = Quaternion.Euler(0, 0, w);
                        break;
                    }
                    case "jaguar":
                        b.Body.localPosition = U(b.Home, b.Y);
                        b.Body.localRotation = Along(b.Face);
                        b.Body.localScale = Vector3.one * 1.5f;
                        b.Head!.localRotation = Quaternion.Euler(24f, 0, 0);
                        b.Hind!.localRotation = Quaternion.Euler(-65f + 8f * Mathf.Sin(now * 1.1f), 0, 22f * Mathf.Sin(now * 1.6f));
                        break;
                    case "treasure_hunter":
                    {
                        bool near = Near(b.Home, 6.5f), camp = b.K < 5;
                        float run = camp ? gong : 0f;
                        b.Busy = Mathf.MoveTowards(b.Busy, near ? 1f : 0f, dt * (near ? 5f : 0.6f));
                        // aside for a kart (away from the road); round and round the fire while the gong goes
                        var c = V(-24.5f, 18.5f);
                        float a = now * 1.5f + b.K * 1.26f;
                        Vec2 ring = c + V(Math.Cos(a), Math.Sin(a)) * 3.3f, p = Vec2.Lerp(b.Home, ring, run) - (camp ? b.Face * 0f : b.Face * (0.9f * b.Busy));
                        var face = run > 0.3f ? V(-Math.Sin(a), Math.Cos(a)) : b.Face;
                        float hop = Mathf.Max(run, b.Busy);
                        b.Body.localPosition = U(p, Lie(p) + 0.14 * hop * Math.Abs(Math.Sin(now * (Calm.On ? 5.5 : 11.0) + ph)) + 0.4 * Math.Sin(Math.PI * b.Busy));
                        b.Body.localRotation = Along(face) * Quaternion.Euler(-40f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, b.Busy)) + 2f * Mathf.Sin(now * 1.3f + ph), 9f * Mathf.Sin(now * 0.6f + ph), hop * 8f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f) + ph));
                        b.Head!.localPosition = Vector3.Lerp(new Vector3(0, 1.02f, 0.34f), new Vector3(0.1f, 0.35f, 0.95f), b.Busy);
                        break;
                    }
                    case "camp_boss":
                    {
                        // up on the truck when the gong goes
                        var p = Vec2.Lerp(b.Home, b.Else, Soft(0.25, 0.9, gong));
                        double y = GdMath.Lerp(b.Y, 1.95, Soft(0.25, 0.9, gong)) + 3.0 * Math.Sin(Math.PI * Soft(0.25, 0.9, gong));
                        b.Body.localPosition = U(p, y);
                        b.Body.localRotation = Along(b.Face) * Quaternion.Euler(0, 12f * Mathf.Sin(now * 0.8f), 0);
                        b.Head!.localRotation = Quaternion.Euler(-35f + 30f * Mathf.Sin(Beat(b.Body, now, 3f + 6f * gong)), 20f * Mathf.Sin(now * 1.4f), 0);
                        break;
                    }
                    case "skeleton":
                        if (b.Busy == 0f)
                        {   // (never moves)
                            b.Busy = 1f;
                            b.Body.localPosition = L(b.Home, 0.05);
                            b.Body.localRotation = Along(b.Face) * Quaternion.Euler(-6, 40f * (Hs(b.K, 3, 7441) - 0.5f), 0);
                            b.Head!.localRotation = Quaternion.Euler(18f, 30f * (Hs(b.K, 4, 7441) - 0.5f), 16f);
                        }
                        break;
                }
            }
        }
    }
}
