using System;
using System.Collections.Generic;
using SmuckoDome.Core.PropHunt;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using UnityEngine.Rendering;
using R = SmuckoDome.Core.Modes.PropHunt.PhRules;
using K = SmuckoDome.Core.PropHunt.PropHuntProcgen;

namespace SmuckoDome.Modes.PropHunt
{
    /// <summary>
    /// The things in the evidence room, one look a kind (2026-12-23: they were pastel blocks, and what you are is the whole game). The real
    /// thing and a player hiding as one are drawn by the same call from the same mesh, in the same place and size, so nothing tells them
    /// apart but how they move. Each fills its rules' box (<see cref="R.Kinds"/>); nothing sticks out of it. Looks only: the colliders
    /// are the rules'.
    /// </summary>
    public static class EvidenceProps
    {
        static readonly Dictionary<int, Mesh> _made = new Dictionary<int, Mesh>();
        static readonly Color Steel = new Color(0.42f, 0.44f, 0.46f), Dark = new Color(0.07f, 0.07f, 0.08f), Brass = new Color(0.72f, 0.5f, 0.2f), Copper = new Color(0.68f, 0.33f, 0.17f),
            Green = new Color(0.22f, 0.30f, 0.25f), Card = new Color(0.52f, 0.38f, 0.24f), Tag = new Color(0.86f, 0.74f, 0.30f), Paper = new Color(0.86f, 0.84f, 0.76f), Wood = new Color(0.36f, 0.23f, 0.13f), Red = new Color(0.55f, 0.09f, 0.07f);

        /// <summary>Kind k's look under parent, its middle at `at` (the middle of its box); null where nothing draws.</summary>
        public static GameObject? Make(int k, Transform parent, Vector3 at)
        {
            if (!Build.Draws || k < 0 || k >= R.Kinds.Length)
                return null;
            if (!_made.TryGetValue(k, out var mesh) || mesh == null)
                _made[k] = mesh = Draw(k);
            var g = new GameObject("Look");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mats.VertexLit();
            // (whatever it hangs from, a body or a prop: the same light, the same shadow, thrown and caught)
            g.layer = 0;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return g;
        }

