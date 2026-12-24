using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;

namespace SmuckoDome.Modes.YardSale
{
    /// <summary>
    /// What the PAWN SHOP sells (2026-12-23, the game's id is yard_sale): each kind drawn as a thing one would steal, over the same collision
    /// parts as before (YardSaleMode.ItemData), with its price on a tag that turns to you: what it's worth is what the game is about.
    /// Also the mats and the man who buys. Looks only.
    /// </summary>
    public static class PawnProps
    {
        static readonly Dictionary<string, Mesh> _made = new Dictionary<string, Mesh>();
        static readonly Color Dark = new Color(0.06f, 0.06f, 0.07f), Steel = new Color(0.50f, 0.52f, 0.55f), Brass = new Color(0.76f, 0.54f, 0.2f), Gold = new Color(0.95f, 0.68f, 0.16f),
            Wood = new Color(0.36f, 0.22f, 0.12f), Red = new Color(0.62f, 0.08f, 0.07f), Bone = new Color(0.86f, 0.82f, 0.70f), Glass = new Color(0.10f, 0.26f, 0.17f);

        /// <summary>PropBody.DrawnBy for this game.</summary>
        public static bool Draw(PropBody b, GdDict<string, object?> d)
        {
            if (!Build.Draws)
                return false;
            if (d.TryGetValue("kind", out var k) && k is string kind)
            {
                var mesh = Of(kind);
                if (mesh == null)
                    return false;
                Put(b.transform, mesh);
                if (d.TryGetValue("value", out var v))
                    Price(b.transform, (long)GdVar.Int(v), Top(kind));
                return true;
            }
            if (d.TryGetValue("name", out var n) && n is string name && name == Buyer)
            {
                Put(b.transform, Of("buyer")!);
                return true;
            }
            return false;
        }

        public const string Buyer = "Vinnie the Fence";

        static void Put(Transform parent, Mesh m)
        {
            var g = new GameObject("Look");
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = Mats.VertexLit();
        }

        /// <summary>The tag: small, over the thing, readable from any side, gone from afar.</summary>
        static void Price(Transform parent, long value, float top)
        {
            var w = Build.LabelText(parent, "$" + value, new System.Numerics.Vector3(0, top + 0.2f, 0), 28, value >= 80 ? new Rgba(1f, 0.8f, 0.25f) : new Rgba(0.95f, 0.93f, 0.86f), true, 0.007, 10);
            if (w != null)
                w.Near = 11.0;
        }

        static float Top(string kind) => kind switch { "radio" => 0.14f, "plant" => 0.3f, "gnome" => 0.45f, "lamp" => 0.55f, "guitar" => 0.08f, "speaker" => 0.3f, "tv" => 0.28f, "balloon" => 0.72f, "flamingo" => 0.78f, _ => 0.4f };

