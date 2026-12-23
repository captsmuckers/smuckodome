using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>How one item looks: its size, how several of it sit together (the ammo you can count), and its code-made shape. A
    /// later item is one more row in <see cref="KartWeaponArt.Rows"/>.</summary>
    public sealed class KartArtRow
    {
        /// <summary>Metres, its longest side.</summary>
        public float Size = 1.4f;
        /// <summary>A long gun: carried muzzle up, leveled to fire. Otherwise it stands upright.</summary>
        public bool Gun;
        /// <summary>Where each round's own copy sits (relative, in sizes); null: one piece whatever's left.</summary>
        public Vector3[]? Copies;
        /// <summary>A belt of brass hangs off it, as long as what's left in it (rounds when full).</summary>
        public int Belt;
        /// <summary>The pack's guns are flat as cards: this much thicker (across, up).</summary>
        public Vector2 Fat = Vector2.one;
        /// <summary>Always the code-made one, whatever a pack has.</summary>
        public bool Own;
        /// <summary>The pack model's turn to point it up +Z, before it's sized.</summary>
        public Vector3 PackTurn;
        /// <summary>The stand-in (and the only look of the ones no pack has): +Z ahead, y up, about 1 long.</summary>
        public Action<KartKit> Kit = _ => { };
    }

    /// <summary>
    /// The weapons' looks. Real guns from the packs where they're installed (<c>Models/kart/item/&lt;id&gt;</c>, made and
    /// repainted by Editor/ThirdPartySetup.KartItems.cs), else a chunky code-made one of the same shape; the drums, bottles,
    /// speaker and flying things are always code-made. Everything is far oversize: a kart is seen from seven metres.
    /// </summary>
    public static partial class KartWeaponArt
    {
        public static readonly Color Red = new Color(1f, 0.06f, 0.05f), Orange = new Color(1f, 0.42f, 0.02f), Green = new Color(0.12f, 0.9f, 0.1f), Blue = new Color(0.05f, 0.35f, 1f);
        static readonly Color[] Kinds = { Red, Orange, Green, Blue };
        public static Color Of(KartClass c) => Kinds[(int)c];

        static readonly Color Steel = new Color(0.62f, 0.68f, 0.76f), Dark = new Color(0.2f, 0.22f, 0.27f), Brass = new Color(1f, 0.74f, 0.2f), Wood = new Color(0.78f, 0.4f, 0.14f),
            Bone = new Color(0.93f, 0.9f, 0.82f), Black = new Color(0.05f, 0.05f, 0.06f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 P(float r, float y) => new Vector2(r, y);

        public static readonly Dictionary<string, KartArtRow> Rows = new Dictionary<string, KartArtRow>
        {
            ["minigun"] = new KartArtRow { Size = 1.55f, Gun = true, Belt = 25, Kit = Minigun },
            ["shotgun"] = new KartArtRow { Size = 1.7f, Gun = true, Belt = 2, Fat = new Vector2(2.4f, 1.35f), Kit = Shotgun },
            ["uzis"] = new KartArtRow { Size = 1.0f, Gun = true, Belt = 30, Fat = new Vector2(2.4f, 1.15f), Kit = Uzi },
            ["rpg"] = new KartArtRow { Size = 1.9f, Gun = true, Fat = new Vector2(1.45f, 1.3f), Kit = Rpg },
            ["molotov"] = new KartArtRow { Size = 0.85f, Copies = new[] { V(0, 0, 0), V(-0.05f, 0, -0.45f) }, Kit = Bottle },
            ["crude"] = new KartArtRow { Size = 0.8f, Copies = new[] { V(0, 0, -0.42f), V(0, 0, 0.42f), V(0, 0.85f, 0) }, Kit = k => Drum(k, Green) },
            ["mines"] = new KartArtRow { Size = 0.8f, Copies = new[] { V(0, 0, 0), V(0, 0.36f, 0), V(0, 0.72f, 0) }, Kit = Mine },
            ["revolver"] = new KartArtRow { Size = 1.25f, Gun = true, Belt = 3, Fat = new Vector2(1.5f, 1.15f), Kit = Revolver },
            ["flamer"] = new KartArtRow { Size = 1.25f, Kit = Flamer },
            ["clingy"] = new KartArtRow { Size = 1.5f, Gun = true, Kit = Clingy },
            ["gunship"] = new KartArtRow { Size = 1.5f, Kit = Heli },
            ["safe"] = new KartArtRow { Size = 0.95f, Kit = Safe },
            ["sticky"] = new KartArtRow { Size = 0.9f, Kit = Sticky },
            ["smoke"] = new KartArtRow { Size = 0.85f, Copies = new[] { V(0, 0, 0), V(0, 0, -0.5f) }, Kit = SmokeCan },
            ["tank"] = new KartArtRow { Size = 1.5f, Own = true, Kit = Tank },
            ["police"] = new KartArtRow { Size = 1.5f, Own = true, Kit = Police },
            ["zombies"] = new KartArtRow { Size = 1.25f, Kit = Crate },
            ["truck"] = new KartArtRow { Size = 5f, Own = true, Kit = Truck },   // (no item: the arms truck)
            ["ball"] = new KartArtRow { Size = 1.1f, Kit = k => { IronBall(k); k.Chain(V(0, 0.95f, 0), 0.5f, Steel, 0.16f); } },
            ["phone"] = new KartArtRow { Size = 1.35f, Kit = Phone },   // (KartLilithView.cs)
            ["shield"] = new KartArtRow { Size = 1.25f, Kit = Shield },
            ["speaker"] = new KartArtRow { Size = 1.2f, Kit = Speaker },
            ["decoy"] = new KartArtRow { Size = 1.15f, Kit = k => { Gas(k, new Color(0.95f, 0.2f, 0.55f)); k.Chain(V(0, 0.95f, 0), 0.42f, Dark, 0.12f); } },
            ["huffer"] = new KartArtRow { Size = 0.95f, Copies = new[] { V(0, 0, 0), V(0, 0, -0.42f), V(0, 0, 0.42f) }, Kit = k => Gas(k, Blue) },
            ["strapon"] = new KartArtRow { Size = 2.5f, Gun = true, Kit = Moon, PackTurn = new Vector3(90f, 0f, 0f) },
        };

        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        static Mesh Kit(string id, Action<KartKit> make)
        {
            if (_meshes.TryGetValue(id, out var m) && m != null)
                return m;
            var k = new KartKit();
            make(k);
            return _meshes[id] = k.ToMesh("kart " + id);
        }

        /// <summary>The weapon under parent, its middle at the origin, +Z ahead, size metres on its longest side (0: its own).
        /// The pack's model, or the code-made one.</summary>
        public static GameObject Make(Transform parent, string id, float size = 0f)
        {
            var row = Rows[id];
            if (size <= 0f)
                size = row.Size;
            var holder = new GameObject("weapon " + id);
            holder.transform.SetParent(parent, false);
            GameObject body;
            Bounds b;
            if (!row.Own && Models.Load("kart/item/" + id) is { } pack)
            {
                body = Object.Instantiate(pack);
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(row.PackTurn));
                b = BoundsOf(body);
            }
            else
            {
                var mesh = Kit(id, row.Kit);
                body = KartKit.Put(null!, id, mesh, KartKit.Paint);
                b = mesh.bounds;
            }
            float s = size / Mathf.Max(b.size.x, b.size.y, b.size.z);
            var rot = body.transform.localRotation;
            var scale = body.transform.localScale;
            body.transform.SetParent(holder.transform, false);
            body.transform.localRotation = rot;
            body.transform.localScale = scale * s;
            body.transform.localPosition = -b.center * s;
            if (row.Fat != Vector2.one && body.GetComponent<MeshFilter>() == null)   // (the packs')
                holder.transform.localScale = new Vector3(row.Fat.x, row.Fat.y, 1f);
            return holder;
        }

        /// <summary>A named shape that isn't an item (a rocket in flight, a hook's lamp...).</summary>
        public static GameObject Shape(Transform parent, string id, Action<KartKit> make, bool shadow = true) => KartKit.Put(parent, id, Kit(id, make), KartKit.Paint, shadow);

        static Bounds BoundsOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ the code-made ones

        static void Minigun(KartKit k)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var o = V(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.075f;
                k.Rod(o + V(0, 0, -0.05f), o + V(0, 0, 0.62f), 0.03f, Steel, -1f, 7);
            }
            foreach (float z in new[] { 0.02f, 0.3f, 0.56f })
                k.Rod(V(0, 0, z), V(0, 0, z + 0.05f), 0.125f, Dark, -1f, 12);
            k.Box(V(0, 0, -0.2f), V(0.24f, 0.24f, 0.34f), Red);
            k.Box(V(0, 0.17f, -0.2f), V(0.06f, 0.12f, 0.22f), Dark);
            k.Box(V(0, -0.2f, -0.24f), V(0.08f, 0.22f, 0.1f), Dark, Quaternion.Euler(15, 0, 0));
        }

        static void Shotgun(KartKit k)
        {
            k.Rod(V(0, 0.03f, -0.05f), V(0, 0.03f, 0.55f), 0.034f, Steel);
            k.Rod(V(0, -0.045f, -0.05f), V(0, -0.045f, 0.5f), 0.03f, Dark);
            k.Box(V(0, -0.04f, 0.24f), V(0.095f, 0.09f, 0.22f), Wood);
            k.Box(V(0, 0, -0.14f), V(0.09f, 0.14f, 0.26f), Steel);
            k.Box(V(0, -0.075f, -0.4f), V(0.08f, 0.15f, 0.32f), Wood, Quaternion.Euler(-12, 0, 0));
        }

        static void Uzi(KartKit k)
        {
            k.Box(V(0, 0.05f, 0), V(0.14f, 0.17f, 0.7f), Steel);
            k.Rod(V(0, 0.05f, 0.35f), V(0, 0.05f, 0.5f), 0.045f, Dark);
            k.Box(V(0, -0.2f, 0), V(0.12f, 0.36f, 0.16f), Dark);
            k.Box(V(0, -0.45f, 0), V(0.09f, 0.22f, 0.11f), Brass);
            k.Box(V(0, 0.16f, -0.1f), V(0.05f, 0.06f, 0.1f), Red);
            k.Box(V(0, 0.02f, -0.44f), V(0.08f, 0.24f, 0.05f), Dark);
        }

        static void Rpg(KartKit k)
        {
            k.Rod(V(0, 0, -0.5f), V(0, 0, 0.3f), 0.05f, Wood);
            k.Rod(V(0, 0, -0.62f), V(0, 0, -0.45f), 0.1f, Dark, 0.05f);
            k.Rod(V(0, 0, -0.02f), V(0, 0, 0.12f), 0.062f, Dark);
            k.Box(V(0, -0.13f, 0.02f), V(0.05f, 0.18f, 0.07f), Dark);
            k.Box(V(0, -0.13f, -0.16f), V(0.05f, 0.18f, 0.07f), Dark);
            k.Turn(V(0, 0, 0.3f), Vector3.forward, Orange, 12, P(0.04f, 0f), P(0.11f, 0.1f), P(0.11f, 0.17f), P(0.02f, 0.4f), P(0f, 0.41f));
        }

        static void Bottle(KartKit k)
        {
            var glass = new Color(0.12f, 0.62f, 0.25f);
            k.Turn(V(0, -0.5f, 0), Vector3.up, glass, 12, P(0.17f, 0f), P(0.19f, 0.03f), P(0.19f, 0.5f), P(0.07f, 0.68f), P(0.07f, 0.86f));
            k.Turn(V(0, -0.36f, 0), Vector3.up, Bone, 12, P(0.196f, 0f), P(0.196f, 0.24f));
            k.Turn(V(0, -0.29f, 0), Vector3.up, Red, 12, P(0.2f, 0f), P(0.2f, 0.08f));
            k.Box(V(0, 0.4f, 0.03f), V(0.09f, 0.2f, 0.09f), Bone, Quaternion.Euler(12, 20, 8));
            k.Add(KartKit.Flame, Matrix4x4.TRS(V(0, 0.44f, 0), Quaternion.identity, V(0.7f, 0.42f, 0.7f)), Orange);
            k.Add(KartKit.Flame, Matrix4x4.TRS(V(0, 0.42f, 0), Quaternion.identity, V(0.42f, 0.27f, 0.42f)), new Color(1f, 0.92f, 0.3f));
        }

        static void Drum(KartKit k, Color c)
        {
            k.Turn(V(0, -0.5f, 0), Vector3.up, c, 16, P(0.33f, 0f), P(0.33f, 1f));
            foreach (float y in new[] { -0.5f, -0.18f, 0.14f, 0.46f })
                k.Turn(V(0, y, 0), Vector3.up, Dark, 16, P(0.36f, 0f), P(0.36f, 0.05f));
            // it leaks: black runs down its sides
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.257f;
                k.Box(V(Mathf.Cos(a) * 0.335f, 0.28f - i % 3 * 0.09f, Mathf.Sin(a) * 0.335f), V(0.05f, 0.36f + i % 3 * 0.18f, 0.12f), Black, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0));
            }
            k.Turn(V(0, 0.5f, 0), Vector3.up, Black, 16, P(0.29f, 0f), P(0.29f, 0.015f));
        }

        static void Mine(KartKit k)
        {
            k.Turn(V(0, -0.13f, 0), Vector3.up, new Color(0.45f, 0.55f, 0.22f), 14, P(0.42f, 0f), P(0.5f, 0.06f), P(0.5f, 0.13f), P(0.36f, 0.19f));
            k.Turn(V(0, 0.06f, 0), Vector3.up, Dark, 14, P(0.24f, 0f), P(0.2f, 0.06f));
            k.Turn(V(0, 0.12f, 0), Vector3.up, Red, 10, P(0.09f, 0f), P(0.07f, 0.06f));
        }

        static void Shield(KartKit k)
        {
            // a curved plate: five slats
            for (int i = -2; i <= 2; i++)
            {
                float a = i * 11f;
                k.Box(V(Mathf.Sin(a * Mathf.Deg2Rad) * 0.75f, 0, Mathf.Cos(a * Mathf.Deg2Rad) * 0.75f - 0.75f), V(0.155f, 1f, 0.05f), i % 2 == 0 ? Steel : new Color(0.5f, 0.56f, 0.66f), Quaternion.Euler(0, a, 0), 0.015f);
            }
            k.Box(V(0, 0.26f, 0.035f), V(0.36f, 0.13f, 0.03f), Black);
            k.Box(V(0, -0.12f, 0.04f), V(0.52f, 0.1f, 0.03f), Brass);
        }

        static void Speaker(KartKit k)
        {
            k.Box(V(0, 0, 0), V(0.72f, 1f, 0.44f), new Color(0.5f, 0.16f, 0.72f));
            foreach (float s in new[] { -1f, 1f })   // both faces: it's loud all round
            {
                var f = V(0, 0, s);
                foreach (var (y, r) in new[] { (-0.18f, 0.29f), (0.29f, 0.15f) })
                {
                    k.Turn(V(0, y, s * 0.2f), f, Bone, 16, P(r + 0.03f, 0f), P(r + 0.03f, 0.05f));
                    k.Turn(V(0, y, s * 0.24f), f, Dark, 16, P(r, 0f), P(r * 0.94f, 0.02f));
                    k.Turn(V(0, y, s * 0.25f), f, Brass, 10, P(r * 0.36f, 0f), P(r * 0.2f, 0.06f));
                }
            }
        }

        static void Gas(KartKit k, Color c)
        {
            k.Turn(V(0, -0.5f, 0), Vector3.up, c, 14, P(0.2f, 0f), P(0.24f, 0.05f), P(0.24f, 0.66f), P(0.16f, 0.79f), P(0.07f, 0.84f));
            k.Turn(V(0, -0.2f, 0), Vector3.up, Bone, 14, P(0.247f, 0f), P(0.247f, 0.14f));
            k.Rod(V(0, 0.32f, 0), V(0, 0.44f, 0), 0.055f, Brass);
            k.Rod(V(-0.11f, 0.42f, 0), V(0.11f, 0.42f, 0), 0.04f, Red);
        }

        /// <summary>The moon rocket, nose to +Z.</summary>
        static void Moon(KartKit k)
        {
            k.Turn(V(0, 0, -0.42f), Vector3.forward, Bone, 14, P(0.09f, 0f), P(0.105f, 0.05f), P(0.105f, 0.62f), P(0.07f, 0.78f), P(0.02f, 0.92f), P(0f, 0.93f));
            foreach (float z in new[] { -0.3f, 0.1f })
                k.Turn(V(0, 0, z), Vector3.forward, Red, 14, P(0.109f, 0f), P(0.109f, 0.07f));
            for (int i = 0; i < 4; i++)
                k.Box(Quaternion.Euler(0, 0, i * 90) * V(0.15f, 0, -0.38f), V(0.14f, 0.025f, 0.2f), Red, Quaternion.Euler(0, 0, i * 90) * Quaternion.Euler(0, 18, 0), 0.01f);
            k.Rod(V(0, 0, -0.42f), V(0, 0, -0.5f), 0.06f, Dark, 0.09f);
        }

        /// <summary>BLUNT MESSAGE in flight, and the shape on an orange hook: a fat warhead, fins.</summary>
        public static void Rocket(KartKit k)
        {
            k.Turn(V(0, 0, -0.35f), Vector3.forward, Bone, 12, P(0.1f, 0f), P(0.1f, 0.45f));
            k.Turn(V(0, 0, 0.08f), Vector3.forward, Orange, 14, P(0.1f, 0f), P(0.18f, 0.08f), P(0.18f, 0.2f), P(0.1f, 0.38f), P(0f, 0.45f));
            k.Turn(V(0, 0, 0.02f), Vector3.forward, Dark, 12, P(0.12f, 0f), P(0.12f, 0.06f));
            for (int i = 0; i < 4; i++)
                k.Box(Quaternion.Euler(0, 0, i * 90 + 45) * V(0.17f, 0, -0.32f), V(0.18f, 0.03f, 0.22f), Red, Quaternion.Euler(0, 0, i * 90 + 45) * Quaternion.Euler(0, 20, 0), 0.01f);
            k.Rod(V(0, 0, -0.35f), V(0, 0, -0.44f), 0.06f, Dark, 0.1f);
        }

        /// <summary>What hangs on a hook of kind c (standing, y up, about 1 high): a gun muzzle down, a rocket, an oil drum, a gas
        /// bottle.</summary>
        public static GameObject Hanging(Transform parent, KartClass c, float size)
        {
            GameObject g;
            switch (c)
            {
                case KartClass.Guns:
                    g = new GameObject("hanging gun");
                    g.transform.SetParent(parent, false);
                    var gun = Make(g.transform, "shotgun", size * 1.5f);
                    gun.transform.localScale = Vector3.Scale(gun.transform.localScale, new Vector3(1.4f, 1.6f, 1f));   // (stout: it must read from 40 m)
                    foreach (var r in gun.GetComponentsInChildren<Renderer>())
                        KartKit.Tint(r, new Color(1f, 0.3f, 0.25f), new Color(1.3f, 0.16f, 0.1f));   // (red: its kind, whatever the lamp does)
                    gun.transform.localRotation = Quaternion.LookRotation(new Vector3(0.62f, -1f, 0f), new Vector3(1f, 0.62f, 0f));
                    return g;
                case KartClass.Boom: g = Shape(parent, "rocket", Rocket); g.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.25f, 1f, 0f), Vector3.forward); break;
                case KartClass.Dirty: g = Shape(parent, "drum", k => Drum(k, Green)); break;
                default: g = Shape(parent, "gas", k => Gas(k, Blue)); break;
            }
            g.transform.localScale = Vector3.one * size;
            return g;
        }

        /// <summary>One brass round of a belt (or a red shell).</summary>
        public static GameObject Round(Transform parent, bool shell)
            => shell ? Shape(parent, "shell", k => { k.Rod(V(0, 0, -0.5f), V(0, 0, -0.2f), 0.3f, Brass); k.Rod(V(0, 0, -0.2f), V(0, 0, 0.5f), 0.28f, Red); }, false)
                : Shape(parent, "round", k => { k.Rod(V(0, 0, -0.5f), V(0, 0, 0.2f), 0.2f, Brass, -1f, 6); k.Rod(V(0, 0, 0.2f), V(0, 0, 0.5f), 0.2f, new Color(0.85f, 0.4f, 0.15f), 0.03f, 6); }, false);

        /// <summary>The big revolver cylinder on a kart's back deck, its face to -Z (behind).</summary>
        public static GameObject Cylinder(Transform parent) => Shape(parent, "cylinder", k =>
        {
            k.Turn(V(0, 0, -0.2f), Vector3.forward, Steel, 18, P(0.33f, 0f), P(0.36f, 0.03f), P(0.36f, 0.37f), P(0.33f, 0.4f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var o = V(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.21f;
                k.Rod(o + V(0, 0, -0.2f), o + V(0, 0, -0.225f), 0.1f, Brass, -1f, 12);
                k.Rod(o + V(0, 0, -0.2f), o + V(0, 0, -0.235f), 0.072f, Black, -1f, 10);
                var g = V(Mathf.Cos(a + 0.52f), Mathf.Sin(a + 0.52f), 0) * 0.35f;
                k.Rod(g + V(0, 0, -0.14f), g + V(0, 0, 0.14f), 0.06f, Dark, -1f, 8);
            }
            k.Rod(V(0, 0, -0.27f), V(0, 0, 0.27f), 0.05f, Dark);
        });
    }
}
