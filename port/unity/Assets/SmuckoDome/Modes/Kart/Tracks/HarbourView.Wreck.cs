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
    /// <summary>The wrecked galleon: ninety metres of her upright in the sand, a hole in her bow you could sail a boat through. Inside she's a
    /// cathedral of ribs: the gun deck under your wheels, a gallery of guns above it either side, the sun through her ports and her missing planks,
    /// ghosts at their work; and out through her smashed stern.</summary>
    public sealed partial class HarbourView
    {
        /// <summary>Metres back from S0 her stem stands, how far past S1 her stern is.</summary>
        const float Stem = 17f, Transom = 1.2f;

        void Wreck()
        {
            var sh = Shell("galleon");
            float len = (float)(sh.S1 - sh.S0), half = (float)sh.HalfW;
            Vec2 a = T.AtLap(sh.S0), d = Going(sh.S0 + len * 0.5);
            Matrix4x4 at = Frame(a, 0, d);
            const float Deck = (float)HarbourTrack.GunDeckY, Roof = Deck + DeckHigh, Rail = Roof + 3.2f, Keel = -3.4f;
            // her side's shape: fat at the water, in again to the rail; z from her stem (-Stem) to her transom
            float Out(float z, float y)
            {
                float h = Mathf.InverseLerp(Keel, Rail, y), side = 1f - 0.24f * Mathf.Pow(1f - h, 2.4f) - 0.05f * Mathf.Max(0f, h - 0.5f);
                float w = (half + 1.5f) * side;
                w = Mathf.Max(w, y > Deck - 1f && y < Roof - 1f ? half + 0.55f : 0f);
                if (z < 1f)
                {
                    float u = Mathf.Clamp01((1f - z) / (Stem + 1f - 2.5f * (1f - h)));
                    w *= Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, 2.3f)), 0.52f);
                }
                if (z > len - 12f)
                    w *= 1f - 0.12f * Mathf.Pow((z - len + 12f) / 14f, 2f);
                return w;
            }
            float Sheer(float z, float y) => y + 3.2f * Mathf.Pow(Mathf.Abs((z - len * 0.45f) / (len * 0.6f)), 2.4f) * Mathf.InverseLerp(6f, Rail, y);
            // the hole in her bow: ragged, taller than wide
            bool Hole(float z, float y, float x, int seed)
            {
                if (z > 0.5f || y > 13.5f)
                    return false;
                float rag = 1.6f * (Hs((int)(z * 1.7f), (int)(y * 1.1f), seed) - 0.3f), top = 12.6f - 0.045f * x * x;
                return Mathf.Abs(x) < 9.7f + rag * 0.6f && y < top + rag;
            }
            const float Strake = 0.72f, Step = 1.9f;
            int rows = (int)((Rail - Keel) / Strake), cols = (int)((len + Stem + Transom) / Step);
            var shell = new WildMesh();
            for (int i = 0; i < cols; i++)
            {
                float z0 = -Stem + Step * i, z1 = z0 + Step;
                for (int j = 0; j < rows; j++)
                {
                    float y0 = Keel + Strake * j, y1 = y0 + Strake * 0.95f, ym = (y0 + y1) * 0.5f;
                    foreach (float x in new[] { -1f, 1f })
                    {
                        float seedK = Hs(i / 2 + j * 3, (int)x + 2 + j, 9601);
                        // gun ports, two rows; planks gone here and there
                        bool port = z0 > 6f && z0 < len - 5f && (int)((z0 + 100f) / Step) % 4 == 1 && (j == (int)((Deck + 1.3f - Keel) / Strake) || j == (int)((Deck + 2.0f - Keel) / Strake) || j == (int)((Deck + 9.0f - Keel) / Strake) || j == (int)((Deck + 9.7f - Keel) / Strake));
                        if (port || ym > Deck + 2.5f && ym < Roof + 2f && seedK < 0.065f || Hole(z0 + Step * 0.5f, ym, Out(z0 + Step * 0.5f, ym) * x, 9602))
                            continue;
                        Vector3 P(float z, float y) => new Vector3(x * Out(z, y), Sheer(z, y), z);
                        bool wale = j == 9 || j == 10 || j == 21, gilt = j == 22, low = y0 < 1.2f;
                        var s = low ? S.Olive : gilt ? S.Ochre : wale ? S.Tar : j > 22 ? S.Paint : S.Bark;
                        float t = (low ? 0.2f : gilt ? 0.35f : 0.42f) + 0.28f * Hs(i / 3 + j * 7, j, 9603), o = wale ? 0.22f : 0f;
                        var up = new Vector3(x * o, 0, 0);
                        shell.Quad(P(z0, y0) + up, P(z1, y0) + up, P(z1, y1) + up, P(z0, y1) + up, new Vector3(x, 0.05f, z0 < 0f ? -0.6f : 0f), s, t - 0.08f, t + 0.08f, z0 * 0.4f, z1 * 0.4f);
                        if (z0 > -6f && ym > Deck - 2f && ym < Roof + 1f)   // (her planks from inside)
                            shell.Quad(P(z0, y0) - new Vector3(x * 0.14f, 0, 0), P(z1, y0) - new Vector3(x * 0.14f, 0, 0), P(z1, y1) - new Vector3(x * 0.14f, 0, 0), P(z0, y1) - new Vector3(x * 0.14f, 0, 0), new Vector3(-x, 0, 0), S.Plank, t - 0.2f, t - 0.05f, z0 * 0.4f, z1 * 0.4f);
                    }
                }
                if (i % 8 == 7 || i == cols - 1)
                {
                    shell.At = Matrix4x4.identity;
                    Put(shell, at, "galleon side");
                    shell = new WildMesh();
                }
            }
            // broken ends of planks round the hole, the stem post over it, her figurehead's stump
            var bow = new WildMesh();
            for (int k = 0; k < 34; k++)
            {
                float f = k / 33f * Mathf.PI, x = -Mathf.Cos(f) * 9.9f, y = 1.2f + 11.0f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f)), 0.55f);
                float z = 1f;
                for (float q = 1f; q > -Stem; q -= 0.4f)
                    if (Out(q, y) >= Mathf.Abs(x))
                        z = q;
                var p = new Vector3(x, y, z);
                var inn = (new Vector3(0, 6f, z) - p).normalized;
                bow.Limb(p - inn * 1.0f, p + inn * (0.6f + 1.6f * Hs(k, 1, 9604)) + new Vector3(0, 0, 0.8f * (Hs(k, 2, 9604) - 0.5f)), 0.3f, 0.06f, S.Plank, 4, k, 0.3f, false, 0.35f, 0.75f);
            }
            bow.Limb(new Vector3(0, 12.6f, -Stem + 1.4f), new Vector3(0, 21f, -Stem - 1.2f), 0.7f, 0.6f, S.Tar, 8, 1, 0.1f, true, 0.35f, 0.6f);
            bow.Limb(new Vector3(0, 20f, -Stem + 5f), new Vector3(0.6f, 27.5f, -Stem - 13f), 0.95f, 0.5f, S.Bark, 9, 2, 0.1f, true, 0.4f, 0.7f);
            foreach (float x in new[] { -1f, 1f })
                for (int k = 0; k < 5; k++)
                    bow.Limb(new Vector3(x * (2.6f - 0.4f * k), 20.2f - 0.4f * k, -Stem + 2.5f - 1.4f * k), new Vector3(x * 0.2f, 20.6f + 0.6f * k, -Stem - 1f - 2f * k), 0.16f, 0.13f, S.Ochre, 5, 0, 0, false, 0.4f, 0.6f);
            Skull(bow, new Vector3(0, 17.6f, -Stem - 1.6f), 2.0f);
            // weed hanging off her, a ramp of old planks up to the hole is the road's own
            for (int k = 0; k < 46; k++)
            {
                float z = Mathf.Lerp(-6f, len - 2f, Hs(k, 3, 9604)), y = 5f + 11f * Hs(k, 4, 9604), x = k % 2 == 0 ? -1f : 1f, l = 1.5f + 3.5f * Hs(k, 5, 9604);
                var p = new Vector3(x * (Out(z, y) + 0.12f), Sheer(z, y), z);
                bow.Quad(p + new Vector3(0, -l, -0.12f), p + new Vector3(0, -l * 0.9f, 0.15f), p + new Vector3(0, 0, 0.45f), p + new Vector3(0, 0, -0.4f), new Vector3(x, 0, 0), S.Olive, 0.15f, 0.5f);
            }
            Put(bow, at, "galleon bow");
            Below(at, len, Deck, Roof, Out);
            Above(at, len, Roof, Rail, Out, Sheer);
            SternLooks(at, len, Deck, Roof, Rail, Out);
        }

        static void Skull(WildMesh m, Vector3 c, float r, float to = -1f)
        {
            m.Blob(c, new Vector3(r, r * 1.05f, r), S.Trim, 3, 0.05f, 0.3f, 0.95f, null, 12, 8).Box(c + new Vector3(0, -r * 0.95f, to * r * 0.35f), new Vector3(r * 1.05f, r * 0.6f, r * 0.9f), S.Trim, null, 0.55f);
            foreach (float x in new[] { -1f, 1f })
                m.Blob(c + new Vector3(x * r * 0.42f, 0, to * r * 0.82f), new Vector3(r * 0.3f, r * 0.32f, r * 0.25f), S.Dark, 4, 0, 0f, 0.3f, null, 8, 6);
            for (int k = -2; k <= 2; k++)
                m.Box(c + new Vector3(k * r * 0.2f, -r * 1.05f, to * r * 0.81f), new Vector3(r * 0.04f, r * 0.4f, r * 0.05f), S.Dark, null, 0.3f);
        }

        void Put(WildMesh m, Matrix4x4 at, string name, bool shadow = true)
        {
            var g = m.Commit(Root, name, shadow);
            if (g != null)
            {
                g.transform.localPosition = at.GetColumn(3);
                g.transform.localRotation = at.rotation;
            }
        }

        void Put(RockMesh m, Matrix4x4 at, string name, Material mat)
        {
            var g = m.Commit(Root, name, mat, false);
            if (g != null)
            {
                g.transform.localPosition = at.GetColumn(3);
                g.transform.localRotation = at.rotation;
            }
        }

        readonly List<(Transform T, int K)> _hung = new List<(Transform, int)>();

        /// <summary>Below decks: her ribs, the posts and the gallery, two tiers of guns, beams overhead, light through what's missing, hammocks,
        /// chains, lamps that swing.</summary>
        void Below(Matrix4x4 at, float len, float deck, float roof, Func<float, float, float> hull)
        {
            const float Gallery = 6.6f;
            var sh = Shell("galleon");
            float Floor(float z) => (float)GroundH(T.AtLap(sh.S0 + Mathf.Clamp(z, 0f, len)));
            for (int part = 0; part < 4; part++)
            {
                var m = new WildMesh();
                float za = len * part / 4f, zb = len * (part + 1) / 4f;
                for (float z = Mathf.Ceil(za / 2.7f) * 2.7f; z < zb; z += 2.7f)
                    foreach (float x in new[] { -1f, 1f })
                    {   // the ribs: grown timbers, curving in to the beams
                        Vector3 last = Vector3.zero;
                        for (int k = 0; k <= 9; k++)
                        {
                            float y = Mathf.Lerp(-1f, roof + 0.4f, k / 9f), w = hull(z, y) - 0.35f - (k >= 7 ? (k - 6) * (k - 6) * 0.42f : 0f);
                            var p = new Vector3(x * w, y, z);
                            if (k > 0)
                                m.Limb(last, p, 0.32f, 0.32f, S.Bark, 5, k + (int)z, 0.1f, false, 0.25f + 0.03f * k, 0.28f + 0.03f * k);
                            last = p;
                        }
                    }
                // beams across, planks over them with gaps the sun gets in by
                for (float z = Mathf.Ceil(za / 5.4f) * 5.4f; z < zb; z += 5.4f)
                {
                    m.Box(new Vector3(0, roof + 0.25f, z), new Vector3(24.5f, 0.7f, 0.6f), S.Bark, null, 0.35f);
                    foreach (float x in new[] { -1f, 1f })
                        m.Limb(new Vector3(x * 11.6f, roof - 3.4f, z), new Vector3(x * 8.2f, roof, z), 0.26f, 0.26f, S.Bark, 5, 0, 0, false, 0.3f, 0.4f);
                }
                for (float z = za; z < zb; z += 0.62f)
                    for (int q = 0; q < 6; q++)
                    {
                        int k = (int)(z * 10);
                        if (Hs(k / 25, q, 9611) < 0.12f)
                            continue;
                        float t = 0.2f + 0.25f * Hs(k, q, 9612);
                        m.Quad(new Vector3(-12.3f + 4.1f * q, roof + 0.62f, z), new Vector3(-8.25f + 4.1f * q, roof + 0.62f, z), new Vector3(-8.25f + 4.1f * q, roof + 0.62f, z + 0.58f), new Vector3(-12.3f + 4.1f * q, roof + 0.62f, z + 0.58f), Vector3.down, S.Plank, t, t + 0.08f, 0f, 3f);
                    }
                // the posts and the gallery they carry
                for (float z = 7f; z < len - 3f; z += Bay)
                    if (z >= za && z < zb)
                        foreach (float x in new[] { -1f, 1f })
                        {
                            float f = Floor(z);
                            m.Box(new Vector3(x * 9.15f, (f + roof) * 0.5f, z), new Vector3(0.5f, roof - f, 0.5f), S.Bark, null, 0.45f);
                            foreach (float y in new[] { f + 0.3f, deck + Gallery - 0.6f, roof - 0.6f })
                                m.Box(new Vector3(x * 9.15f, y, z), new Vector3(0.75f, 0.5f, 0.75f), y < deck + 2f ? S.Tar : S.Ochre, null, 0.4f);
                            foreach (float s in new[] { -1f, 1f })
                                m.Limb(new Vector3(x * 9.15f, deck + Gallery - 2.0f, z), new Vector3(x * 9.15f, deck + Gallery - 0.2f, z + s * 1.9f), 0.17f, 0.17f, S.Bark, 5, 0, 0, false, 0.4f, 0.5f);
                        }
                foreach (float x in new[] { -1f, 1f })
                {
                    for (float z = Mathf.Max(5f, za); z < Mathf.Min(zb, len - 2f); z += 0.6f)
                    {
                        int k = (int)(z * 10);
                        if (Hs(k / 19, (int)x + 3, 9613) < 0.13f)
                            continue;   // (it has holes in it too)
                        float t = 0.4f + 0.25f * Hs(k, (int)x + 5, 9613);
                        m.Box(new Vector3(x * 10.6f, deck + Gallery, z + 0.29f), new Vector3(3.1f, 0.14f, 0.55f), S.Plank, null, t);
                    }
                    Rail(m, new Vector3(x * 9.1f, deck + Gallery + 0.05f, Mathf.Max(5f, za)), new Vector3(x * 9.1f, deck + Gallery + 0.05f, Mathf.Min(zb, len - 2f)), 1.0f, S.Ochre, 0.8f, 0.055f);
                }
                Put(m, at, "galleon frames", false);
            }
            // guns: below at the ports, above on the gallery
            foreach (var (z, side) in _hullGuns)
            {
                float f = Floor((float)z);
                Cannon(Root, at.MultiplyPoint3x4(new Vector3(side * 10.4f, f + 0.05f, (float)z)), at.rotation * Quaternion.Euler(0, side * 90f, 0), 0.95f);
                if ((int)z % 3 != 0)
                    Cannon(Root, at.MultiplyPoint3x4(new Vector3(side * 10.9f, deck + Gallery + 0.1f, (float)z)), at.rotation * Quaternion.Euler(0, side * 90f, 0), 0.7f);
            }
            var bits = new WildMesh();
            for (int k = 0; k < 16; k++)
            {   // hammocks slung between posts, chests, shot, barrels against the side
                float z = 9.5f + 4.2f * k, x = k % 2 == 0 ? -1f : 1f, f = Floor(z);
                if (z > len - 6f)
                    break;
                if (k % 3 == 0)
                    Barrel(bits, new Vector3(x * 10.9f, f, z + 1.6f), Quaternion.identity, 0.5f, 1.25f, k);
                for (int q = 0; q < 8; q++)
                {
                    float f0 = q / 8f, f1 = (q + 1) / 8f;
                    Vector3 P(float g, float s) => new Vector3(x * 10.9f + s * 0.42f * Mathf.Sin(g * Mathf.PI), deck + 5.2f - 1.0f * 4f * g * (1f - g), z - 1.6f + 3.2f * g);
                    if (k % 4 != 1)
                        bits.Quad(P(f0, -1), P(f0, 1), P(f1, 1), P(f1, -1), Vector3.up, k % 3 == 1 ? S.Canvas3 : S.Sail, 0.3f, 0.5f);
                }
            }
            for (int k = 0; k < 7; k++)   // (chains down from the beams)
                Chain(bits, new Vector3(-7f + 2.3f * k, roof - 0.1f, 8f + 9.6f * k), new Vector3(-7f + 2.3f * k + 0.1f, roof - 4.5f - 2f * Hs(k, 1, 9614), 8f + 9.6f * k), 0f, 16, 0.13f);
            Put(bits, at, "galleon litter", false);
            // lamps swinging from the beams down the middle
            for (int k = 0; k < 7; k++)
            {
                float z = 10.5f + 10.2f * k;
                if (z > len - 3f)
                    break;
                float x = k % 2 == 0 ? -4.4f : 4.4f;
                var g = Node("hung lamp");
                g.localPosition = at.MultiplyPoint3x4(new Vector3(x, roof, z));
                g.localRotation = at.rotation;
                var w = new WildMesh();
                var l = new RockMesh();
                Rope(w, Vector3.zero, new Vector3(0, -5.0f, 0), 0.04f);
                Lantern(w, l, new Vector3(0, -5.7f, 0), 0.42f);
                w.Commit(g, "lamp", false);
                l.Commit(g, "flame", LampM, false);
                _hung.Add((g, k));
                Light(ToGd(at.MultiplyPoint3x4(new Vector3(x * 0.9f, roof - 6.3f, z))), k % 3 == 2 ? Col(0.4, 1.0, 0.65) : Col(1.0, 0.66, 0.34), 25.0, 110.0);
            }
            // the sun through her west side and her deck
            for (int k = 0; k < 9; k++)
            {
                float z = 5f + 7.8f * k, x = 11.8f, y = k % 2 == 0 ? deck + 9.2f : roof - 0.4f;   // (her right side looks west: the sun's)
                Vector3 top = at.MultiplyPoint3x4(new Vector3(k % 2 == 0 ? x : 3f + 6f * Hs(k, 2, 9615), y, z));
                var way = -(Way(SunTo) + Vector3.up * SunUp * 1.35f).normalized;
                float down = (top.y - (deck + 0.1f)) / -way.y;
                Shaft(top, top + way * Mathf.Min(down, 21f), 0.45f, 1.25f, new Color(0.75f, 0.5f, 0.24f, 0.5f));
            }
        }

        static System.Numerics.Vector3 ToGd(Vector3 p) => SmuckoDome.Game.Space.GdSpace.ToGd(p);

        /// <summary>On deck and over it: broken masts, torn sails, fallen rigging, her forecastle and her high poop.</summary>
        void Above(Matrix4x4 at, float len, float roof, float rail, Func<float, float, float> hull, Func<float, float, float> sheer)
        {
            WildMesh m = new WildMesh(), cloth = new WildMesh();
            foreach (float x in new[] { -1f, 1f })
                for (float z = -8f; z < len - 14f; z += 2f)
                    if (Hs((int)z, (int)x + 2, 9621) > 0.25f)
                        Rail(m, new Vector3(x * hull(z, rail), sheer(z, rail), z), new Vector3(x * hull(z + 2f, rail), sheer(z + 2f, rail), z + 2f), 1.1f, S.Bark, 1f, 0.09f);
            // foremast, a snapped main mast, the mizzen leaning
            void Broken(float z, float tall, float lean, float side, int seed, bool snapped)
            {
                Vector3 foot = new Vector3(0, roof, z), top = foot + new Vector3(side * tall, tall, lean * tall);
                m.Limb(foot, top, 1.0f, 0.62f, S.Bark, 10, seed, 0.08f, true, 0.35f, 0.7f);
                if (snapped)
                {   // (splinters; and the rest of it hangs down over her side)
                    for (int k = 0; k < 7; k++)
                        m.Limb(top + new Vector3(Mathf.Cos(k) * 0.4f, -0.3f, Mathf.Sin(k) * 0.4f), top + new Vector3(Mathf.Cos(k) * 0.55f, 1.2f + 1.6f * Hs(k, seed, 9622), Mathf.Sin(k) * 0.55f), 0.22f, 0.03f, S.Plank, 4);
                    m.Limb(top + new Vector3(-0.5f, -1.5f, 0.6f), new Vector3(-21f, 4f, z + 9f), 0.6f, 0.3f, S.Bark, 9, seed + 1, 0.08f, true, 0.5f, 0.7f);
                    m.Limb(new Vector3(-13f, 11f, z - 1f), new Vector3(-14.5f, 14f, z + 12f), 0.24f, 0.2f, S.Bark, 7);
                    for (int k = 0; k < 6; k++)
                        cloth.Quad(new Vector3(-13.6f, 11.6f + 0.35f * k, z + 0.6f + 1.8f * k), new Vector3(-13.9f, 12f + 0.35f * k, z + 2.3f + 1.8f * k), new Vector3(-16.5f - Hs(k, 1, 9623), 5.5f + 2f * Hs(k, 2, 9623), z + 2.0f + 1.8f * k), new Vector3(-16.2f - Hs(k, 3, 9623), 5f + 2f * Hs(k, 4, 9623), z + 0.7f + 1.8f * k), new Vector3(-1, 0.4f, 0), S.Sail, 0.5f, 0.25f);
                    return;
                }
                for (int k = 0; k < 3; k++)
                {
                    float f = 0.42f + 0.24f * k, w = 10.5f - 2.4f * k;
                    var c = Vector3.Lerp(foot, top, f + 0.18f);
                    m.Limb(c + new Vector3(-w, -0.7f + k * 0.5f, 0.6f), c + new Vector3(w, 0.8f - k * 0.4f, 0.6f), 0.24f, 0.24f, S.Bark, 7, 0, 0, true, 0.4f, 0.6f);
                    Sail(cloth, c + new Vector3(0, -tall * 0.2f, 0.75f), tall * 0.2f, w * 0.92f, w * 0.86f, 2.2f, S.Sail, seed + k * 9, 0.42f);
                    foreach (float x in new[] { -1f, 1f })
                        Rope(m, c + new Vector3(x * w, 0, 0.6f), new Vector3(x * 12f, rail, z - 5f), 0.05f, 1.2f, S.Tar, 4);
                }
                foreach (float x in new[] { -1f, 1f })
                    for (int k = 0; k < 4; k++)
                        if (Hs(k, seed, 9624) > 0.3f)
                            Rope(m, new Vector3(x * hull(z, rail), rail, z - 3f + 2f * k), Vector3.Lerp(foot, top, 0.62f), 0.07f);
            }
            Broken(7f, 27f, -0.08f, 0.05f, 31, false);
            Broken(34f, 13f, 0.1f, -0.04f, 32, true);
            Broken(58f, 25f, 0.14f, 0.09f, 33, false);
            // forecastle and poop: a red house at each end, higher aft
            foreach (var (z0, z1, h, w) in new[] { (-9f, 4f, 4.2f, 9.5f), (len - 24f, len + 0.6f, 6f, 11.4f), (len - 13f, len + 1.4f, 11.5f, 10.2f) })
            {
                float y0 = roof + 0.5f, zc = (z0 + z1) * 0.5f;
                for (int q = 0; q < (int)(h / 0.8f); q++)
                {
                    float y = y0 + 0.8f * q, t = 0.35f + 0.2f * Hs(q, (int)z0, 9625), ww = w * (1f - 0.016f * q);
                    foreach (float x in new[] { -1f, 1f })
                        m.Quad(new Vector3(x * ww, y, z0), new Vector3(x * ww, y, z1), new Vector3(x * ww * 0.985f, y + 0.76f, z1), new Vector3(x * ww * 0.985f, y + 0.76f, z0), new Vector3(x, 0.1f, 0), q % 4 == 3 ? S.Ochre : q % 4 == 0 ? S.Tar : S.Paint, t - 0.05f, t + 0.1f, 0f, 6f);
                    m.Quad(new Vector3(-ww, y, z0), new Vector3(ww, y, z0), new Vector3(ww * 0.985f, y + 0.76f, z0), new Vector3(-ww * 0.985f, y + 0.76f, z0), Vector3.back, q % 4 == 3 ? S.Ochre : S.Bark, t - 0.05f, t + 0.1f, 0f, 6f);
                }
                m.Box(new Vector3(0, y0 + h, zc), new Vector3(w * 1.95f, 0.3f, z1 - z0), S.Plank, null, 0.45f);
                foreach (float x in new[] { -1f, 1f })
                    Rail(m, new Vector3(x * w * 0.94f, y0 + h, z0), new Vector3(x * w * 0.94f, y0 + h, z1), 1.1f, S.Ochre, 1.1f, 0.08f);
                for (int k = 0; k < 3; k++)
                    foreach (float x in new[] { -1f, 1f })
                        m.Box(new Vector3(x * (w * 0.97f + 0.05f), y0 + h * 0.5f, Mathf.Lerp(z0, z1, 0.22f + 0.28f * k)), new Vector3(0.16f, 1.7f, 1.4f), S.Dark, null, 0.3f).Box(new Vector3(x * (w * 0.97f + 0.12f), y0 + h * 0.5f, Mathf.Lerp(z0, z1, 0.22f + 0.28f * k)), new Vector3(0.1f, 1.8f, 0.12f), S.Ochre);
            }
            Put(m, at, "galleon rigging");
            Put(cloth, at, "galleon rags");
        }

        /// <summary>Her stern from outside (what you look back at from the causeway) and the smashed great window you leave by.</summary>
        void SternLooks(Matrix4x4 at, float len, float deck, float roof, float rail, Func<float, float, float> hull)
        {
            WildMesh m = new WildMesh();
            var glow = new RockMesh();
            float z = len + Transom;
            // above the way out: courses of planks, two rows of windows, some broken, gilt everywhere it's stayed on
            const float Way_ = 12.6f;
            for (float y = Way_; y < roof + 12f; y += 0.8f)
            {
                float w = Mathf.Lerp(12.6f, 9.6f, Mathf.InverseLerp(Way_, roof + 12f, y)), lean = 0.12f * (y - Way_), t = 0.35f + 0.22f * Hs((int)(y * 3), 1, 9631);
                m.Quad(new Vector3(-w, y, z + lean), new Vector3(w, y, z + lean), new Vector3(w * 0.99f, y + 0.77f, z + lean + 0.1f), new Vector3(-w * 0.99f, y + 0.77f, z + lean + 0.1f), Vector3.forward, (int)(y * 1.25f) % 5 == 0 ? S.Ochre : (int)(y * 1.25f) % 5 == 2 ? S.Paint : S.Bark, t - 0.05f, t + 0.1f, 0f, 9f);
                m.Quad(new Vector3(-w, y, z + lean - 0.3f), new Vector3(w, y, z + lean - 0.3f), new Vector3(w * 0.99f, y + 0.77f, z + lean - 0.2f), new Vector3(-w * 0.99f, y + 0.77f, z + lean - 0.2f), Vector3.back, S.Plank, 0.2f, 0.3f, 0f, 9f);
            }
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 7 - row; k++)
                {
                    float y = roof + 1.6f + 5.2f * row, w = 10.2f - 1.6f * row, x = Mathf.Lerp(-w, w, k / (6f - row));
                    if (Hs(k, row, 9632) < 0.6f)
                        Pane(m, glow, new Vector3(x, y, z + 0.12f * (y - Way_) + 0.2f), Vector3.forward, 1.9f, 2.7f);
                    else
                        m.Box(new Vector3(x, y, z + 0.12f * (y - Way_) + 0.1f), new Vector3(1.9f, 2.7f, 0.2f), S.Dark, null, 0.25f).Limb(new Vector3(x - 0.8f, y - 1f, z + 0.12f * (y - Way_) + 0.3f), new Vector3(x + 0.5f, y + 1.1f, z + 0.12f * (y - Way_) + 0.3f), 0.09f, 0.07f, S.Ochre, 4);
                }
            // the great window: its frame still stands, bars bent and broken out of the way of anything lower than a mast
            for (int k = 0; k < 18; k++)
            {
                float a0 = Mathf.PI * k / 18f, a1 = Mathf.PI * (k + 1) / 18f;
                Vector3 P(float a, float r) => new Vector3(-Mathf.Cos(a) * (9.6f + r), 6.4f + (6.4f + r) * Mathf.Sin(a), z + 0.2f);
                m.Limb(P(a0, 0), P(a1, 0), 0.5f, 0.5f, S.Ochre, 7, k, 0.12f, false, 0.4f, 0.7f).Limb(P(a0, 0.75f), P(a1, 0.75f), 0.22f, 0.22f, S.Tar, 6, k, 0.12f, false, 0.4f, 0.7f);
                m.Quad(P(a0, 0.2f), P(a1, 0.2f), new Vector3(P(a1, 0).x < 0 ? Mathf.Min(P(a1, 0).x, -12.4f * Mathf.Abs(Mathf.Cos(a1))) : Mathf.Max(P(a1, 0).x, 12.4f * Mathf.Abs(Mathf.Cos(a1))), Way_ + 0.4f, z + 0.1f), new Vector3(P(a0, 0).x < 0 ? Mathf.Min(P(a0, 0).x, -12.4f * Mathf.Abs(Mathf.Cos(a0))) : Mathf.Max(P(a0, 0).x, 12.4f * Mathf.Abs(Mathf.Cos(a0))), Way_ + 0.4f, z + 0.1f), Vector3.forward, S.Bark, 0.4f, 0.5f);
                if (k > 2 && k < 15)
                    m.Limb(P(a0, 0), P(a0, -1.4f - 2.6f * Hs(k, 1, 9633)) + new Vector3(0.5f * (Hs(k, 2, 9633) - 0.5f), 0, 0.9f * (Hs(k, 3, 9633) - 0.3f)), 0.13f, 0.08f, S.Ochre, 4, 0, 0, false, 0.5f, 0.6f);
            }
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(new Vector3(x * 9.75f, 3.0f, z + 0.2f), new Vector3(1.0f, 7.2f, 1.0f), S.Ochre, null, 0.45f);
                m.Quad(new Vector3(x * 10f, -1.5f, z + 0.1f), new Vector3(x * 13f, -1.5f, z + 0.1f), new Vector3(x * 12.6f, Way_ + 0.4f, z + 0.1f), new Vector3(x * 10f, Way_ + 0.4f, z + 0.1f), Vector3.forward, S.Bark, 0.3f, 0.5f, 0f, 3f);
                // quarter galleries: a gilt bay hanging off each corner
                m.Blob(new Vector3(x * 12.6f, roof - 1.5f, z - 3f), new Vector3(1.7f, 1.6f, 3f), S.Ochre, 3, 0.05f, 0.2f, 0.5f, null, 10, 5);
                m.Box(new Vector3(x * 12.9f, roof + 1.3f, z - 3f), new Vector3(2.2f, 3.4f, 5.2f), S.Paint, null, 0.4f);
                for (int k = 0; k < 3; k++)
                    Pane(m, glow, new Vector3(x * 14.06f, roof + 1.4f, z - 4.7f + 1.7f * k), new Vector3(x, 0, 0), 1.1f, 2.0f);
                m.Limb(new Vector3(x * 12.9f, roof + 3f, z - 3f), new Vector3(x * 12.7f, roof + 5.5f, z - 3f), 2.4f, 0.15f, S.Slate, 8, 0, 0, false, 0.4f, 0.7f);
            }
            Skull(m, new Vector3(0, roof + 13.2f, z + 2.4f), 1.5f, 1f);
            for (int k = -1; k <= 1; k++)
            {
                var p = new Vector3(k * 6.5f, roof + 14.4f + (k == 0 ? 2.4f : 0f), z + 2.6f);
                m.Limb(new Vector3(p.x, roof + 11.5f, z + 1.4f), p - Vector3.up * 0.9f, 0.14f, 0.1f, S.Ochre, 6);
                Lantern(m, glow, p, 0.8f);
            }
            Put(m, at, "galleon stern");
            Put(glow, at, "galleon windows", PaneM);
            // the bones of older wrecks on the beach
            var ribs = new WildMesh();
            foreach (var (c, yaw, n, size) in new[] { (V(-148, -14), 20f, 6, 1f), (V(-150, 40), -35f, 7, 1.2f), (V(-138, -30), 70f, 4, 0.7f) })
            {
                ribs.At = Matrix4x4.TRS(L(c, -0.6), Quaternion.Euler(0, yaw, 8), Vector3.one * size);
                ribs.Limb(new Vector3(0, 0.3f, -n * 1.3f), new Vector3(0, 0.9f, n * 1.4f), 0.4f, 0.3f, S.Bark, 6, 1, 0.2f, true, 0.4f, 0.7f);
                for (int k = 0; k < n; k++)
                    foreach (float x in new[] { -1f, 1f })
                    {
                        float zz = (k - (n - 1) * 0.5f) * 2.3f, h = 3.6f + 1.6f * Hs(k, (int)x + 2, 9641), w = 2.9f - 0.12f * (k - n * 0.4f) * (k - n * 0.4f);
                        var last = new Vector3(0, 0.4f, zz);
                        for (int q = 1; q <= 4; q++)
                        {
                            var p = new Vector3(x * w * Mathf.Sin(q * 0.42f), 0.3f + h * (1f - Mathf.Cos(q * 0.42f)), zz);
                            ribs.Limb(last, p, 0.24f - 0.03f * q, 0.21f - 0.03f * q, S.Bark, 5, k, 0.15f, true, 0.4f, 0.75f);
                            last = p;
                        }
                    }
            }
            ribs.At = Matrix4x4.identity;
            ribs.Commit(Root, "old bones");
        }

        void WreckFrame(float now)
        {
            foreach (var (g, k) in _hung)
                g.localRotation = Quaternion.Euler(9f * Mathf.Sin(now * 1.3f + k * 0.4f), 0, 7f * Mathf.Sin(now * 1.1f + k * 0.5f + 1f));
        }
    }
}
