using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What THE CASHIER looks like (2026-12-23): a bank teller's window in walnut and brass. Behind the grille a lit little office: the
    /// safe with its door ajar, notes on the counter, a green desk lamp, a counting machine; under the grille an arch to pass the
    /// chips through. Looks only; the counter's buttons lie where <see cref="CashierTable"/> has them.
    /// </summary>
    public static class CashierLook
    {
        public static void Make(Transform root, Vec3 c, Vec3 panel, Vec3 n, Vec3 d)
        {
            if (!Bld.Draws)
                return;
            const float w = 1.9f, top = 2.70f, sill = 1.10f, zf = 0.46f, open = 1.42f;
            var b = new KitBuilder(root, c, default, "teller booth");
            // the counter: panelled, a thick walnut top, brass foot
            b.At(default, new Vec3(0, -90, 0));
            b.Pedestal(new Vec3(0.98f, sill - 0.05f, w), default, CasinoKit.Lacquer(CasinoKit.BottleGreen));
            b.At();
            b.Box(CasinoKit.Mahogany, new Vec3(w + 0.12f, 0.06f, 1.10f), new Vec3(0, sill - 0.03f, 0.03f), 0.022f);
            b.Bar(CasinoKit.Brass, new[] { new Vec3(-w * 0.5f - 0.05f, sill - 0.03f, 0.585f), new Vec3(w * 0.5f + 0.05f, sill - 0.03f, 0.585f) }, 0.016f, 0.028f, false, 8);
            // the button desk and its foot
            b.Done();
            var k = new KitBuilder(root, default, default, "teller desk");
            k.Desk(panel, n, d, CashierTable.PanelW, CashierTable.PanelD);
            k.At(new Vec3(panel.X, L.C.Y, panel.Z - 0.02f), new Vec3(0, -90, 0));
            k.Pedestal(new Vec3(0.30f, 0.90f, CashierTable.PanelW - 0.08f), default, CasinoKit.Lacquer(CasinoKit.BottleGreen));
            k.Done();

            var h = new KitBuilder(root, c, default, "teller window");
            // pilasters, the sides and the back of the office, the entablature
            foreach (float s in new[] { -1f, 1f })
            {
                h.Box(CasinoKit.Walnut, new Vec3(0.17f, top - sill, 0.15f), new Vec3(s * (w * 0.5f - 0.085f), (top + sill) * 0.5f, zf - 0.04f), 0.014f);
                h.Panel(CasinoKit.Lacquer(CasinoKit.BottleGreen), 0.115f, 1.12f, new Vec3(s * (w * 0.5f - 0.085f), 1.72f, zf + 0.036f));
                h.Box(CasinoKit.Walnut, new Vec3(0.05f, top - sill, 0.88f), new Vec3(s * (w * 0.5f - 0.030f), (top + sill) * 0.5f, -0.05f), 0.006f);
                h.Box(CasinoKit.Brass, new Vec3(0.19f, 0.035f, 0.17f), new Vec3(s * (w * 0.5f - 0.085f), sill + 0.02f, zf - 0.04f), 0.008f);
                h.Box(CasinoKit.Brass, new Vec3(0.19f, 0.035f, 0.17f), new Vec3(s * (w * 0.5f - 0.085f), 2.33f, zf - 0.04f), 0.008f);
            }
            h.Box(CasinoKit.Leather(new Rgba(0.10f, 0.16f, 0.11f)), new Vec3(w - 0.08f, top - sill, 0.04f), new Vec3(0, (top + sill) * 0.5f, -0.47f), 0.004f);
            h.Box(CasinoKit.Walnut, new Vec3(w, 0.05f, 0.94f), new Vec3(0, top - 0.03f, -0.02f), 0.006f);
            h.Box(CasinoKit.Walnut, new Vec3(w + 0.04f, 0.36f, 0.16f), new Vec3(0, 2.53f, zf - 0.03f), 0.018f);
            h.Box(CasinoKit.Walnut, new Vec3(w + 0.16f, 0.07f, 0.26f), new Vec3(0, top + 0.02f, zf - 0.03f), 0.022f);
            foreach (float y in new[] { 2.37f, top - 0.025f })
                h.Bar(CasinoKit.Brass, new[] { new Vec3(-w * 0.5f, y, zf + 0.055f), new Vec3(w * 0.5f, y, zf + 0.055f) }, 0.018f, 0.018f, false, 8);
            h.Panel(CasinoKit.Lacquer(CasinoKit.BottleGreen), w - 0.30f, 0.20f, new Vec3(0, 2.52f, zf + 0.046f));
            h.Box(CasinoKit.Lit(new Rgba(1f, 0.74f, 0.42f), 2.2f), new Vec3(w - 0.4f, 0.014f, 0.03f), new Vec3(0, 2.335f, zf - 0.13f), 0.003f);
            // the grille: bars from the beam down to an arch over the pass-through
            const float half = 0.775f, archW = 0.34f;
            float Foot(float x) => Mathf.Abs(x) >= archW ? sill : open - 0.02f + 0.16f * Mathf.Sqrt(1f - x * x / (archW * archW)) - 0.02f;
            for (int i = 0; i <= 14; i++)
            {
                float x = -half + i * half * 2f / 14f, y0 = Foot(x);
                h.Rod(CasinoKit.Brass, 0.0095f, 2.36f - y0, new Vec3(x, (2.36f + y0) * 0.5f, zf), default, 0.002f, 10);
                if (i % 2 == 0)
                    h.Ball(CasinoKit.Brass, 0.018f, new Vec3(x, 1.90f, zf), 1.3f, 12);
            }
            foreach (float y in new[] { 1.72f, 2.08f })
                h.Bar(CasinoKit.Brass, new[] { new Vec3(-half - 0.02f, y, zf), new Vec3(half + 0.02f, y, zf) }, 0.018f, 0.026f, false, 8);
            var arch = new List<Vec3> { new Vec3(-archW, sill, zf) };
            for (int i = 0; i <= 16; i++)
            {
                float a = Mathf.PI * i / 16f;
                arch.Add(new Vec3(-Mathf.Cos(a) * archW, open - 0.04f + Mathf.Sin(a) * 0.16f, zf));
            }
            arch.Add(new Vec3(archW, sill, zf));
            h.Bar(CasinoKit.Brass, arch, 0.032f, 0.032f, false, 10);
            // the tray in the counter
            h.Box(CasinoKit.Brass, new Vec3(0.56f, 0.014f, 0.24f), new Vec3(0, sill + 0.006f, zf - 0.02f), 0.006f);
            h.Box(CasinoKit.Felt(CasinoKit.FeltGreen), new Vec3(0.50f, 0.012f, 0.18f), new Vec3(0, sill + 0.010f, zf - 0.02f), 0.003f);
            // the desk lamp: a brass stem, a green glass shade, the light under it
            var lamp = new Vec3(-0.56f, sill, 0.05f);
            h.Turn(CasinoKit.Brass, new[] { new Vector2(0.085f, 0f), new Vector2(0.085f, 0.012f), new Vector2(0.05f, 0.028f), new Vector2(0.012f, 0.04f), new Vector2(0.010f, 0.33f), new Vector2(0, 0.335f) }, lamp, default, 24);
            h.Bar(CasinoKit.Lit(new Rgba(0.04f, 0.55f, 0.22f), 0.9f), new[] { lamp + new Vec3(-0.15f, 0.34f, 0.03f), lamp + new Vec3(0.15f, 0.34f, 0.03f) }, 0.11f, 0.075f, false, 16);
            h.Bar(CasinoKit.Lit(new Rgba(1f, 0.82f, 0.55f), 2.4f), new[] { lamp + new Vec3(-0.12f, 0.302f, 0.03f), lamp + new Vec3(0.12f, 0.302f, 0.03f) }, 0.05f, 0.012f, false, 8);
            h.Done();
            Office(root, c, sill);
            CasinoRoom.PointLight(root, c + new Vec3(0.10f, 2.18f, 0.22f), new Rgba(1f, 0.80f, 0.54f), 2.4f, 1.9f);
            CasinoRoom.PointLight(root, c + new Vec3(0, 2.45f, 1.15f), new Rgba(1f, 0.82f, 0.58f), 1.6f, 2.2f);
        }

        static void Office(Transform root, Vec3 c, float y)
        {
            // the safe: the pack's, or one made here
            if (Bld.Model(root, "casino/safe", c + new Vec3(0.20f, y, -0.20f), new Vec3(0.66f, 0.72f, 0.44f), 180) == null)
            {
                var b = new KitBuilder(root, c + new Vec3(0.20f, y, -0.22f), default, "safe");
                b.Box(CasinoKit.Lacquer(new Rgba(0.10f, 0.11f, 0.12f)), new Vec3(0.60f, 0.66f, 0.38f), new Vec3(0, 0.33f, 0), 0.03f);
                b.Box(CasinoKit.Steel, new Vec3(0.50f, 0.56f, 0.03f), new Vec3(0, 0.33f, 0.19f), 0.012f);
                b.Rod(CasinoKit.Brass, 0.075f, 0.03f, new Vec3(-0.06f, 0.36f, 0.215f), new Vec3(90, 0, 0), 0.006f, 28);
                for (int i = 0; i < 3; i++)
                    b.Rod(CasinoKit.Brass, 0.009f, 0.26f, new Vec3(0.13f, 0.30f, 0.225f), new Vec3(0, 0, i * 60f), 0.003f, 8);
                b.Done();
            }
            Bld.Model(root, "casino/cash_counter", c + new Vec3(0.60f, y, 0.16f), new Vec3(0.26f, 0.26f, 0.26f));
            foreach (var (x, z, yaw) in new[] { (-0.30f, -0.12f, 8f), (-0.16f, 0.10f, -14f), (-0.40f, 0.20f, 22f) })
                Bld.Model(root, "casino/cash_bundle", c + new Vec3(x, y, z), new Vec3(0.17f, 0.10f, 0.17f), yaw);
            Bld.Model(root, "casino/cash_stack", c + new Vec3(-0.62f, y, -0.26f), new Vec3(0.30f, 0.30f, 0.26f), 0);
            var k = new KitBuilder(root, c, default, "teller chips");
            for (int i = 0; i < 4; i++)
                CageLook.Chips(k, new Vec3(0.12f + i * 0.092f, y, 0.20f), 6 + i * 3 % 7, i, 0.042f);
            k.Done();
        }
    }
}