        static Mesh? Of(string kind)
        {
            if (_made.TryGetValue(kind, out var have) && have != null)
                return have;
            var m = new SetMesh();
            var rng = new System.Random(kind.Length * 7 + kind[0]);
            // (Godot's front is -z, Unity's +z: things are drawn with their front along Unity's -z, Godot's +z)
            void Face(Vector3 p, System.Action draw)   // (a round thing let into the front)
            {
                m.M = Matrix4x4.TRS(p, Quaternion.Euler(-90f, 0, 0), Vector3.one);
                draw();
                m.M = Matrix4x4.identity;
            }
            switch (kind)
            {
                case "radio":   // a boom box
                    m.Box(new Vector3(0, -0.012f, 0), new Vector3(0.45f, 0.25f, 0.2f), Steel * 0.75f, 0.02f);
                    m.Box(new Vector3(0, 0.125f, 0), new Vector3(0.34f, 0.025f, 0.03f), Dark * 2f, 0.008f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Box(new Vector3(s * 0.165f, 0.115f, 0), new Vector3(0.02f, 0.04f, 0.03f), Dark * 2f, 0f);
                        Face(new Vector3(s * 0.145f, -0.02f, -0.1f), () => m.Turn(Vector3.zero, new[] { (0.082f, 0f, Steel * 1.4f), (0.082f, 0.01f, Steel * 1.4f), (0.07f, 0.01f, Dark), (0.03f, 0.002f, Dark * 1.6f), (0.02f, 0.008f, Steel), (0f, 0.01f, Steel) }, 18));
                    }
                    m.Box(new Vector3(0, -0.045f, -0.102f), new Vector3(0.115f, 0.075f, 0.012f), Dark, 0.004f);
                    m.Box(new Vector3(0, 0.055f, -0.102f), new Vector3(0.13f, 0.045f, 0.01f), new Color(0.75f, 0.32f, 0.08f), 0f);
                    for (int i = 0; i < 5; i++)
                        m.Box(new Vector3(-0.045f + i * 0.0225f, -0.105f, -0.103f), new Vector3(0.017f, 0.018f, 0.014f), i == 0 ? Red : Bone, 0.002f);
                    break;
                case "plant":   // a case of gin
                    foreach (float s in new[] { -1f, 1f })
                        for (int i = 0; i < 3; i++)
                        {
                            m.Box(new Vector3(0, -0.255f + i * 0.095f, s * 0.166f), new Vector3(0.35f, 0.078f, 0.016f), Wood * 1.5f, 0.003f);
                            m.Box(new Vector3(s * 0.166f, -0.255f + i * 0.095f, 0), new Vector3(0.016f, 0.078f, 0.33f), Wood * 1.4f, 0.003f);
                        }
                    m.Box(new Vector3(0, -0.29f, 0), new Vector3(0.33f, 0.016f, 0.33f), Wood, 0f);
                    for (int x = -1; x <= 1; x++)
                        for (int z = -1; z <= 1; z++)
                        {
                            if (x == 1 && z == -1)
                                continue;   // (one's gone already)
                            var g = (x + z) % 2 == 0 ? Glass : new Color(0.42f, 0.24f, 0.07f);
                            m.Turn(new Vector3(x * 0.104f, -0.28f, z * 0.104f), new[] { (0.045f, 0f, g), (0.047f, 0.27f, g), (0.044f, 0.33f, g), (0.017f, 0.41f, g), (0.016f, 0.5f, g), (0.02f, 0.5f, Red), (0.02f, 0.56f, Red), (0f, 0.565f, Red) }, 10);
                            m.Turn(new Vector3(x * 0.104f, -0.12f, z * 0.104f), new[] { (0.0485f, 0f, Bone), (0.0485f, 0.11f, Bone) }, 10);
                        }
                    break;
                case "gnome":   // a bronze head in a top hat
                {
                    var c = new Color(0.46f, 0.29f, 0.14f);
                    m.Box(new Vector3(0, -0.25f, 0), new Vector3(0.38f, 0.06f, 0.38f), Dark * 2f, 0.012f);
                    m.Turn(new Vector3(0, -0.22f, 0), new[] { (0.12f, 0f, c * 0.7f), (0.1f, 0.03f, c), (0.17f, 0.1f, c), (0.165f, 0.17f, c), (0.09f, 0.23f, c), (0.055f, 0.25f, c), (0.052f, 0.3f, c) }, 18);
                    m.Turn(new Vector3(0, 0.03f, 0), new[] { (0f, 0f, c), (0.07f, 0.005f, c), (0.1f, 0.05f, c * 1.1f), (0.112f, 0.12f, c * 1.1f), (0.1f, 0.2f, c), (0f, 0.22f, c) }, 18);
                    m.Turn(new Vector3(0, 0.205f, 0), new[] { (0f, 0f, c * 0.6f), (0.155f, 0f, c * 0.6f), (0.158f, 0.014f, c * 0.8f), (0.098f, 0.018f, c * 0.8f), (0.098f, 0.05f, Brass), (0.095f, 0.05f, c * 0.8f), (0.1f, 0.23f, c * 0.8f), (0f, 0.235f, c * 0.8f) }, 18);
                    m.Box(new Vector3(0, 0.13f, -0.115f), new Vector3(0.026f, 0.05f, 0.035f), c * 1.2f, 0.008f);
                    m.Box(new Vector3(0, 0.092f, -0.106f), new Vector3(0.1f, 0.02f, 0.03f), c * 0.6f, 0.006f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * 0.04f, 0.158f, -0.102f), new Vector3(0.03f, 0.014f, 0.02f), c * 0.35f, 0f);
                    break;
                }
                case "lamp":   // a water pipe
                {
                    var bl = new Color(0.10f, 0.20f, 0.46f);
                    m.Turn(new Vector3(0, -0.55f, 0), new[] { (0.1f, 0f, Brass), (0.12f, 0.01f, Brass), (0.12f, 0.03f, Brass), (0.15f, 0.05f, bl), (0.172f, 0.14f, bl), (0.15f, 0.24f, bl), (0.06f, 0.33f, bl), (0.05f, 0.4f, bl), (0.055f, 0.4f, Brass), (0.05f, 0.44f, Brass), (0.022f, 0.46f, Brass), (0.022f, 0.6f, Brass), (0.045f, 0.63f, Brass), (0.045f, 0.68f, Brass), (0.02f, 0.72f, Brass), (0.02f, 0.88f, Brass), (0.11f, 0.89f, Brass), (0.115f, 0.905f, Brass), (0.03f, 0.92f, Brass), (0.035f, 0.98f, Red), (0.055f, 1.05f, Red), (0.05f, 1.08f, Dark), (0f, 1.09f, new Color(0.7f, 0.22f, 0.05f)) }, 20);
                    for (int i = 0; i < 6; i++)
                        m.Box(Quaternion.Euler(0, i * 60f, 0) * new Vector3(0, -0.41f, 0.168f), new Vector3(0.04f, 0.04f, 0.012f), Gold, 0.003f, Quaternion.Euler(0, i * 60f, 45f));
                    var p0 = new Vector3(0.04f, 0.0f, 0);
                    for (int i = 0; i < 26; i++)   // (the hose, wound round)
                    {
                        float a = i * 24f * Mathf.Deg2Rad, y = 0.0f - i * 0.0085f, r = Mathf.Min(0.155f, 0.05f + i * 0.012f);
                        var q = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                        if (i > 0)
                            m.Bar(p0, q, 0.024f, i % 2 == 0 ? Red : Red * 0.7f);
                        p0 = q;
                    }
                    break;
                }
                case "guitar":   // an electric guitar, lying (its neck along Unity's +z)
                {
                    var c = new Color(0.60f, 0.07f, 0.06f);
                    m.Box(new Vector3(0, 0, -0.1f), new Vector3(0.4f, 0.07f, 0.27f), c, 0.035f);
                    m.Box(new Vector3(0, 0, 0.09f), new Vector3(0.31f, 0.07f, 0.2f), c, 0.035f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * 0.12f, 0, 0.2f), new Vector3(0.07f, 0.06f, 0.1f), c, 0.02f, Quaternion.Euler(0, s * -14f, 0));
                    m.Box(new Vector3(0.06f, 0.037f, -0.06f), new Vector3(0.2f, 0.006f, 0.26f), Bone, 0.002f);
                    foreach (float z in new[] { -0.09f, 0.02f, 0.11f })
                        m.Box(new Vector3(0, 0.043f, z), new Vector3(0.1f, 0.012f, 0.028f), Dark, 0.003f);
                    m.Box(new Vector3(0, 0.045f, -0.17f), new Vector3(0.1f, 0.016f, 0.03f), Steel * 1.5f, 0.003f);
                    m.Box(new Vector3(0, 0.022f, 0.53f), new Vector3(0.062f, 0.03f, 0.74f), Wood * 1.3f, 0.008f);
                    m.Box(new Vector3(0, 0.04f, 0.53f), new Vector3(0.056f, 0.008f, 0.73f), Dark * 1.6f, 0f);
                    for (int i = 0; i < 13; i++)
                        m.Box(new Vector3(0, 0.0452f, 0.22f + i * 0.052f), new Vector3(0.056f, 0.004f, 0.005f), Steel * 1.6f, 0f);
                    m.Box(new Vector3(0.008f, 0.018f, 0.96f), new Vector3(0.11f, 0.028f, 0.16f), c, 0.01f);
                    for (int i = 0; i < 6; i++)
                    {
                        m.Box(new Vector3(-0.02f + i * 0.008f, 0.05f, 0.37f), new Vector3(0.0018f, 0.0018f, 1.08f), Steel * 1.8f, 0f);
                        m.Box(new Vector3(-0.056f, 0.02f, 0.9f + i * 0.023f), new Vector3(0.024f, 0.014f, 0.012f), Steel * 1.6f, 0f);
                    }
                    foreach (float z in new[] { -0.15f, -0.2f })
                        m.Turn(new Vector3(0.13f, 0.035f, z), new[] { (0.016f, 0f, Dark), (0.014f, 0.016f, Dark), (0f, 0.017f, Bone) }, 10);
                    break;
                }
                case "speaker":   // a one-armed bandit for the counter
                    m.Box(new Vector3(-0.01f, -0.05f, 0), new Vector3(0.34f, 0.5f, 0.34f), Red, 0.03f);
                    m.Box(new Vector3(-0.01f, 0.24f, 0.02f), new Vector3(0.3f, 0.11f, 0.26f), Red * 1.2f, 0.05f);
                    m.Box(new Vector3(-0.01f, -0.28f, 0), new Vector3(0.38f, 0.04f, 0.39f), Steel, 0.01f);
                    m.Box(new Vector3(-0.01f, 0.07f, -0.172f), new Vector3(0.28f, 0.13f, 0.016f), Steel * 1.5f, 0.006f);
                    for (int i = 0; i < 3; i++)
                    {
                        m.Box(new Vector3(-0.095f + i * 0.085f, 0.07f, -0.18f), new Vector3(0.072f, 0.1f, 0.008f), Bone, 0.002f);
                        m.Box(new Vector3(-0.095f + i * 0.085f, 0.07f, -0.186f), new Vector3(0.034f, 0.034f, 0.006f), i == 1 ? Gold : Red, 0f, Quaternion.Euler(0, 0, 45f));
                    }
                    m.Box(new Vector3(-0.01f, -0.09f, -0.172f), new Vector3(0.26f, 0.09f, 0.012f), Gold, 0.004f);
                    m.Box(new Vector3(-0.01f, -0.205f, -0.176f), new Vector3(0.2f, 0.05f, 0.036f), Steel * 1.2f, 0.01f);
                    m.Bar(new Vector3(0.172f, -0.02f, 0), new Vector3(0.185f, -0.02f, 0), 0.06f, Steel);
                    m.Bar(new Vector3(0.185f, -0.02f, 0), new Vector3(0.185f, 0.2f, -0.03f), 0.022f, Steel * 1.4f);
                    m.Turn(new Vector3(0.18f, 0.19f, -0.03f), new[] { (0f, 0f, Dark), (0.02f, 0.012f, Dark), (0.02f, 0.032f, Dark), (0f, 0.044f, Dark) }, 10);
                    break;
                case "tv":   // a strongbox, heavy
                {
                    var c = new Color(0.16f, 0.22f, 0.19f);
                    m.Box(new Vector3(0, 0.01f, 0.01f), new Vector3(0.75f, 0.52f, 0.46f), c, 0.03f);
                    foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                        m.Box(new Vector3(x * 0.31f, -0.26f, z * 0.17f), new Vector3(0.09f, 0.03f, 0.09f), Dark, 0f);
                    m.Box(new Vector3(0, 0.01f, -0.225f), new Vector3(0.65f, 0.43f, 0.03f), c * 1.4f, 0.012f);
                    for (int i = 0; i < 2; i++)
                        m.Box(new Vector3(-0.335f, -0.12f + i * 0.26f, -0.232f), new Vector3(0.035f, 0.09f, 0.03f), Steel, 0.008f);
                    Face(new Vector3(-0.06f, 0.05f, -0.24f), () => m.Turn(Vector3.zero, new[] { (0.07f, 0f, Brass), (0.066f, 0.008f, Brass), (0.05f, 0.008f, Dark), (0.022f, 0.008f, Steel), (0.018f, 0.018f, Steel), (0f, 0.018f, Steel) }, 18));
                    for (int i = 0; i < 3; i++)
                        m.Box(new Vector3(0.15f, 0.02f, -0.245f), new Vector3(0.2f, 0.02f, 0.012f), Brass, 0.004f, Quaternion.Euler(0, 0, i * 60f));
                    m.Box(new Vector3(0, 0.01f, -0.2418f), new Vector3(0.61f, 0.006f, 0.002f), Gold, 0f);
                    break;
                }
                case "balloon":   // a party balloon with a skull on it, its weight
                    m.Box(new Vector3(0, -0.4f, 0), new Vector3(0.16f, 0.12f, 0.16f), Gold, 0.02f);
                    m.Bar(new Vector3(0, -0.34f, 0), new Vector3(0.012f, 0.18f, 0), 0.006f, Bone);
                    m.Turn(new Vector3(0, 0.17f, 0), new[] { (0.03f, 0f, Dark * 1.5f), (0.014f, 0.025f, Dark * 1.5f), (0.12f, 0.08f, Dark * 1.5f), (0.21f, 0.17f, Dark * 1.5f), (0.255f, 0.28f, Dark * 1.7f), (0.245f, 0.38f, Dark * 1.9f), (0.17f, 0.48f, Dark * 2.4f), (0.07f, 0.525f, Dark * 3f), (0f, 0.53f, Dark * 3f) }, 22);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Face(new Vector3(0, 0.47f, 0), () => { });
                        m.Box(new Vector3(0, 0.47f, s * 0.243f), new Vector3(0.2f, 0.15f, 0.03f), Bone, 0.04f);
                        m.Box(new Vector3(0, 0.375f, s * 0.236f), new Vector3(0.11f, 0.07f, 0.03f), Bone, 0.01f);
                        foreach (float x in new[] { -1f, 1f })
                            m.Box(new Vector3(x * 0.045f, 0.465f, s * 0.257f), new Vector3(0.05f, 0.05f, 0.012f), Dark, 0.012f);
                        m.Box(new Vector3(0, 0.42f, s * 0.254f), new Vector3(0.018f, 0.026f, 0.012f), Dark, 0f, Quaternion.Euler(0, 0, 45f));
                        for (int i = 0; i < 3; i++)
                            m.Box(new Vector3((i - 1) * 0.026f, 0.36f, s * 0.2525f), new Vector3(0.006f, 0.04f, 0.004f), Dark, 0f);
                    }
                    break;
                case "flamingo":   // the golden cobra
                {
                    m.Box(new Vector3(0, -0.74f, 0), new Vector3(0.34f, 0.05f, 0.34f), Dark * 2f, 0.01f);
                    m.Turn(new Vector3(0, -0.72f, 0), new[] { (0.15f, 0f, Dark * 2.4f), (0.11f, 0.05f, Brass), (0.07f, 0.1f, Brass), (0.07f, 0.34f, Brass), (0.13f, 0.42f, Brass), (0.2f, 0.45f, Brass), (0.2f, 0.47f, Brass), (0f, 0.47f, Brass) }, 18);
                    Vector3 prev = default;
                    for (int i = 0; i <= 78; i++)   // (three coils, then up)
                    {
                        float t = i / 78f, a = i * 17f * Mathf.Deg2Rad;
                        Vector3 p;
                        float r;
                        if (t < 0.72f)
                        {
                            float u = t / 0.72f;
                            p = new Vector3(Mathf.Cos(a) * Mathf.Lerp(0.2f, 0.1f, u), Mathf.Lerp(-0.2f, 0.16f, u), Mathf.Sin(a) * Mathf.Lerp(0.2f, 0.1f, u));
                            r = Mathf.Lerp(0.05f, 0.13f, Mathf.Min(1f, u * 3f)) * Mathf.Lerp(1f, 0.8f, u);
                        }
                        else
                        {
                            float u = (t - 0.72f) / 0.28f;
                            p = Vector3.Lerp(new Vector3(0, 0.16f, 0.05f), new Vector3(0, 0.62f, 0.16f), u) + new Vector3(0, 0, Mathf.Sin(u * Mathf.PI) * -0.05f);
                            r = 0.09f;
                        }
                        if (i > 0)
                            m.Bar(prev, p + (p - prev) * 0.35f, r, i % 4 < 2 ? Gold : Gold * 0.72f, r * 0.3f);
                        prev = p;
                    }
                    m.Box(new Vector3(0, 0.56f, 0.15f), new Vector3(0.27f, 0.26f, 0.045f), Gold, 0.02f, Quaternion.Euler(-8f, 0, 0));
                    m.Box(new Vector3(0, 0.55f, 0.176f), new Vector3(0.12f, 0.2f, 0.01f), Gold * 0.55f, 0.003f, Quaternion.Euler(-8f, 0, 0));
                    m.Box(new Vector3(0, 0.7f, 0.2f), new Vector3(0.12f, 0.08f, 0.17f), Gold * 1.1f, 0.03f, Quaternion.Euler(12f, 0, 0));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Box(new Vector3(s * 0.05f, 0.725f, 0.235f), new Vector3(0.024f, 0.022f, 0.026f), new Color(0.75f, 0.03f, 0.05f), 0.005f);
                        m.Box(new Vector3(s * 0.02f, 0.655f, 0.275f), new Vector3(0.01f, 0.04f, 0.01f), Bone, 0f);
                    }
                    break;
                }
                case "buyer":   // Vinnie: a long coat, a hat, a cigar (0.26 m round, 1.55 m high about the body's middle)
                {
                    var coat = new Color(0.30f, 0.23f, 0.14f);
                    var skin = new Color(0.66f, 0.46f, 0.34f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * 0.09f, -0.75f, 0.03f), new Vector3(0.11f, 0.09f, 0.25f), Dark, 0.03f);
                    m.Turn(new Vector3(0, -0.72f, 0), new[] { (0.12f, 0f, Dark * 2f), (0.12f, 0.12f, Dark * 2f), (0.25f, 0.12f, coat * 0.8f), (0.22f, 0.5f, coat), (0.2f, 0.72f, coat), (0.24f, 0.98f, coat), (0.2f, 1.1f, coat), (0.07f, 1.15f, skin), (0.07f, 1.2f, skin), (0.11f, 1.24f, skin), (0.12f, 1.36f, skin), (0.1f, 1.43f, skin), (0.2f, 1.43f, Dark * 2.4f), (0.2f, 1.45f, Dark * 2.4f), (0.115f, 1.46f, Dark * 2.4f), (0.115f, 1.49f, Red), (0.112f, 1.49f, Dark * 2.4f), (0.1f, 1.6f, Dark * 2.4f), (0f, 1.58f, Dark * 2.4f) }, 18);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Bar(new Vector3(s * 0.22f, 0.3f, 0), new Vector3(s * 0.24f, -0.12f, 0.08f), 0.1f, coat * 1.05f, 0.03f);
                        m.Box(new Vector3(s * 0.24f, -0.17f, 0.09f), new Vector3(0.07f, 0.1f, 0.07f), skin, 0.02f);
                        m.Box(new Vector3(s * 0.05f, 0.31f, 0.195f), new Vector3(0.09f, 0.22f, 0.02f), coat * 1.3f, 0.006f, Quaternion.Euler(0, 0, s * 16f));
                        m.Box(new Vector3(s * 0.042f, 0.6f, 0.11f), new Vector3(0.032f, 0.02f, 0.02f), Dark, 0f);
                    }
                    m.Box(new Vector3(0, 0.27f, 0.2f), new Vector3(0.05f, 0.24f, 0.014f), Red, 0.004f);
                    m.Box(new Vector3(0, 0.56f, 0.13f), new Vector3(0.03f, 0.05f, 0.05f), skin * 1.1f, 0.01f);
                    m.Bar(new Vector3(0.03f, 0.515f, 0.11f), new Vector3(0.06f, 0.52f, 0.23f), 0.022f, Wood, 0.004f);
                    m.Box(new Vector3(0.064f, 0.52f, 0.24f), new Vector3(0.022f, 0.022f, 0.016f), new Color(0.9f, 0.28f, 0.05f), 0f);
                    m.Box(new Vector3(0.27f, -0.32f, 0.1f), new Vector3(0.05f, 0.2f, 0.3f), Wood * 0.8f, 0.012f);
                    break;
                }
                default:
                    return null;
            }
            return _made[kind] = m.Bake("pawn " + kind);
        }
    }
}