        static Mesh Draw(int k)
        {
            var z = R.Kinds[k].Size;
            float w = z.X, h = z.Y, d = z.Z;
            var m = new SetMesh();
// (drawn with its front along +z here; in the rules' layout a chair, the safe and the armchair look along Godot's -Z, which is
            // that, everything else along +Z, away from the wall it stands at)
            bool turned = k != K.Chair && k != K.Toilet && k != K.Lounger;
            var foot = Matrix4x4.TRS(new Vector3(0, -h * 0.5f, 0), Quaternion.Euler(0, turned ? 180f : 0f, 0), Vector3.one);
            m.M = foot;
            var rng = new System.Random(100 + k);
            // a yellow evidence tag on a string
            void Ticket(Vector3 p, float yaw = 0f)
                => m.Box(p, new Vector3(0.075f, 0.105f, 0.006f), Tag, 0f, Quaternion.Euler(0, yaw, 7f));
            void Lay(Vector3 p, float len, Action draw)   // (a turned thing lying along x)
            {
                m.M = foot * Matrix4x4.TRS(p, Quaternion.Euler(0, 0, 90f), Vector3.one);
                draw();
                m.M = foot;
            }
            switch (k)
            {
                case K.Chair:   // a steel folding chair
                {
                    float x = w * 0.5f - 0.02f, seat = h * 0.46f;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Bar(new Vector3(s * x, 0.01f, d * 0.5f - 0.02f), new Vector3(s * x, h - 0.02f, -d * 0.5f + 0.03f), 0.03f, Dark * 2f);
                        m.Bar(new Vector3(s * (x - 0.03f), 0.01f, -d * 0.5f + 0.02f), new Vector3(s * (x - 0.03f), seat, d * 0.32f), 0.03f, Dark * 2f);
                    }
                    m.Box(new Vector3(0, seat, 0.02f), new Vector3(w - 0.08f, 0.04f, d * 0.82f), Red, 0.015f);
                    m.Box(new Vector3(0, h * 0.83f, -d * 0.36f), new Vector3(w - 0.03f, h * 0.24f, 0.03f), Red, 0.012f, Quaternion.Euler(-10f, 0, 0));
                    m.Box(new Vector3(0, 0.12f, d * 0.37f), new Vector3(w - 0.05f, 0.025f, 0.025f), Dark * 2f, 0f);
                    Ticket(new Vector3(w * 0.28f, h * 0.68f, -d * 0.33f));
                    break;
                }
                case K.Lamp:   // a standing lamp with a pleated shade
                {
                    float r = w * 0.5f;
                    m.Turn(Vector3.zero, new[] { (r, 0f, Brass * 0.7f), (r, 0.03f, Brass), (r * 0.5f, 0.07f, Brass), (0.022f, 0.11f, Brass), (0.018f, h * 0.45f, Brass), (0.03f, h * 0.47f, Brass), (0.03f, h * 0.49f, Brass), (0.018f, h * 0.51f, Brass), (0.018f, h * 0.76f, Brass) }, 18);
                    var sh = new Color(0.80f, 0.68f, 0.42f);
                    m.Turn(new Vector3(0, h * 0.74f, 0), new[] { (r * 0.99f, 0f, Brass), (r * 0.99f, 0.02f, sh), (r * 0.62f, h * 0.24f, sh), (r * 0.62f, h * 0.255f, Brass), (r * 0.5f, h * 0.255f, Dark), (r * 0.9f, 0.01f, new Color(0.95f, 0.85f, 0.6f)) }, 18);
                    m.Box(new Vector3(r * 0.35f, h * 0.68f, 0), new Vector3(0.008f, h * 0.11f, 0.008f), Dark * 3f, 0f);
                    Ticket(new Vector3(0, h * 0.55f, 0.03f));
                    break;
                }
                case K.Toilet:   // a small safe, its dial and wheel
                {
                    var c = new Color(0.17f, 0.24f, 0.24f);
                    foreach (float x in new[] { -1f, 1f }) foreach (float q in new[] { -1f, 1f })
                        m.Turn(new Vector3(x * w * 0.36f, 0, q * d * 0.38f), new[] { (0.045f, 0f, Dark), (0.045f, 0.06f, Dark) }, 10);
                    m.Box(new Vector3(0, h * 0.5f + 0.03f, -0.02f), new Vector3(w, h - 0.06f, d - 0.05f), c, 0.03f);
                    float f = d * 0.5f - 0.045f;
                    m.Box(new Vector3(0, h * 0.5f + 0.03f, f), new Vector3(w * 0.84f, h * 0.8f, 0.03f), c * 1.35f, 0.012f);
                    for (int i = 0; i < 2; i++)
                        m.Box(new Vector3(-w * 0.43f, h * (0.3f + i * 0.45f), f + 0.012f), new Vector3(0.035f, 0.11f, 0.035f), Steel, 0.008f);
                    m.M = foot * Matrix4x4.TRS(new Vector3(-w * 0.05f, h * 0.66f, f + 0.01f), Quaternion.Euler(90f, 0, 0), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (0.075f, 0f, Brass), (0.075f, 0.018f, Brass), (0.06f, 0.02f, Dark), (0.03f, 0.022f, Dark), (0.03f, 0.034f, Steel), (0f, 0.034f, Steel) }, 18);
                    m.M = foot;
                    var hub = new Vector3(w * 0.12f, h * 0.38f, f + 0.028f);
                    for (int i = 0; i < 3; i++)
                        m.Box(hub, new Vector3(0.2f, 0.022f, 0.022f), Steel * 1.3f, 0.008f, Quaternion.Euler(0, 0, i * 60f));
                    Ticket(new Vector3(w * 0.3f, h * 0.76f, f + 0.02f));
                    break;
                }
                case K.Bin:   // a dented dustbin
                {
                    float r = Mathf.Min(w, d) * 0.5f;
                    m.M = foot * Matrix4x4.Scale(new Vector3(1f, 1f, d / w));
                    var c = Steel * 0.85f;
                    var p = new List<(float, float, Color)> { (r * 0.8f, 0f, c * 0.7f) };
                    for (int i = 0; i < 6; i++)
                    {
                        float y = h * (0.06f + i * 0.125f), rr = r * Mathf.Lerp(0.82f, 0.95f, i / 5f);
                        p.Add((rr * 0.97f, y, c)); p.Add((rr, y + h * 0.05f, c * 1.15f)); p.Add((rr * 0.97f, y + h * 0.1f, c));
                    }
                    p.Add((r, h * 0.84f, c * 1.2f)); p.Add((r, h * 0.87f, c * 1.2f)); p.Add((r * 0.96f, h * 0.9f, c)); p.Add((r * 0.3f, h * 0.955f, c)); p.Add((0f, h * 0.96f, c));
                    m.Turn(Vector3.zero, p, 20);
                    m.M = foot;
                    m.Box(new Vector3(0, h * 0.975f, 0), new Vector3(0.16f, 0.03f, 0.03f), Dark * 2f, 0.01f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * (w * 0.5f - 0.02f), h * 0.66f, 0), new Vector3(0.03f, 0.03f, 0.14f), Dark * 2f, 0.01f);
                    Ticket(new Vector3(0.05f, h * 0.7f, d * 0.5f - 0.02f));
                    break;
                }
                case K.Plant:   // a tailor's dummy on its stand
                {
                    float r = w * 0.5f;
                    var cloth = new Color(0.62f, 0.53f, 0.42f);
                    for (int i = 0; i < 3; i++)
                        m.Bar(new Vector3(0, 0.12f, 0), Quaternion.Euler(0, 30f + i * 120f, 0) * new Vector3(0, 0.02f, r * 0.95f), 0.028f, Wood);
                    m.Turn(new Vector3(0, 0.1f, 0), new[] { (0.022f, 0f, Wood), (0.022f, h * 0.36f, Wood) }, 10);
                    m.M = foot * Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(1f, 1f, 0.8f));
                    m.Turn(new Vector3(0, h * 0.42f, 0), new[] { (0f, 0f, cloth * 0.7f), (r * 0.72f, 0f, cloth * 0.8f), (r * 0.86f, h * 0.07f, cloth), (r * 0.62f, h * 0.2f, cloth), (r * 0.86f, h * 0.34f, cloth), (r * 0.93f, h * 0.43f, cloth), (r * 0.6f, h * 0.49f, cloth), (r * 0.26f, h * 0.515f, cloth), (r * 0.24f, h * 0.55f, cloth), (r * 0.24f, h * 0.56f, Wood), (0f, h * 0.578f, Wood) }, 18);
                    m.M = foot;
                    m.Box(new Vector3(0, h * 0.68f, r * 0.7f), new Vector3(0.012f, h * 0.36f, 0.012f), cloth * 0.6f, 0f);
                    Ticket(new Vector3(0.06f, h * 0.76f, r * 0.74f));
                    break;
                }
                case K.Box:   // an evidence box: a lid, holes for the hands, red tape
                    m.Box(new Vector3(0, h * 0.42f, 0), new Vector3(w * 0.94f, h * 0.84f, d * 0.94f), Card, 0.012f);
                    m.Box(new Vector3(0, h * 0.9f, 0), new Vector3(w, h * 0.2f, d), Card * 1.15f, 0.015f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Box(new Vector3(s * w * 0.472f, h * 0.62f, 0), new Vector3(0.006f, 0.05f, 0.15f), Dark, 0f);
                        m.Box(new Vector3(0, h * 0.5f, s * d * 0.472f), new Vector3(w * 0.6f, h * 0.36f, 0.005f), Paper, 0f);
                        m.Box(new Vector3(0, h * 0.6f, s * (d * 0.472f + 0.002f)), new Vector3(w * 0.5f, 0.022f, 0.006f), Dark * 3f, 0f);
                        m.Box(new Vector3(-w * 0.06f, h * 0.51f, s * (d * 0.472f + 0.002f)), new Vector3(w * 0.36f, 0.016f, 0.006f), Dark * 4f, 0f);
                        m.Box(new Vector3(0, h * 0.42f, s * (d * 0.472f + 0.002f)), new Vector3(w * 0.5f, 0.05f, 0.006f), Red, 0f);
                    }
                    m.Box(new Vector3(0, h * 0.998f, 0), new Vector3(0.07f, 0.004f, d), Red * 1.2f, 0f);
                    break;
                case K.Fridge:   // a double locker, a chain through its handles
                {
                    var c = new Color(0.25f, 0.33f, 0.38f);
                    m.Box(new Vector3(0, h * 0.5f + 0.02f, -0.012f), new Vector3(w, h - 0.04f, d - 0.03f), c, 0.015f);
                    m.Box(new Vector3(0, 0.03f, 0), new Vector3(w * 0.94f, 0.06f, d * 0.9f), Dark, 0f);
                    float f = d * 0.5f - 0.025f;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Box(new Vector3(s * w * 0.245f, h * 0.52f, f), new Vector3(w * 0.465f, h * 0.9f, 0.02f), c * 1.25f, 0.006f);
                        for (int i = 0; i < 5; i++)
                            foreach (float y in new[] { 0.82f, 0.17f })
                                m.Box(new Vector3(s * w * 0.245f, h * y + i * 0.03f, f + 0.012f), new Vector3(w * 0.26f, 0.01f, 0.006f), Dark, 0f);
                        m.Box(new Vector3(s * w * 0.06f, h * 0.53f, f + 0.012f), new Vector3(0.025f, 0.13f, 0.02f), Steel * 1.3f, 0.005f);
                        m.Box(new Vector3(s * w * 0.27f, h * 0.71f, f + 0.012f), new Vector3(0.12f, 0.05f, 0.004f), Paper, 0f);
                    }
                    for (int i = 0; i < 6; i++)
                        m.Box(new Vector3((i - 2.5f) * 0.024f, h * 0.53f - Mathf.Abs(i - 2.5f) * -0.006f - 0.02f, f + 0.018f), new Vector3(0.03f, 0.018f, 0.008f), Steel * 0.8f, 0f);
                    m.Box(new Vector3(0, h * 0.475f, f + 0.016f), new Vector3(0.05f, 0.06f, 0.02f), Brass, 0.006f);
                    break;
                }
                case K.Stove:   // a workshop's tool chest, red, on castors
                {
                    foreach (float x in new[] { -1f, 1f }) foreach (float q in new[] { -1f, 1f })
                        Lay(new Vector3(x * w * 0.38f - 0.02f, 0.05f, q * d * 0.38f), 0.04f, () => m.Turn(Vector3.zero, new[] { (0f, 0f, Dark), (0.05f, 0f, Dark), (0.05f, -0.04f, Dark), (0f, -0.04f, Dark) }, 12));
                    m.Box(new Vector3(0, h * 0.54f, -0.012f), new Vector3(w, h * 0.86f, d - 0.05f), Red, 0.02f);
                    m.Box(new Vector3(0, h * 0.985f, 0), new Vector3(w, h * 0.03f, d), Dark * 1.6f, 0.008f);
                    float f = d * 0.5f - 0.035f, y = h * 0.95f;
                    foreach (float dh in new[] { 0.09f, 0.09f, 0.12f, 0.12f, 0.2f, 0.19f })
                    {
                        y -= dh * h + 0.006f;
                        m.Box(new Vector3(0, y + dh * h * 0.5f, f), new Vector3(w * 0.93f, dh * h - 0.012f, 0.02f), Red * 1.25f, 0.005f);
                        m.Box(new Vector3(0, y + dh * h * 0.82f, f + 0.016f), new Vector3(w * 0.8f, 0.016f, 0.018f), Steel * 1.5f, 0.004f);
                    }
                    Ticket(new Vector3(w * 0.36f, h * 0.6f, f + 0.02f));
                    break;
                }
                case K.Washer:   // bundles of money on a pallet, wrapped
                {
                    for (int i = 0; i < 4; i++)
                        m.Box(new Vector3((i - 1.5f) * w * 0.26f, 0.095f, 0), new Vector3(w * 0.2f, 0.022f, d), Card * 0.9f, 0f);
                    foreach (float s in new[] { -1f, 0f, 1f })
                        m.Box(new Vector3(0, 0.042f, s * d * 0.44f), new Vector3(w, 0.084f, 0.07f), Card * 0.7f, 0f);
                    var note = new Color(0.40f, 0.52f, 0.36f);
                    int ny = 5, nx = 3, nz = 4;
                    float y0 = 0.108f, ch = (h - y0 - 0.01f) / ny;
                    for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) for (int q = 0; q < nz; q++)
                    {
                        if (j == ny - 1 && (i + q * 2) % 5 == 0)
                            continue;
                        var c = new Vector3((i - 1f) * w * 0.31f, y0 + (j + 0.5f) * ch, (q - 1.5f) * d * 0.236f);
                        var s = new Vector3(w * 0.29f, ch - 0.012f, d * 0.215f);
                        m.Box(c, s, note * (0.85f + 0.3f * (float)rng.NextDouble()), 0.006f);
                        m.Box(c, new Vector3(0.05f, s.y + 0.004f, s.z + 0.004f), Paper * 0.95f, 0f);
                    }
                    Ticket(new Vector3(0, h * 0.5f, d * 0.484f));
                    break;
                }
                case K.Tv:   // an old set, two aerials folded down
                {
                    m.Box(new Vector3(0, h * 0.52f, -d * 0.06f), new Vector3(w, h * 0.92f, d * 0.74f), Wood * 0.9f, 0.025f);
                    m.Box(new Vector3(0, h * 0.5f, -d * 0.42f), new Vector3(w * 0.62f, h * 0.6f, d * 0.15f), Dark * 1.5f, 0.03f);
                    float f = d * 0.31f;
                    m.Box(new Vector3(0, h * 0.52f, f), new Vector3(w * 0.96f, h * 0.86f, 0.03f), Dark * 1.7f, 0.01f);
                    m.Box(new Vector3(-w * 0.1f, h * 0.53f, f + 0.016f), new Vector3(w * 0.7f, h * 0.72f, 0.03f), new Color(0.10f, 0.14f, 0.14f), 0.025f);
                    m.Box(new Vector3(-w * 0.26f, h * 0.7f, f + 0.034f), new Vector3(w * 0.2f, h * 0.05f, 0.002f), new Color(0.3f, 0.37f, 0.37f), 0f, Quaternion.Euler(0, 0, -24f));
                    for (int i = 0; i < 2; i++)
                    {
                        m.M = foot * Matrix4x4.TRS(new Vector3(w * 0.38f, h * (0.76f - i * 0.2f), f + 0.012f), Quaternion.Euler(90f, 0, 0), Vector3.one);
                        m.Turn(Vector3.zero, new[] { (0.036f, 0f, Steel), (0.032f, 0.03f, Steel), (0f, 0.03f, Steel * 1.3f) }, 12);
                    }
                    m.M = foot;
                    for (int i = 0; i < 4; i++)
                        m.Box(new Vector3(w * 0.38f, h * (0.38f - i * 0.045f), f + 0.017f), new Vector3(w * 0.12f, 0.01f, 0.004f), Dark, 0f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * w * 0.4f, 0.015f, 0), new Vector3(0.05f, 0.03f, d * 0.6f), Dark, 0f);
                    Ticket(new Vector3(-w * 0.36f, h * 0.22f, f + 0.04f));
                    break;
                }
                case K.Speaker:   // a gas cylinder, its valve
                {
                    float r = w * 0.5f;
                    var c = new Color(0.16f, 0.30f, 0.44f);
                    m.Turn(Vector3.zero, new[] { (r * 0.96f, 0f, Dark), (r, 0.03f, Dark), (r, 0.08f, c), (r, h * 0.66f, c), (r, h * 0.66f, Tag), (r, h * 0.72f, Tag), (r, h * 0.72f, c), (r * 0.93f, h * 0.79f, c), (r * 0.7f, h * 0.85f, c), (r * 0.36f, h * 0.88f, c), (r * 0.3f, h * 0.9f, Steel), (r * 0.3f, h * 0.93f, Steel), (0.02f, h * 0.935f, Brass), (0.02f, h * 0.98f, Brass), (0f, h * 0.98f, Brass) }, 20);
                    m.Box(new Vector3(0.03f, h * 0.95f, 0), new Vector3(0.09f, 0.028f, 0.028f), Brass, 0.006f);
                    m.Turn(new Vector3(0, h * 0.982f, 0), new[] { (0f, 0f, Red), (0.045f, 0f, Red), (0.045f, 0.018f, Red), (0f, 0.018f, Red) }, 12);
                    Ticket(new Vector3(0, h * 0.52f, r));
                    break;
                }
                case K.Barrel:   // an oil drum
                    m.Drum(Vector3.zero, w * 0.5f, h, new Color(0.20f, 0.33f, 0.24f), rng);
                    m.Turn(new Vector3(w * 0.26f, h * 0.975f, 0), new[] { (0.035f, 0f, Steel), (0.035f, h * 0.022f, Steel), (0f, h * 0.022f, Steel) }, 10);
                    m.Box(new Vector3(0, h * 0.5f, w * 0.482f), new Vector3(0.17f, 0.17f, 0.012f), Tag, 0f, Quaternion.Euler(0, 0, 45f));
                    m.Box(new Vector3(0, h * 0.5f, w * 0.488f), new Vector3(0.03f, 0.1f, 0.01f), Dark, 0f);
                    break;
                case K.Bucket:   // a tin pail, paint run down its side
                {
                    float r = w * 0.5f;
                    var c = Steel * 1.05f;
                    m.Turn(Vector3.zero, new[] { (r * 0.72f, 0f, c * 0.8f), (r * 0.74f, 0.02f, c), (r * 0.95f, h * 0.88f, c), (r, h * 0.9f, c * 1.2f), (r, h * 0.94f, c * 1.2f), (r * 0.92f, h * 0.94f, c), (r * 0.86f, h * 0.72f, c * 0.6f), (0f, h * 0.72f, Red) }, 20);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = -30f + i * 15f, l = h * (0.2f + 0.3f * (float)rng.NextDouble());
                        var q = Quaternion.Euler(0, a, 0);
                        m.Box(q * new Vector3(0, h * 0.9f - l * 0.5f, r * 0.92f), new Vector3(0.03f, l, 0.014f), Red, 0.004f, q * Quaternion.Euler(-6f, 0, 0));
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        float a = Mathf.PI * i / 9f, b = Mathf.PI * (i + 1) / 9f;
                        m.Bar(new Vector3(Mathf.Cos(a) * r * 0.97f, h * 0.9f + Mathf.Sin(a) * h * 0.08f, 0), new Vector3(Mathf.Cos(b) * r * 0.97f, h * 0.9f + Mathf.Sin(b) * h * 0.08f, 0), 0.012f, Dark * 3f);
                    }
                    break;
                }
                case K.Cone:   // a traffic cone
                {
                    var o = new Color(0.86f, 0.26f, 0.05f);
                    var white = new Color(0.86f, 0.86f, 0.82f);
                    m.Box(new Vector3(0, 0.022f, 0), new Vector3(w, 0.044f, d), Dark * 1.6f, 0.012f);
                    float r = w * 0.4f;
                    (float, float, Color) P(float t, Color c) => (Mathf.Lerp(r, 0.035f, t), 0.044f + (h - 0.044f) * t, c);
                    m.Turn(Vector3.zero, new[] { P(0f, o), P(0.32f, o), P(0.32f, white), P(0.52f, white), P(0.52f, o), P(0.68f, o), P(0.68f, white), P(0.8f, white), P(0.8f, o), P(0.995f, o), (0.018f, h, o), (0.018f, h - 0.05f, Dark) }, 20);
                    break;
                }
                case K.Tire:   // a wheel, standing
                {
                    float r = h * 0.5f, t = w;
                    m.M = foot * Matrix4x4.TRS(new Vector3(t * 0.5f, r, 0), Quaternion.Euler(0, 0, 90f), Vector3.one);
                    var tr = new Color(0.055f, 0.055f, 0.06f);
                    var side = new Color(0.10f, 0.10f, 0.105f);
                    m.Turn(Vector3.zero, new[] { (0f, t * 0.3f, Steel), (r * 0.3f, t * 0.26f, Steel), (r * 0.56f, t * 0.14f, Steel * 1.2f), (r * 0.6f, t * 0.06f, side), (r * 0.9f, 0f, side), (r, t * 0.12f, tr), (r, t * 0.88f, tr), (r * 0.9f, t, side), (r * 0.6f, t * 0.94f, side), (r * 0.56f, t * 0.86f, Steel * 1.2f), (r * 0.3f, t * 0.74f, Steel), (0f, t * 0.7f, Steel) }, 24);
                    for (int i = 0; i < 24; i++)
                    {
                        float a = i * 15f;
                        var q = Quaternion.Euler(0, a, 0);
                        m.Box(q * new Vector3(0, t * 0.5f, r * 0.992f), new Vector3(0.02f, t * 0.74f, 0.012f), tr * 2.2f, 0f, q);
                    }
                    for (int i = 0; i < 5; i++)
                        foreach (float y in new[] { t * 0.24f, t * 0.76f })
                            m.Box(Quaternion.Euler(0, i * 72f, 0) * new Vector3(0, y, r * 0.2f), new Vector3(0.03f, 0.03f, 0.03f), Dark * 2f, 0f);
                    break;
                }
                case K.Gnome:   // a gilt bust on a plinth
                {
                    float r = w * 0.5f;
                    var gold = new Color(0.80f, 0.56f, 0.18f);
                    m.Box(new Vector3(0, h * 0.16f, 0), new Vector3(w * 0.86f, h * 0.32f, d * 0.86f), new Color(0.13f, 0.13f, 0.14f), 0.015f);
                    m.Box(new Vector3(0, h * 0.02f, 0), new Vector3(w, h * 0.04f, d), new Color(0.13f, 0.13f, 0.14f) * 1.4f, 0.008f);
                    m.Box(new Vector3(0, h * 0.33f, 0), new Vector3(w * 0.96f, h * 0.03f, d * 0.96f), new Color(0.13f, 0.13f, 0.14f) * 1.4f, 0.006f);
                    m.M = foot * Matrix4x4.TRS(new Vector3(0, h * 0.345f, 0), Quaternion.identity, new Vector3(1f, 1f, 0.66f));
                    m.Turn(Vector3.zero, new[] { (r * 0.42f, 0f, gold), (r * 0.4f, h * 0.03f, gold), (r * 0.92f, h * 0.13f, gold), (r * 0.94f, h * 0.19f, gold), (r * 0.62f, h * 0.24f, gold), (r * 0.3f, h * 0.27f, gold), (r * 0.27f, h * 0.33f, gold) }, 16);
                    m.M = foot * Matrix4x4.TRS(new Vector3(0, h * 0.655f, 0), Quaternion.identity, new Vector3(0.86f, 1f, 1f));
                    m.Turn(Vector3.zero, new[] { (0f, 0f, gold), (r * 0.36f, h * 0.02f, gold), (r * 0.5f, h * 0.1f, gold), (r * 0.56f, h * 0.2f, gold), (r * 0.48f, h * 0.29f, gold * 0.75f), (r * 0.26f, h * 0.335f, gold * 0.75f), (0f, h * 0.343f, gold * 0.75f) }, 16);
                    m.M = foot;
                    m.Box(new Vector3(0, h * 0.8f, r * 0.56f), new Vector3(0.035f, 0.075f, 0.05f), gold, 0.012f);
                    m.Box(new Vector3(0, h * 0.855f, r * 0.5f), new Vector3(w * 0.4f, 0.022f, 0.04f), gold * 0.85f, 0.006f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * w * 0.09f, h * 0.832f, r * 0.51f), new Vector3(0.036f, 0.018f, 0.02f), gold * 0.35f, 0f);
                    m.Box(new Vector3(0, h * 0.735f, r * 0.47f), new Vector3(0.075f, 0.014f, 0.03f), gold * 0.5f, 0f);
                    m.Box(new Vector3(0, h * 0.17f, d * 0.432f), new Vector3(w * 0.5f, h * 0.1f, 0.006f), Brass, 0f);
                    break;
                }
                case K.Grill:   // a copper still
                {
                    float r = w * 0.36f;
                    for (int i = 0; i < 3; i++)
                        m.Bar(Quaternion.Euler(0, i * 120f, 0) * new Vector3(0, 0f, r * 0.9f) + new Vector3(-w * 0.12f, 0, 0), Quaternion.Euler(0, i * 120f, 0) * new Vector3(0, h * 0.2f, r * 0.7f) + new Vector3(-w * 0.12f, 0, 0), 0.03f, Dark * 2f);
                    var o = new Vector3(-w * 0.12f, h * 0.17f, 0);
                    m.Turn(o, new[] { (0f, 0f, Copper * 0.6f), (r * 0.8f, 0f, Copper * 0.6f), (r, h * 0.07f, Copper), (r, h * 0.34f, Copper), (r * 1.03f, h * 0.35f, Brass), (r * 1.03f, h * 0.38f, Brass), (r * 0.94f, h * 0.41f, Copper), (r * 0.5f, h * 0.53f, Copper), (r * 0.3f, h * 0.57f, Copper), (r * 0.3f, h * 0.63f, Brass), (r * 0.46f, h * 0.68f, Copper), (r * 0.4f, h * 0.76f, Copper), (0.03f, h * 0.81f, Copper), (0f, h * 0.81f, Copper) }, 20);
                    var a0 = o + new Vector3(0, h * 0.8f, 0);
                    var pts = new[] { a0, a0 + new Vector3(w * 0.08f, h * 0.015f, 0), a0 + new Vector3(w * 0.26f, -h * 0.05f, 0), new Vector3(w * 0.36f, h * 0.7f, 0), new Vector3(w * 0.37f, h * 0.46f, 0) };
                    for (int i = 0; i + 1 < pts.Length; i++)
                        m.Bar(pts[i], pts[i + 1], 0.035f, Copper, 0.01f);
                    m.Turn(new Vector3(w * 0.37f, 0, 0), new[] { (w * 0.12f, 0f, Wood), (w * 0.13f, h * 0.1f, Wood), (w * 0.13f, h * 0.12f, Dark * 2f), (w * 0.13f, h * 0.16f, Dark * 2f), (w * 0.13f, h * 0.36f, Wood), (w * 0.13f, h * 0.38f, Dark * 2f), (w * 0.13f, h * 0.42f, Dark * 2f), (w * 0.12f, h * 0.46f, Wood), (0f, h * 0.45f, Wood * 0.7f) }, 14);
                    m.Turn(new Vector3(-w * 0.12f, 0.005f, 0), new[] { (0f, 0f, Dark), (r * 0.6f, 0f, Dark), (r * 0.62f, 0.05f, Dark * 1.8f), (0f, 0.06f, new Color(0.35f, 0.11f, 0.05f)) }, 12);
                    Ticket(new Vector3(-w * 0.12f, h * 0.4f, r + 0.005f));
                    break;
                }
                case K.Lounger:   // a worn leather armchair
                {
                    var hide = new Color(0.30f, 0.16f, 0.09f);
                    foreach (float x in new[] { -1f, 1f }) foreach (float q in new[] { -1f, 1f })
                        m.Turn(new Vector3(x * w * 0.4f, 0, q * d * 0.38f), new[] { (0.02f, 0f, Wood), (0.032f, h * 0.1f, Wood) }, 8);
                    m.Box(new Vector3(0, h * 0.22f, 0), new Vector3(w * 0.96f, h * 0.26f, d * 0.94f), hide, 0.04f);
                    m.Box(new Vector3(0, h * 0.41f, d * 0.07f), new Vector3(w * 0.6f, h * 0.17f, d * 0.78f), hide * 1.35f, 0.05f);
                    m.Box(new Vector3(0, h * 0.67f, -d * 0.35f), new Vector3(w * 0.78f, h * 0.64f, d * 0.24f), hide * 1.15f, 0.06f, Quaternion.Euler(-6f, 0, 0));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        m.Box(new Vector3(s * w * 0.405f, h * 0.45f, d * 0.02f), new Vector3(w * 0.19f, h * 0.38f, d * 0.92f), hide * 1.1f, 0.05f);
                        for (int i = 0; i < 5; i++)
                            m.Box(new Vector3(s * w * 0.405f, h * (0.32f + i * 0.06f), d * 0.484f), new Vector3(0.018f, 0.018f, 0.01f), Brass, 0f);
                    }
                    for (int i = 0; i < 6; i++)
                        m.Box(new Vector3((i % 3 - 1) * w * 0.2f, h * (0.66f + i / 3 * 0.14f), -d * 0.225f - i / 3 * 0.012f), new Vector3(0.024f, 0.024f, 0.012f), hide * 0.5f, 0f);
                    break;
                }
                case K.Microwave:   // a gun case, two clasps
                {
                    var c = new Color(0.17f, 0.18f, 0.18f);
                    m.Box(new Vector3(0, h * 0.245f, 0), new Vector3(w, h * 0.47f, d * 0.96f), c, 0.025f);
                    m.Box(new Vector3(0, h * 0.745f, 0), new Vector3(w, h * 0.47f, d * 0.96f), c * 1.15f, 0.025f);
                    m.Box(new Vector3(0, h * 0.495f, 0), new Vector3(w * 1f, 0.012f, d * 0.98f), Steel * 1.4f, 0f);
                    for (int i = 0; i < 4; i++)
                        m.Box(new Vector3((i - 1.5f) * w * 0.22f, h * 0.5f, 0), new Vector3(0.03f, h * 0.996f, d * 0.98f), c * 1.5f, 0.008f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * w * 0.3f, h * 0.5f, d * 0.485f), new Vector3(0.06f, 0.075f, 0.02f), Steel * 1.5f, 0.005f);
                    m.Box(new Vector3(0, h * 0.6f, d * 0.487f), new Vector3(0.17f, 0.025f, 0.024f), Dark, 0.006f);
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * 0.08f, h * 0.55f, d * 0.487f), new Vector3(0.022f, h * 0.12f, 0.024f), Dark, 0f);
                    Ticket(new Vector3(w * 0.12f, h * 0.3f, d * 0.488f));
                    break;
                }
                default:
                    m.Box(new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d), Card, 0.02f);
                    break;
            }
            return m.Bake("evidence " + R.Kinds[k].Id);
        }
    }
}
