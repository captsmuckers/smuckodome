using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What THE PRIZE CAGE looks like (2026-12-23): brass bars under a walnut cornice, tufted leather and lit shelves with the house's gold
    /// behind them, and every prize on a turning stand with a lamp over it: the shop's own models in the prize's own colour, what you
    /// buy is what you wear. The bars stand so that none hides a prize from its button. Looks only.
    /// </summary>
    public sealed class CageLook : MonoBehaviour
    {
        const float W = 4.6f, Bars = 1.2f, Back = -1.02f, StandZ = 0.62f, Top = 2.62f, Pitch = 0.9f;
        readonly List<Transform> _turn = new List<Transform>();

        /// <summary>The fixed cage, in room space round `at` (CasinoRoom.Cage). Its front faces +Z.</summary>
        public static void Room(Transform root, Vec3 at)
        {
            if (!Bld.Draws)
                return;
            var b = new KitBuilder(root, at, default, "cage");
            b.Box(CasinoKit.Walnut, new Vec3(W + 0.1f, 0.06f, 2.36f), new Vec3(0, 0.03f, 0.05f), 0.01f);
            // the back: walnut below, tufted oxblood above, two shelves with a strip of light under each
            b.Box(CasinoKit.Walnut, new Vec3(W, 1.02f, 0.10f), new Vec3(0, 0.55f, Back), 0.01f);
            b.Box(CasinoKit.Tufted(CasinoKit.Oxblood), new Vec3(W, 1.50f, 0.08f), new Vec3(0, 1.80f, Back), 0.02f);
            for (int i = 0; i < 4; i++)
                b.Panel(CasinoKit.Lacquer(CasinoKit.Oxblood), 1.02f, 0.74f, new Vec3(-1.68f + i * 1.12f, 0.57f, Back + 0.055f));
            foreach (float y in new[] { 1.24f, 1.90f })
            {
                b.Box(CasinoKit.Walnut, new Vec3(W - 0.16f, 0.045f, 0.34f), new Vec3(0, y, Back + 0.20f), 0.012f);
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-W * 0.5f + 0.09f, y, Back + 0.372f), new Vec3(W * 0.5f - 0.09f, y, Back + 0.372f) }, 0.020f, 0.030f, false, 8);
            }
            foreach (float y in new[] { 1.865f, 2.50f })
                b.Box(CasinoKit.Lit(new Rgba(1f, 0.70f, 0.36f), 2.0f), new Vec3(W - 0.24f, 0.012f, 0.03f), new Vec3(0, y, Back + 0.26f), 0.003f);
            // corner posts, the cornice
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { Bars, Back })
                {
                    b.Box(CasinoKit.Walnut, new Vec3(0.11f, Top, 0.11f), new Vec3(sx * (W * 0.5f + 0.01f), Top * 0.5f, z), 0.014f);
                    b.Ball(CasinoKit.Brass, 0.055f, new Vec3(sx * (W * 0.5f + 0.01f), Top + 0.19f, z));
                }
            b.Box(CasinoKit.Walnut, new Vec3(W + 0.20f, 0.15f, 0.18f), new Vec3(0, Top + 0.055f, Bars), 0.03f);
            foreach (float sx in new[] { -1f, 1f })
                b.Box(CasinoKit.Walnut, new Vec3(0.16f, 0.13f, Bars - Back), new Vec3(sx * (W * 0.5f + 0.01f), Top + 0.05f, (Bars + Back) * 0.5f), 0.025f);
            foreach (float y in new[] { Top - 0.02f, Top + 0.13f })
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-W * 0.5f - 0.10f, y, Bars + 0.09f), new Vec3(W * 0.5f + 0.10f, y, Bars + 0.09f) }, 0.022f, 0.022f, false, 8);
            // the bars: turned brass, a collar at half height, a round arch from each to the next under the cornice
            var bars = new List<(float X, float Z, bool Side)>();
            for (float x = -Pitch * 2.25f; x < Pitch * 2.5f; x += Pitch * 0.5f)
                bars.Add((x, Bars, false));
            foreach (var (x, z, _) in bars)
                Bar(b, x, z);
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 1; i < 6; i++)
                    Bar(b, sx * (W * 0.5f + 0.01f), Back + (Bars - Back) * i / 6f);
            for (int i = 0; i + 1 < bars.Count; i++)
            {
                var arch = new List<Vec3>();
                float x0 = bars[i].X, x1 = bars[i + 1].X;
                for (int k = 0; k <= 12; k++)
                {
                    float a = Mathf.PI * k / 12f;
                    arch.Add(new Vec3((x0 + x1) * 0.5f - Mathf.Cos(a) * (x1 - x0) * 0.5f, Top - 0.27f + Mathf.Sin(a) * 0.225f, Bars));
                }
                b.Bar(CasinoKit.Brass, arch, 0.020f, 0.020f, false, 8);
            }
            foreach (float y in new[] { 1.06f, Top - 0.28f })
            {
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-W * 0.5f, y, Bars), new Vec3(W * 0.5f, y, Bars) }, 0.026f, 0.034f, false, 8);
                foreach (float sx in new[] { -1f, 1f })
                    b.Bar(CasinoKit.Brass, new[] { new Vec3(sx * (W * 0.5f + 0.01f), y, Back), new Vec3(sx * (W * 0.5f + 0.01f), y, Bars) }, 0.026f, 0.034f, false, 8);
            }
            b.Done();
            Hoard(root, at);
            CasinoRoom.PointLight(root, at + new Vec3(-1.15f, 2.30f, 0.05f), new Rgba(1f, 0.80f, 0.52f), 0.7f, 2.0f);
            CasinoRoom.PointLight(root, at + new Vec3(1.15f, 2.30f, 0.05f), new Rgba(1f, 0.80f, 0.52f), 0.7f, 2.0f);
        }

        static void Bar(KitBuilder b, float x, float z)
        {
            b.Turn(CasinoKit.Brass, new[] { new Vector2(0.032f, 0.06f), new Vector2(0.032f, 0.085f), new Vector2(0.0145f, 0.11f), new Vector2(0.0145f, 1.66f), new Vector2(0.026f, 1.685f), new Vector2(0.030f, 1.705f), new Vector2(0.026f, 1.725f),
                new Vector2(0.0145f, 1.75f), new Vector2(0.0145f, Top) }, new Vec3(x, 0, z), default, 14);
        }

        /// <summary>The house's money on the shelves: gold bars, bundled notes, chips (gold bars in code when the pack isn't there).</summary>
        static void Hoard(Transform root, Vec3 at)
        {
            float z = Back + 0.20f;
            var g = new KitBuilder(root, at, default, "cage gold");
            var gold = CasinoKit.Surface("brass", new Rgba(1.0f, 0.72f, 0.20f), 0.5f, 1.0f);
            foreach (float x in new[] { -1.35f, 1.35f })
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 4 - row; i++)
                        g.Box(gold, new Vec3(0.085f, 0.048f, 0.20f), new Vec3(x + (i - (3 - row) * 0.5f) * 0.098f, 1.264f + 0.026f + row * 0.050f, z + 0.02f), 0.010f);
            foreach (var (x0, y) in new[] { (-0.45f, 1.265f), (0.45f, 1.265f), (-1.8f, 1.925f), (0f, 1.925f), (1.8f, 1.925f) })
                for (int s = 0; s < 4; s++)
                    Chips(g, new Vec3(x0 - 0.18f + s * 0.12f, y, z + 0.03f), 9 + (s * 5 + (int)(x0 * 10) + 20) % 7, s);
            g.Done();
            foreach (float x in new[] { -0.9f, 0.9f })
                Bld.Model(root, "casino/cash_stack", at + new Vec3(x, 1.925f, z + 0.02f), new Vec3(0.42f, 0.30f, 0.26f));
            foreach (float x in new[] { -2.0f, 0f, 2.0f })
                Bld.Model(root, "casino/cash_bundle", at + new Vec3(x, 1.265f, z + 0.02f), new Vec3(0.24f, 0.14f, 0.24f), x * 9);
        }

        static readonly Rgba[] ChipCol = { new Rgba(0.60f, 0.04f, 0.05f), new Rgba(0.05f, 0.05f, 0.06f), new Rgba(0.04f, 0.34f, 0.16f), new Rgba(0.06f, 0.14f, 0.50f) };

        /// <summary>A stack of chips as one turned piece: a groove between every two, an ivory ring let into the top one.</summary>
        public static void Chips(KitBuilder b, Vec3 at, int count, int col, float r = 0.052f)
        {
            const float h = 0.0115f, e = 0.0022f;
            var p = new List<Vector2> { new Vector2(0, 0) };
            for (int i = 0; i < count; i++)
                p.AddRange(new[] { new Vector2(r - e, i * h), new Vector2(r, i * h + e), new Vector2(r, (i + 1) * h - e), new Vector2(r - e, (i + 1) * h) });
            p.Add(new Vector2(0, count * h));
            b.Turn(CasinoKit.Lacquer(ChipCol[col & 3]), p, at, default, 20);
            b.Turn(CasinoKit.Lacquer(CasinoKit.Ivory), new[] { new Vector2(r * 0.80f, count * h + 0.0006f), new Vector2(r * 0.60f, count * h + 0.0006f) }, at, default, 20);
        }

        /// <summary>The counter along the bars and the prizes on their stands.</summary>
        public static CageLook? Make(CageTable t, Vec3 mid, Vec3 n, Vec3 d, float w)
        {
            if (!Bld.Draws)
                return null;
            var go = new GameObject("cage look");
            go.transform.SetParent(t.Root, false);
            var k = go.AddComponent<CageLook>();
            var c = new KitBuilder(go.transform, default, default, "prize counter");
            c.Desk(mid, n, d, w, 0.36f);
            c.At(new Vec3(mid.X, L.C.Y, mid.Z - 0.065f), new Vec3(0, -90, 0));
            c.Pedestal(new Vec3(0.23f, 0.89f, w - 0.08f), default, CasinoKit.Lacquer(CasinoKit.Oxblood));
            c.Done();
            var s = new KitBuilder(go.transform, default, default, "prize stands");
            for (int i = 0; i < t.Prizes.Count; i++)
            {
                var at = L.At(CasinoRoom.Cage + new Vec3(-Pitch * 2f + i * Pitch, 0, StandZ));
                // a turned column, a black velvet top in a brass rim, a ring of light under the rim
                s.Turn(CasinoKit.OldBrass, new[] { new Vector2(0, 0.06f), new Vector2(0.21f, 0.06f), new Vector2(0.21f, 0.09f), new Vector2(0.18f, 0.115f) }, at, default, 32);
                s.Turn(CasinoKit.Walnut, new[] { new Vector2(0.18f, 0.10f), new Vector2(0.13f, 0.16f), new Vector2(0.10f, 0.26f), new Vector2(0.095f, 0.70f), new Vector2(0.12f, 0.82f), new Vector2(0.17f, 0.90f), new Vector2(0.23f, 0.95f), new Vector2(0.23f, 1.10f) }, at, default, 32);
                s.Turn(CasinoKit.Lit(new Rgba(1f, 0.72f, 0.40f), 2.2f), new[] { new Vector2(0.236f, 1.075f), new Vector2(0.236f, 1.095f) }, at, default, 32);
                s.Turn(CasinoKit.Brass, new[] { new Vector2(0.23f, 1.10f), new Vector2(0.255f, 1.105f), new Vector2(0.258f, 1.125f), new Vector2(0.245f, 1.140f), new Vector2(0.225f, 1.138f) }, at, default, 40);
                s.Turn(CasinoKit.Felt(CasinoKit.Ink), new[] { new Vector2(0.228f, 1.134f), new Vector2(0, 1.134f) }, at, default, 32);
                var p = new GameObject("prize " + t.Prizes[i]).transform;
                p.SetParent(go.transform, false);
                p.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(at + new Vec3(0, 1.137f, 0));
                Prize(p, t.Prizes[i]);
                k._turn.Add(p);
            }
            s.Done();
            return k;
        }

        /// <summary>The prize itself: the wearable's own model, tinted as Wear tints it, a little bigger than worn.</summary>
        static void Prize(Transform p, string id)
        {
            var it = Cosmetics.Items[id];
            if (id == VisorModel.Id && VisorModel.Put(p) is GameObject visor)
            {
                visor.transform.localScale = Vector3.one * 0.40f;
                visor.transform.localPosition = new Vector3(0f, 0.115f, 0f);
                visor.transform.localRotation = Quaternion.Euler(0f, 180f - (float)it.Yaw, 0f) * Quaternion.Euler(0f, 0f, -10f);
                var st = new KitBuilder(p, default, default, "visor stand");   // (a dark felt head to hang it on)
                st.Turn(CasinoKit.Felt(CasinoKit.Ink), new[] { new Vector2(0.105f, 0f), new Vector2(0.118f, 0.04f), new Vector2(0.150f, 0.12f), new Vector2(0.152f, 0.17f), new Vector2(0.128f, 0.225f), new Vector2(0.075f, 0.258f), new Vector2(0f, 0.268f) }, default, default, 28);
                st.Done();
                return;
            }
            string mdl = it.Model ?? id;
            var prefab = Models.Load(mdl.Contains("/") ? mdl : "wear/" + mdl);
            float up = it.Slot == "face" ? 0.20f : 0f;   // (glasses hang on a little brass stand)
            if (prefab == null)
            {
                CasinoRoom.Ball(p, 0.16f, new Vec3(0, 0.17f, 0), it.Tint ?? new Rgba(0.8f, 0.8f, 0.8f));
                return;
            }
            var turn = new GameObject("model").transform;
            turn.SetParent(p, false);
            var m = Instantiate(prefab, turn, false);
            ArtLook.Restyle(m.transform);
            Bounds b = default;
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                if (b.size == Vector3.zero)
                    b = r.bounds;
                else
                    b.Encapsulate(r.bounds);
            float k = 0.46f / Mathf.Max(0.001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            m.transform.localScale *= k;
            m.transform.localPosition = (m.transform.position - new Vector3(b.center.x, b.min.y, b.center.z)) * k + Vector3.up * up;
            turn.localRotation = Quaternion.Euler(0f, 180f - (float)it.Yaw, 0f);   // (as worn: its front to the counter)
            if (up > 0f)
            {
                var s = new KitBuilder(p, default, default, "glasses stand");
                s.Turn(CasinoKit.Brass, new[] { new Vector2(0.075f, 0f), new Vector2(0.075f, 0.012f), new Vector2(0.03f, 0.026f), new Vector2(0.010f, 0.04f), new Vector2(0.010f, up + 0.02f), new Vector2(0, up + 0.025f) }, default, default, 24);
                s.Bar(CasinoKit.Brass, new[] { new Vec3(-0.06f, up + 0.01f, 0.10f), new Vec3(0, up + 0.02f, 0.11f), new Vec3(0.06f, up + 0.01f, 0.10f) }, 0.012f, 0.012f, false, 8);
                s.Bar(CasinoKit.Brass, new[] { new Vec3(0, up + 0.02f, 0f), new Vec3(0, up + 0.02f, 0.11f) }, 0.012f, 0.012f, false, 8);
                s.Done();
            }
            if (!(it.Tint is Rgba tc))
                return;
            // (under the cage's lamps a bright one's full colour burns out; the visor and the glasses, dark by themselves, need more)
            float dim = up > 0f ? 2.4f : tc.R + tc.G + tc.B < 1.2f ? 1.6f : 0.62f;
            bool gold = tc.R > 0.95f && tc.G > 0.7f && tc.B < 0.4f;
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = new Material(mats[i]) { color = new Color(tc.R * dim, tc.G * dim, tc.B * dim, 1f) };
                    if (mats[i].HasProperty("_Metallic"))
                        mats[i].SetFloat("_Metallic", gold ? 0.55f : 0.45f);   // (a thing that is all mirror is black in a dark room)
                    if (mats[i].HasProperty("_Smoothness"))
                        mats[i].SetFloat("_Smoothness", gold ? 0.82f : 0.75f);
                }
                foreach (var x in mats)
                    Mats.Glow(x, new Color(tc.R, tc.G, tc.B) * (up > 0f ? 0.50f : 0.015f));   // (the glasses are thin and dark: a little more)
                r.sharedMaterials = mats;
            }
        }

        void Update()
        {
            for (int i = 0; i < _turn.Count; i++)
                _turn[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.45f + i * 0.9f) * 38f, 0f);   // (to and fro: its face stays to the counter)
        }
    }
}
