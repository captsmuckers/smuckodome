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
    /// Stampede Valley's animals and people, on Core's named slots. They're STAND-INS (simple cartoon shapes; the owner's word,
    /// 2026-12-21): to put a model in, change what <see cref="Rig"/> makes for that slot's id and leave the rest. Everything here
    /// moves a <see cref="Beast"/> only by its own transform and its four parts (head, fore, hind, any of which may be null).
    /// </summary>
    public sealed partial class ParkView
    {
        sealed class Beast
        {
            public string Slot = "";
            public int K;
            /// <summary>Feet at its origin, nose along +z, Core's size.</summary>
            public Transform Body = null!;
            /// <summary>Joints: the neck; the fore legs' hips; the hind ones' (a bird's wings: left, right).</summary>
            public Transform? Head, Fore, Hind;
            /// <summary>Where it belongs (off the road), which way it looks there, how fast its legs go.</summary>
            public Vec2 Home, Face = V(0, 1);
            public float Stride = 9f, Busy, Angle;
        }

        readonly List<Beast> _beasts = new List<Beast>();
        readonly Dictionary<string, Mesh[]> _parts = new Dictionary<string, Mesh[]>();

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        internal static void Shown(Component? c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on)
                c.gameObject.SetActive(on);
        }

        internal static Quaternion Along(Vec2 d) => Quaternion.LookRotation(U(d) - U(Vec2.Zero), Vector3.up);

        /// <summary>One animal or person for a slot: THE place to swap a stand-in for a model.</summary>
        Beast Rig(string slot, int k, Transform? parent = null)
        {
            var b = new Beast { Slot = slot, K = k, Body = Node(slot, parent) };
            _beasts.Add(b);
            switch (slot)
            {
                case "bison": case "bison_herd": case "bison_far": Four(b, "bison", new Vector3(0, 1.2f, 0.95f), new Vector3(0, 0.75f, 0.55f), new Vector3(0, 0.75f, -0.9f), BisonParts); b.Stride = 11f; break;
                case "moose": Four(b, slot, new Vector3(0, 1.75f, 0.95f), new Vector3(0, 1.15f, 0.6f), new Vector3(0, 1.15f, -0.85f), MooseParts); break;
                case "bear": Four(b, slot, new Vector3(0, 1.05f, 0.95f), new Vector3(0, 0.75f, 0.6f), new Vector3(0, 0.7f, -0.75f), BearParts); break;
                case "raccoon": Four(b, slot, new Vector3(0, 0.33f, 0.24f), new Vector3(0, 0.2f, 0.16f), new Vector3(0, 0.2f, -0.17f), RaccoonParts); b.Stride = 20f; break;
                case "deer": Four(b, slot, new Vector3(0, 1.05f, 0.5f), new Vector3(0, 0.75f, 0.4f), new Vector3(0, 0.75f, -0.45f), DeerParts); b.Stride = 12f; break;
                case "squirrel": Four(b, slot, new Vector3(0, 0.2f, 0.1f), null, null, SquirrelParts); break;
                case "goose": Four(b, slot, new Vector3(0, 0.5f, 0.2f), new Vector3(-0.17f, 0.5f, 0), new Vector3(0.17f, 0.5f, 0), GooseParts); break;
                case "eagle": Four(b, slot, new Vector3(0, 0.05f, 0.3f), new Vector3(-0.12f, 0.06f, 0), new Vector3(0.12f, 0.06f, 0), EagleParts); break;
                case "ranger":
                    GridlockView.Person(b.Body, 300 + k, C.Green, true, C.Tan);
                    if (k == 0)
                    {   // (his flag)
                        b.Head = Node("flag", b.Body);
                        b.Head.localPosition = new Vector3(0.42f, 1.75f, 0.08f);
                        new ToyMesh().Rod(new Vector3(0, -0.3f, 0), new Vector3(0, 1.2f, 0), 0.03f, C.White, 5).Box(new Vector3(0.4f, 0.9f, 0), new Vector3(0.8f, 0.5f, 0.03f), C.Orange).Put(b.Head, "flag", false);
                    }
                    break;
                case "camper_driver": GridlockView.Person(b.Body, 321, C.Orange, false, C.Cream); break;
                default:
                {   // tourists and picnickers: loud shirts, sun hats, cameras
                    var shirts = new[] { C.Orange, C.Teal, C.Yellow, C.Wine, C.Cream, C.Blue, C.Red, C.Purple };
                    bool photo = slot == "tourist" && k % 3 != 2;
                    GridlockView.Person(b.Body, 340 + k * 3 + (slot == "picnicker" ? 100 : 0), shirts[k % shirts.Length], !photo && slot != "tourist", k % 2 == 0 ? C.Cream : (C?)null);
                    if (photo)
                        new ToyMesh().Box(new Vector3(0, 1.5f, 0.33f), new Vector3(0.26f, 0.18f, 0.14f), C.Dark).Rod(new Vector3(0, 1.5f, 0.38f), new Vector3(0, 1.5f, 0.5f), 0.07f, C.Silver, 8)
                            .Rod(new Vector3(-0.24f, 1.18f, 0), new Vector3(-0.13f, 1.46f, 0.32f), 0.065f, C.Tan).Rod(new Vector3(0.24f, 1.18f, 0), new Vector3(0.13f, 1.46f, 0.32f), 0.065f, C.Tan).Put(b.Body, "camera", false);
                    break;
                }
            }
            return b;
        }

        /// <summary>A stand-in in four parts on their joints (the meshes made once a kind; made round each joint).</summary>
        void Four(Beast b, string kind, Vector3 neck, Vector3? fore, Vector3? hind, Func<ToyMesh[]> make)
        {
            if (!_parts.TryGetValue(kind, out var p))
            {
                var t = make();
                p = new Mesh[t.Length];
                for (int i = 0; i < t.Length; i++)
                    p[i] = t[i].Done(kind);
                _parts[kind] = p;
            }
            RockMesh.Put(b.Body, kind, p[0], ToyMesh.Mat, true);
            Transform? J(string n, Vector3? at, int i)
            {
                if (at is not Vector3 v || i >= p.Length)
                    return null;
                var g = Node(n, b.Body);
                g.localPosition = v;
                RockMesh.Put(g, n, p[i], ToyMesh.Mat, true);
                return g;
            }
            b.Head = J("head", neck, 1);
            b.Fore = J("fore", fore, 2);
            b.Hind = J("hind", hind, 3);
        }

        // ------------------------------------------------------------------ the stand-ins (body, head, fore, hind)

        static readonly Quaternion Lying = Quaternion.Euler(90, 0, 0);

        internal static ToyMesh Legs(float x, float len, float r, C c, C hoof, float thigh = 1.35f)
        {
            var m = new ToyMesh();
            foreach (float s in new[] { -x, x })
                m.Lathe(new Vector3(s, -len, 0), c, new[] { (r, 0.05f), (r * 0.85f, len * 0.4f), (r * thigh, len * 0.85f), (r * 0.6f, len * 1.1f), (0f, len * 1.12f) }, 8).Lathe(new Vector3(s, -len, 0.02f), hoof, new[] { (0f, 0f), (r * 1.25f, 0f), (r * 1.05f, 0.13f), (0f, 0.15f) }, 8);
            return m;
        }

        internal static void Eyes(ToyMesh m, float x, float y, float z, float r, bool cross = false)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                m.Ball(new Vector3(s * x, y, z), r, C.White).Ball(new Vector3(s * x * 0.95f, y - r * 0.1f, z + r * 0.72f), r * 0.5f, C.Black);
                if (cross)
                    m.Box(new Vector3(s * x, y + r * 0.95f, z + r * 0.3f), new Vector3(r * 2.4f, r * 0.7f, r * 1.4f), C.Black, Quaternion.Euler(0, 0, s * 24f));
            }
        }

        static ToyMesh[] BisonParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 1.05f, -1.3f), C.Rust, new[] { (0f, 0f), (0.4f, 0.1f), (0.52f, 0.5f), (0.52f, 1.1f), (0.4f, 1.7f), (0f, 1.9f) }, 14, Lying, 1.05f);
            b.Ball(new Vector3(0, 1.32f, 0.3f), 0.68f, C.Brown).Ball(new Vector3(0, 1.12f, 0.75f), 0.55f, C.Brown);
            b.Rod(new Vector3(0, 1.25f, -1.28f), new Vector3(0, 0.75f, -1.45f), 0.05f, C.Brown).Ball(new Vector3(0, 0.7f, -1.46f), 0.12f, C.Dark, 1.5f);
            var h = new ToyMesh();
            h.Ball(new Vector3(0, -0.12f, 0.25f), 0.42f, C.Brown, 1.15f).Ball(new Vector3(0, 0.2f, 0.2f), 0.34f, C.Dark, 0.8f).Ball(new Vector3(0, -0.36f, 0.52f), 0.24f, C.Dark, 0.9f).Lathe(new Vector3(0, -1.0f, 0.35f), C.Dark, new[] { (0f, 0f), (0.13f, 0.25f), (0.22f, 0.5f) }, 8);
            foreach (float s in new[] { -1f, 1f })
                h.Rod(new Vector3(s * 0.34f, 0.08f, 0.25f), new Vector3(s * 0.62f, 0.12f, 0.28f), 0.085f, C.Cream).Lathe(new Vector3(s * 0.6f, 0.1f, 0.28f), C.Cream, new[] { (0.085f, 0f), (0.05f, 0.25f), (0f, 0.4f) }, 7, Quaternion.Euler(12, 0, s * 12f)).Ball(new Vector3(s * 0.09f, -0.32f, 0.74f), 0.05f, C.Black);
            Eyes(h, 0.2f, -0.02f, 0.58f, 0.1f, true);
            return new[] { b, h, Legs(0.32f, 0.75f, 0.13f, C.Brown, C.Black, 1.7f), Legs(0.3f, 0.75f, 0.12f, C.Rust, C.Black, 1.8f) };
        }

        static ToyMesh[] MooseParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 1.45f, -1.2f), C.Brown, new[] { (0f, 0f), (0.36f, 0.1f), (0.46f, 0.6f), (0.5f, 1.4f), (0.46f, 1.9f), (0f, 2.2f) }, 14, Lying, 1.1f).Ball(new Vector3(0, 1.72f, 0.55f), 0.46f, C.Brown);
            b.Rod(new Vector3(0, 1.6f, 0.75f), new Vector3(0, 1.8f, 1.05f), 0.28f, C.Brown, 10).Rod(new Vector3(0, 1.6f, -1.15f), new Vector3(0, 1.4f, -1.3f), 0.06f, C.Brown);
            var h = new ToyMesh();
            h.Ball(new Vector3(0, 0.1f, 0.2f), 0.27f, C.Brown).Rod(new Vector3(0, 0.05f, 0.25f), new Vector3(0, -0.2f, 0.72f), 0.19f, C.Brown, 10).Ball(new Vector3(0, -0.24f, 0.76f), 0.24f, C.Tan, 0.95f).Lathe(new Vector3(0, -0.75f, 0.2f), C.Dark, new[] { (0f, 0f), (0.09f, 0.2f), (0.12f, 0.5f) }, 7);
            foreach (float s in new[] { -1f, 1f })
            {   // the antlers: a stem, a broad palm, its points
                h.Rod(new Vector3(s * 0.12f, 0.3f, 0.12f), new Vector3(s * 0.5f, 0.48f, 0.08f), 0.055f, C.Beige).Box(new Vector3(s * 0.82f, 0.6f, 0.05f), new Vector3(0.72f, 0.09f, 0.5f), C.Beige, Quaternion.Euler(-25f, 0, s * 22f));
                for (int k = 0; k < 4; k++)
                    h.Lathe(new Vector3(s * (0.6f + 0.17f * k), 0.62f + 0.07f * k, 0.22f - 0.09f * k), C.Beige, new[] { (0.06f, 0f), (0f, 0.36f) }, 6, Quaternion.Euler(20f, 0, -s * (4f + 12f * k)));
                h.Ball(new Vector3(s * 0.1f, -0.2f, 0.96f), 0.045f, C.Black).Lathe(new Vector3(s * 0.22f, 0.2f, 0.05f), C.Brown, new[] { (0.07f, 0f), (0.09f, 0.12f), (0f, 0.3f) }, 7, Quaternion.Euler(0, 0, -s * 75f));
            }
            Eyes(h, 0.15f, 0.2f, 0.4f, 0.09f, true);
            return new[] { b, h, Legs(0.3f, 1.15f, 0.1f, C.Tan, C.Black, 1.9f), Legs(0.28f, 1.15f, 0.1f, C.Tan, C.Black, 2.1f) };
        }

        static ToyMesh[] BearParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 0.95f, -1.15f), C.Brown, new[] { (0f, 0f), (0.5f, 0.12f), (0.68f, 0.6f), (0.7f, 1.2f), (0.55f, 1.85f), (0f, 2.15f) }, 16, Lying).Ball(new Vector3(0, 1.2f, -1.15f), 0.15f, C.Brown).Ball(new Vector3(0, 0.72f, 0.35f), 0.52f, C.Tan, 0.75f);
            var h = new ToyMesh();
            h.Ball(new Vector3(0, 0.12f, 0.2f), 0.44f, C.Brown).Ball(new Vector3(0, 0.0f, 0.55f), 0.23f, C.Tan, 0.85f).Ball(new Vector3(0, 0.09f, 0.75f), 0.09f, C.Black).Box(new Vector3(0, -0.12f, 0.62f), new Vector3(0.26f, 0.05f, 0.2f), C.Wine);
            foreach (float s in new[] { -1f, 1f })
            {
                h.Ball(new Vector3(s * 0.32f, 0.48f, 0.12f), 0.15f, C.Brown).Ball(new Vector3(s * 0.31f, 0.48f, 0.2f), 0.09f, C.Tan);
                h.Lathe(new Vector3(s * 0.09f, -0.12f, 0.7f), C.White, new[] { (0.035f, 0f), (0f, 0.1f) }, 5, Quaternion.Euler(180, 0, 0));
            }
            Eyes(h, 0.16f, 0.25f, 0.57f, 0.085f, true);
            ToyMesh Paws(float len)
            {
                var m = Legs(0.42f, len, 0.19f, C.Brown, C.Dark, 1.3f);
                foreach (float s in new[] { -0.42f, 0.42f })
                    for (int k = -1; k <= 1; k++)
                        m.Lathe(new Vector3(s + k * 0.1f, -len + 0.08f, 0.2f), C.Cream, new[] { (0.045f, 0f), (0f, 0.2f) }, 5, Quaternion.Euler(105, 0, 0));
                return m;
            }
            return new[] { b, h, Paws(0.75f), Paws(0.7f) };
        }

        static ToyMesh[] RaccoonParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 0.27f, -0.27f), C.Grey, new[] { (0f, 0f), (0.13f, 0.04f), (0.17f, 0.2f), (0.14f, 0.45f), (0f, 0.55f) }, 10, Lying);
            for (int k = 0; k < 5; k++)
                b.Ball(new Vector3(0, 0.3f + 0.035f * k, -0.3f - 0.085f * k), 0.085f - 0.006f * k, k % 2 == 0 ? C.Grey : C.Black);
            var h = new ToyMesh().Ball(new Vector3(0, 0.03f, 0.05f), 0.15f, C.Grey).Box(new Vector3(0, 0.05f, 0.15f), new Vector3(0.25f, 0.07f, 0.09f), C.Black).Ball(new Vector3(0, -0.02f, 0.18f), 0.07f, C.White).Ball(new Vector3(0, 0f, 0.25f), 0.028f, C.Black)
                .Ball(new Vector3(-0.1f, 0.16f, 0.02f), 0.05f, C.Dark).Ball(new Vector3(0.1f, 0.16f, 0.02f), 0.05f, C.Dark);
            Eyes(h, 0.06f, 0.06f, 0.18f, 0.03f);
            return new[] { b, h, Legs(0.08f, 0.2f, 0.035f, C.Dark, C.Black), Legs(0.08f, 0.2f, 0.035f, C.Dark, C.Black) };
        }

        static ToyMesh[] DeerParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 0.9f, -0.62f), C.Tan, new[] { (0f, 0f), (0.17f, 0.06f), (0.22f, 0.4f), (0.22f, 0.85f), (0.14f, 1.15f), (0f, 1.25f) }, 12, Lying).Ball(new Vector3(0, 0.78f, 0f), 0.17f, C.Cream, 0.7f).Ball(new Vector3(0, 1.0f, -0.66f), 0.09f, C.White, 1.4f);
            var h = new ToyMesh().Rod(new Vector3(0, -0.12f, -0.06f), new Vector3(0, 0.32f, 0.12f), 0.085f, C.Tan).Ball(new Vector3(0, 0.36f, 0.16f), 0.115f, C.Tan).Rod(new Vector3(0, 0.35f, 0.18f), new Vector3(0, 0.29f, 0.36f), 0.065f, C.Tan).Ball(new Vector3(0, 0.29f, 0.38f), 0.045f, C.Black);
            foreach (float s in new[] { -1f, 1f })
                h.Lathe(new Vector3(s * 0.09f, 0.42f, 0.12f), C.Tan, new[] { (0.03f, 0f), (0.05f, 0.08f), (0f, 0.18f) }, 6, Quaternion.Euler(0, 0, -s * 60f)).Rod(new Vector3(s * 0.05f, 0.45f, 0.14f), new Vector3(s * 0.17f, 0.72f, 0.08f), 0.018f, C.Beige, 5).Rod(new Vector3(s * 0.12f, 0.6f, 0.11f), new Vector3(s * 0.12f, 0.76f, 0.24f), 0.015f, C.Beige, 5);
            Eyes(h, 0.08f, 0.39f, 0.22f, 0.032f);
            return new[] { b, h, Legs(0.12f, 0.75f, 0.035f, C.Tan, C.Black, 1.9f), Legs(0.12f, 0.75f, 0.035f, C.Tan, C.Black, 2.4f) };
        }

        static ToyMesh[] SquirrelParts()
        {
            var b = new ToyMesh().Ball(new Vector3(0, 0.12f, 0), 0.09f, C.Rust, 1.2f).Ball(new Vector3(0, 0.13f, 0.05f), 0.065f, C.Cream, 1.2f);
            for (int k = 0; k < 4; k++)
                b.Ball(new Vector3(0, 0.1f + 0.075f * k, -0.12f - 0.035f * (k % 3)), 0.065f + 0.008f * k, C.Orange);
            var h = new ToyMesh().Ball(new Vector3(0, 0.05f, 0), 0.075f, C.Rust).Ball(new Vector3(-0.045f, 0.13f, 0), 0.025f, C.Rust, 1.6f).Ball(new Vector3(0.045f, 0.13f, 0), 0.025f, C.Rust, 1.6f);
            Eyes(h, 0.035f, 0.07f, 0.055f, 0.02f);
            return new[] { b, h };
        }

        static ToyMesh[] GooseParts()
        {
            var b = new ToyMesh();
            b.Lathe(new Vector3(0, 0.42f, -0.38f), C.Beige, new[] { (0f, 0f), (0.08f, 0.06f), (0.19f, 0.3f), (0.18f, 0.55f), (0f, 0.75f) }, 10, Lying, 0.95f).Ball(new Vector3(0, 0.38f, 0.16f), 0.16f, C.Cream);
            foreach (float s in new[] { -0.08f, 0.08f })
                b.Rod(new Vector3(s, 0.02f, 0), new Vector3(s, 0.3f, 0), 0.022f, C.Orange, 5).Box(new Vector3(s, 0.02f, 0.05f), new Vector3(0.12f, 0.03f, 0.16f), C.Orange);
            var h = new ToyMesh().Rod(new Vector3(0, -0.06f, 0), new Vector3(0, 0.3f, 0.07f), 0.05f, C.Black).Ball(new Vector3(0, 0.33f, 0.09f), 0.08f, C.Black).Box(new Vector3(0, 0.29f, 0.09f), new Vector3(0.165f, 0.05f, 0.08f), C.White).Lathe(new Vector3(0, 0.32f, 0.14f), C.Orange, new[] { (0.045f, 0f), (0.02f, 0.13f), (0f, 0.14f) }, 7, Lying);
            Eyes(h, 0.045f, 0.37f, 0.14f, 0.022f, true);
            ToyMesh Wing(float s) => new ToyMesh().Box(new Vector3(s * 0.2f, 0, -0.05f), new Vector3(0.42f, 0.04f, 0.34f), C.Beige).Box(new Vector3(s * 0.42f, 0, -0.1f), new Vector3(0.26f, 0.03f, 0.26f), C.Brown);
            return new[] { b, h, Wing(-1f), Wing(1f) };
        }

        static ToyMesh[] EagleParts()
        {
            var b = new ToyMesh().Lathe(new Vector3(0, 0, -0.4f), C.Brown, new[] { (0f, 0f), (0.09f, 0.1f), (0.14f, 0.4f), (0.1f, 0.7f), (0f, 0.78f) }, 9, Lying, 0.8f).Box(new Vector3(0, 0, -0.45f), new Vector3(0.3f, 0.03f, 0.3f), C.White);
            var h = new ToyMesh().Ball(new Vector3(0, 0, 0.08f), 0.1f, C.White).Lathe(new Vector3(0, 0, 0.16f), C.Gold, new[] { (0.045f, 0f), (0f, 0.14f) }, 6, Quaternion.Euler(110, 0, 0));
            ToyMesh Wing(float s) => new ToyMesh().Box(new Vector3(s * 0.3f, 0, 0), new Vector3(0.62f, 0.05f, 0.42f), C.Brown).Box(new Vector3(s * 0.8f, 0, -0.06f), new Vector3(0.5f, 0.035f, 0.3f), C.Dark);
            return new[] { b, h, Wing(-1f), Wing(1f) };
        }

        // ------------------------------------------------------------------ who's where

        static readonly Vec2 Graze = V(-65.5, -92), Meadow = V(97, 7);
        readonly List<Vec2> _karts = new List<Vec2>();
        double _herdRun;

        /// <summary>The ones that are nobody's hazard (the hazards' own are made with them, in .Hazards).</summary>
        void Beasts()
        {
            foreach (var slot in T.Slots)
                for (int k = 0; k < slot.Count; k++)
                {
                    float h1 = Hs(k, 1, 9401), h2 = Hs(k, 2, 9401);
                    switch (slot.Id)
                    {
                        case "bison_far":
                        {   // (each on a ring of its own round the meadow's middle)
                            var b = Rig(slot.Id, k);
                            b.Angle = k * 2.4f;
                            b.Home = V(3.4 + 1.7 * (k % 4), 0);
                            break;
                        }
                        case "deer":
                        {
                            for (int q = 0; q < 60; q++)
                            {
                                double s = T.LapLen * Hs(k, q + 10, 9402);
                                var d = Going(s);
                                var p = T.AtLap(s) + new Vec2(-d.Y, d.X) * ((q % 2 == 0 ? 1f : -1f) * 12f);
                                if (!TreeOk(p, 1.0) || Lie(p) < 0.0 || LaneNear(p))
                                    continue;
                                var b = Rig(slot.Id, k);
                                b.Home = p;
                                b.Face = Vec2.Normalize(p - OnRoad(p));
                                Claim(p, 1.0);
                                break;
                            }
                            break;
                        }
                        case "eagle": Rig(slot.Id, k).Angle = k * Mathf.PI; break;
                        case "squirrel":
                            if (_trunks.Count > 0)
                            {
                                var b = Rig(slot.Id, k);
                                b.Home = _trunks[(int)(_trunks.Count * (k + h1) / slot.Count) % _trunks.Count];
                                b.Face = Vec2.Normalize(OnRoad(b.Home) - b.Home);
                            }
                            break;
                        case "tourist":
                        {
                            var r = k < 6 ? ParkTrack.Lookout.Grow(-1.2f) : k < 14 ? ParkTrack.Campground.Grow(-1.6f) : ParkTrack.Gate;
                            var p = r.Position + V(r.Size.X * h1, r.Size.Y * h2);
                            if (k < 6)
                                p = V(r.Position.X + 2.0 + 2.1 * k, r.Position.Y + 1.4 + 1.2 * h2);
                            else if (k >= 14)
                                p = V((k % 2 == 0 ? -1 : 1) * (8.2 + 0.6 * h1), 4.0 + 5.5 * (k - 14));
                            var b = Rig(slot.Id, k);
                            b.Home = p;
                            b.Face = k < 6 ? V(0.3 * (h1 - 0.5), -1) : Vec2.Normalize(OnRoad(p) - p);
                            break;
                        }
                        case "picnicker":
                        {
                            var b = Rig(slot.Id, k);
                            b.Home = ParkTrack.Campground.Position + (k < 2 ? V(8.5, 4.5) : V(23, 5)) + V(k % 2 == 0 ? -1.6 : 1.6, 0.3);
                            b.Face = V(k % 2 == 0 ? 1 : -1, 0);
                            break;
                        }
                        case "ranger":
                        {
                            var b = Rig(slot.Id, k);
                            b.Home = k == 0 ? V(7.6, 5.0) : MidOf(ParkTrack.Lookout) + V(4.5, 0.5);
                            b.Face = k == 0 ? V(-1, 0.6) : V(0.35, -1);
                            break;
                        }
                    }
                }
        }

        /// <summary>Its legs at phase ph, amp degrees; a gallop swings the pairs against each other.</summary>
        static void Step(Beast b, float ph, float amp)
        {
            if (b.Fore != null)
                b.Fore.localRotation = Quaternion.Euler(amp * Mathf.Sin(ph), 0, 0);
            if (b.Hind != null)
                b.Hind.localRotation = Quaternion.Euler(-amp * Mathf.Sin(ph + 0.6f), 0, 0);
        }

        /// <summary>Put it at p facing d; run 0 (grazing) .. 1 (flat out): legs, a bounding body, its head down to eat or to charge.</summary>
        void Go(Beast b, Vec2 p, Vec2 d, float run, float now, double lift = 0.0, float size = 1f, float graze = 1f)
        {
            float ph = now * b.Stride + b.K * 1.9f, eat = graze * (1f - run) * (0.65f + 0.35f * Mathf.Sin(now * 0.7f + b.K * 2f));
            b.Body.localPosition = U(p, Lie(p) + lift + 0.17 * run * Math.Abs(Math.Sin(ph * 0.5)));
            b.Body.localRotation = Along(d) * Quaternion.Euler(7f * run * Mathf.Sin(ph), 0, 0);
            b.Body.localScale = Vector3.one * size;
            Step(b, ph, 38f * run);
            if (b.Head != null)
                b.Head.localRotation = Quaternion.Euler(run * (16f + 6f * Mathf.Sin(ph)) + eat * 42f, (1f - run) * 14f * Mathf.Sin(now * 0.5f + b.K), 0);
        }

        void BeastFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            float herd = (float)ParkMotion.Herd(T.Erupt, t), dt = Time.deltaTime;
            _herdRun += herd * dt;
            foreach (var b in _beasts)
            {
                float ph = b.K * 1.7f;
                switch (b.Slot)
                {
                    case "bison_far":
                    {
                        float r = b.Home.X, a = b.Angle + (float)_herdRun * 5.5f / r + 0.01f * now;
                        var p = Meadow + V(Math.Cos(a) * r, Math.Sin(a) * r);
                        var round = V(-Math.Sin(a), Math.Cos(a));
                        Go(b, p, round, herd, now);
                        break;
                    }
                    case "deer":
                    {
                        bool near = _karts.Exists(k => Vec2.DistanceSquared(k, b.Home) < 420f);
                        b.Busy = Mathf.MoveTowards(b.Busy, near || herd > 0.3f ? 1f : 0f, dt * (near ? 0.9f : 0.12f));
                        float run = b.Busy > 0.02f && b.Busy < 0.98f ? 1f : 0f;
                        Go(b, b.Home + b.Face * (9f * b.Busy), near || b.Busy > 0.9f ? b.Face : run > 0f ? -b.Face : -b.Face, run, now, run * 0.5 * Math.Abs(Math.Sin(now * 5.0 + ph)), 1f, b.Busy < 0.02f ? 0.8f : 0f);
                        break;
                    }
                    case "eagle":
                    {
                        float a = now * 0.35f + b.Angle;
                        var c = MidOf(ParkTrack.Lookout) + V(4, -6);
                        var p = c + V(Math.Cos(a) * 15.0, Math.Sin(a) * 11.0);
                        b.Body.localPosition = U(p, Lie(MidOf(ParkTrack.Lookout)) + 12.0 + 1.5 * Math.Sin(a * 2.0));
                        b.Body.localRotation = Along(V(-Math.Sin(a), Math.Cos(a))) * Quaternion.Euler(0, 0, 22f);
                        float flap = Mathf.Max(0f, Mathf.Sin(now * 0.8f + b.Angle)) * 26f * Mathf.Sin(now * 9f);
                        b.Fore!.localRotation = Quaternion.Euler(0, 0, -8f - flap);
                        b.Hind!.localRotation = Quaternion.Euler(0, 0, 8f + flap);
                        break;
                    }
                    case "squirrel":
                    {
                        bool near = _karts.Exists(k => Vec2.DistanceSquared(k, b.Home) < 200f);
                        b.Busy = Mathf.MoveTowards(b.Busy, near ? 1f : 0f, dt * (near ? 1.6f : 0.25f));
                        var foot = b.Home + b.Face * 0.42f;
                        bool up = b.Busy > 0.04f;
                        b.Body.localPosition = U(foot, Lie(foot) + 3.6 * b.Busy + (up ? 0.0 : 0.05 * Math.Abs(Math.Sin(now * 5.0 + ph))));
                        b.Body.localRotation = Along(b.Face) * (up ? Quaternion.Euler(near ? -90f : 90f, 0, 12f * Mathf.Sin(now * (Calm.On ? 9f : 26f))) : Quaternion.identity);
                        break;
                    }
                    case "tourist":
                    case "picnicker":
                    {
                        // dives aside for a kart; round and round in the stampede; otherwise holds a pose and shuffles
                        bool near = _karts.Exists(k => Vec2.DistanceSquared(k, b.Home) < 46f);
                        b.Busy = Mathf.MoveTowards(b.Busy, near ? 1f : 0f, dt * (near ? 5f : 0.7f));
                        float a = now * (2.6f + 0.5f * Hs(b.K, 3, 9401)) + ph, chase = b.Slot == "picnicker" ? Chase(t) : 0f;
                        var p = b.Home + V(Math.Cos(a) - 1.0, Math.Sin(a)) * (0.9f * herd) - b.Face * (b.Slot == "tourist" ? 1.3f * b.Busy : 0f);
                        var face = herd > 0.15f ? V(-Math.Sin(a), Math.Cos(a)) : b.Face;
                        if (chase > 0f)
                        {
                            var to = CampSide(b.K);
                            p = Vec2.Lerp(b.Home, to, chase);
                            face = Vec2.Normalize(to - b.Home);
                        }
                        float hop = Mathf.Max(herd, Mathf.Max(b.Busy, chase > 0f ? 1f : 0f));
                        b.Body.localPosition = U(p, Lie(p) + 0.14 * hop * Math.Abs(Math.Sin(now * (Calm.On ? 5.5 : 11.0) + ph)) + 0.5 * Math.Sin(Math.PI * b.Busy) + (b.K < 6 && b.Slot == "tourist" ? 0.14 : 0.0));
                        b.Body.localRotation = Along(face) * Quaternion.Euler(-50f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, b.Busy)) + 3f * Mathf.Sin(now * 1.3f + ph), 6f * Mathf.Sin(now * 0.6f + ph), hop * 8f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f) + ph));
                        break;
                    }
                    case "ranger":
                    {
                        b.Body.localPosition = U(b.Home, Lie(b.Home) + (b.K == 1 ? 0.14 : 0.0) + 0.08 * herd * Math.Abs(Math.Sin(now * (Calm.On ? 6 : 12.0))));
                        b.Body.localRotation = Along(b.Face) * Quaternion.Euler(0, 9f * Mathf.Sin(now * 0.9f), 3f * Mathf.Sin(now * 2f));
                        if (b.Head != null)
                            b.Head.localRotation = Quaternion.Euler(0, 0, 38f * Mathf.Sin(Beat(b.Head, now, 4f + 5f * herd)));
                        break;
                    }
                }
            }
            if (_fire != null)
                _fire.localScale = Calm.On ? new Vector3(1f + 0.03f * Mathf.Sin(now * 1.3f), 1f + 0.05f * Mathf.Sin(now * 1.1f), 1f + 0.03f * Mathf.Cos(now * 1.2f))
                    : new Vector3(1f + 0.15f * Mathf.Sin(now * 13f), 1f + 0.3f * Mathf.Sin(now * 9f) * Mathf.Sin(now * 5.3f), 1f + 0.15f * Mathf.Cos(now * 11f));
        }

        /// <summary>How far after the raccoons the picnickers have got: out as they make off, back when they've gone.</summary>
        float Chase(double t)
        {
            var h = T.Hazards.Find(x => x.Id == "raccoons");
            return h == null ? 0f : (float)ManorMotion.Out(h, t, 1.0, 2.0);
        }

        /// <summary>As far as they go: short of the road's edge.</summary>
        Vec2 CampSide(int k)
        {
            var h = T.Hazards.Find(x => x.Id == "raccoons")!;
            var d = Vec2.Normalize(h.B - h.A);
            Vec2 end = Vec2.Distance(h.A, MidOf(ParkTrack.Campground)) < Vec2.Distance(h.B, MidOf(ParkTrack.Campground)) ? h.A : h.B;
            return end + new Vec2(-d.Y, d.X) * (1.3f * (k - 1.5f)) + (end == h.A ? -d : d) * 0.6f;
        }
    }
}
