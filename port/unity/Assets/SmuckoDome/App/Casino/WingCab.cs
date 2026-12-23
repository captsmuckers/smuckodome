using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The Rec Room machines' cabinets (2026-12-23), built from the casino's kit (CasinoKit.cs) and kept apart from what plays in them
    /// (HiloLook, KenoLook, ClimbLook, CrossLook, BalloonLook): four from one joiner, each in one strong lacquer, with openings where the
    /// little stages need them. Looks only: the colliders are the tables'. Machine space (Godot: +X to the player, +Z their left).
    /// </summary>
    internal static class WingCab
    {
        static readonly Rgba Wine = new Rgba(0.22f, 0.018f, 0.026f), Dusk = new Rgba(0.13f, 0.028f, 0.13f), Night = new Rgba(0.035f, 0.15f, 0.13f);

        static Vec3 V(float x, float y, float z) => new Vec3(x, y, z);

        /// <summary>The two sides (one outline, brass round the front), the lower body with its panel and kick plate, and a head that leans out a
        /// little with room for the sign. xb..xf deep, `w` wide, `h` high, the head `head` high; the front between body and head is left open.</summary>
        static void Shell(KitBuilder b, Material body, float xb, float xf, float w, float h, float bodyY, float head, float lean = 0.05f, float back = 0f)
        {
            const float th = 0.05f;
            float y1 = h - head;
            var side = KitBuilder.Rounded(new[]
            {
                new Vector2(xb, 0f), new Vector2(xf, 0f), new Vector2(xf, bodyY), new Vector2(xf - back, bodyY + back * 0.9f), new Vector2(xf - back, y1 - 0.10f), new Vector2(xf + lean, y1 + 0.02f),
                new Vector2(xf + lean + 0.02f, h - 0.05f), new Vector2(xf - 0.03f, h), new Vector2(xb, h),
            }, 0.07f);
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (w * 0.5f - th * 0.5f);
                b.Board(body, side, th, V(0, 0, z));
                var edge = new List<Vec3>();
                foreach (var p in side)
                    if (p.x > xb + 0.1f)
                        edge.Add(V(p.x, Mathf.Max(p.y, 0.012f), z));
                b.Bar(CasinoKit.Brass, edge, 0.030f, 0.030f, false, 10);
            }
            float iw = w - th * 2f + 0.004f;
            b.Box(CasinoKit.Walnut, V(xf - xb - 0.03f, bodyY - 0.01f, iw), V((xb + xf) * 0.5f - 0.015f, (bodyY - 0.01f) * 0.5f, 0), 0.01f);
            b.Box(CasinoKit.OldBrass, V(0.012f, 0.14f, iw - 0.02f), V(xf - 0.010f, 0.09f, 0), 0.004f);
            // the head
            float hx = xf + lean;
            b.Box(CasinoKit.Walnut, V(hx - xb - 0.02f, head - 0.02f, iw), V((xb + hx) * 0.5f - 0.01f, h - head * 0.5f - 0.01f, 0), 0.012f);
            foreach (float y in new[] { y1 + 0.03f, h - 0.045f })
                b.Bar(CasinoKit.Brass, new[] { V(hx - 0.018f, y, -iw * 0.5f + 0.01f), V(hx - 0.018f, y, iw * 0.5f - 0.01f) }, 0.020f, 0.020f, false, 10);
            b.Box(CasinoKit.Lit(CasinoKit.Amber, 1.6f), V(0.012f, 0.012f, iw - 0.10f), V(hx - 0.06f, y1 - 0.004f, 0), 0.003f);
        }

        /// <summary>A line of bulbs over and under the sign.</summary>
        static void SignBulbs(KitBuilder b, float x, float y0, float y1, float w, int n)
        {
            var o = new List<Vec3>();
            for (int i = 0; i < n; i++)
                o.Add(V(x, y1, -w * 0.5f + w * i / (n - 1f)));
            for (int i = n - 1; i >= 0; i--)
                o.Add(V(x, y0, -w * 0.5f + w * i / (n - 1f)));
            b.Bulbs(o, Vec3.UnitX, 0.014f, CasinoKit.Amber);
        }

        /// <summary>The front round an opening (z0..z1, y0..y1) between fy0 and fy1, and a glass in a brass frame over it.</summary>
        static void Front(KitBuilder b, Material m, float x, float w, float fy0, float fy1, float z0, float z1, float y0, float y1, bool glass = true)
        {
            const float t = 0.05f;
            float hw = w * 0.5f - 0.05f;
            void B(float az, float bz, float ay, float by)
            {
                if (bz - az > 0.004f && by - ay > 0.004f)
                    b.Box(m, V(t, by - ay, bz - az), V(x - t * 0.5f, (ay + by) * 0.5f, (az + bz) * 0.5f), 0.004f);
            }
            B(-hw, z0, fy0, fy1);
            B(z1, hw, fy0, fy1);
            B(z0, z1, fy0, y0);
            B(z0, z1, y1, fy1);
            if (glass)
                b.Window(z1 - z0, y1 - y0, V(x + 0.004f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), CasinoKit.Glass, 0.026f);
        }

        // ------------------------------------------------------------------ the desk they all have

        public static void Desk(Transform m, Vec3 at, Vec3 n, Vec3 d, float w, float deep, Rgba tint)
        {
            var b = new KitBuilder(m, default, default, "wing desk");
            b.Desk(at, n, d, w, deep);
            b.Pedestal(V(0.34f, 0.74f, w - 0.10f), V(0.62f, 0, 0), CasinoKit.Lacquer(tint));
            b.Box(CasinoKit.Walnut, V(0.12f, 0.20f, w - 0.12f), V(0.49f, 0.82f, 0), 0.01f);
            b.Done();
        }

        /// <summary>Which lacquer a machine wears (its old tint, grown up).</summary>
        public static Rgba Coat(string id) => id switch { "hilo" => Wine, "keno" => CasinoKit.Midnight, "climb" => Night, _ => Dusk };

        static Material? _matt;
        /// <summary>A screen that mirrors nothing: what's on it has to be read, and the room's lamps stand right in front of it.</summary>
        static Material Matt => _matt != null ? _matt : _matt = SmuckoDome.Game.World.Mats.Unlit(new Color(0.005f, 0.006f, 0.008f), "wing screen");

        /// <summary>A dark screen on a face: c its middle, wd x ht.</summary>
        public static void Screen(Transform m, Vec3 c, float wd, float ht)
        {
            var b = new KitBuilder(m, default, default, "wing screen");
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), V(0.05f, ht + 0.04f, wd + 0.04f), c + V(-0.022f, 0, 0), 0.006f);
            b.Window(wd + 0.02f, ht + 0.02f, c + V(0.004f, 0, 0), Matt, 0.020f);
            b.Done();
        }

        // ------------------------------------------------------------------ the four

        public static void Hilo(Transform m)
        {
            var body = CasinoKit.Lacquer(Coat("hilo"));
            var b = new KitBuilder(m, default, default, "hilo cabinet");
            float w = HiloLook.StageW * 0.5f;
            Shell(b, body, -0.4f, 0.4f, 1.5f, 2.88f, 1.02f, 0.48f);
            Front(b, body, 0.4f, 1.5f, 1.0f, 2.40f, -w, w, HiloLook.StageY0, HiloLook.StageY1);
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), V(0.02f, 1.45f, 1.42f), V(-0.37f, 1.7f, 0), 0.002f);
            b.Box(CasinoKit.Walnut, V(0.70f, 0.03f, 1.40f), V(-0.02f, 2.40f, 0), 0.002f);
            SignBulbs(b, 0.452f, 2.455f, 2.822f, 1.28f, 13);
            b.Done();
        }

        public static void Keno(Transform m)
        {
            var body = CasinoKit.Lacquer(Coat("keno"));
            var b = new KitBuilder(m, default, default, "keno cabinet");
            // (Unity's +z is Godot's -z: the cage is on the player's right)
            float z = -KenoLook.Cage.z, y = KenoLook.Cage.y, r = 0.275f;
            // the body steps back over the number board
            Shell(b, body, -0.405f, 0.045f, 1.7f, 3.26f, 1.05f, 0.50f, 0.10f);
            b.Box(CasinoKit.Walnut, V(0.42f, 1.02f, 1.56f), V(0.20f, 0.51f, 0), 0.012f);
            Front(b, body, 0.045f, 1.7f, 1.03f, 2.77f, z - r, z + r, y - r, y + r, false);
            foreach (var (a, c) in new[] { (V(0.05f, y - r, z - r), V(0.05f, y - r, z + r)), (V(0.05f, y - r, z + r), V(0.05f, y + r, z + r)), (V(0.05f, y + r, z + r), V(0.05f, y + r, z - r)), (V(0.05f, y + r, z - r), V(0.05f, y - r, z - r)) })
                b.Bar(CasinoKit.Brass, new[] { a, c }, 0.026f, 0.026f, false, 10);
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), V(0.02f, 0.70f, 0.70f), V(-0.31f, y, z), 0.002f);
            // the number board: a leather desk under the forty buttons, and its wedge
            b.Desk(KenoTable.Board, KenoTable.BoardN(), KenoTable.BoardD(), 0.96f, 0.62f);
            b.Box(CasinoKit.Walnut, V(0.54f, 0.26f, 0.90f), KenoTable.Board - KenoTable.BoardN() * 0.175f, 0.012f, V(0, 0, -(float)KenoTable.BoardTilt));
            SignBulbs(b, 0.147f, 2.80f, 3.21f, 1.46f, 14);
            b.Done();
        }

        public static void Climb(Transform m)
        {
            var body = CasinoKit.Lacquer(Coat("climb"));
            var b = new KitBuilder(m, default, default, "climb cabinet");
            float top = ClimbTable.RowY0 - ClimbTable.RowDy - 0.105f;
            b.Box(CasinoKit.OldBrass, V(0.63f, 0.07f, 2.16f), V(0, 0.035f, 0), 0.008f);
            b.Box(CasinoKit.Walnut, V(0.62f, top - 0.05f, 2.14f), V(0, top * 0.5f + 0.02f, 0), 0.014f);
            foreach (float s in new[] { -1f, 1f })
                b.Panel(body, 0.24f, top - 0.24f, V(0.312f, top * 0.5f + 0.04f, s * 0.92f), V(0, 90, 0));
            b.Bar(CasinoKit.Brass, new[] { V(0.305f, top - 0.004f, -1.06f), V(0.305f, top - 0.004f, 1.06f) }, 0.022f, 0.022f, false, 10);
            // the tall case: back, sides with a brass edge, a cornice
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), V(0.05f, 5.6f - top, 2.16f), V(-0.355f, (5.6f + top) * 0.5f, 0), 0.004f);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(body, V(0.38f, 5.55f - top, 0.055f), V(-0.17f, (5.55f + top) * 0.5f, s * 1.06f), 0.012f);
                b.Bar(CasinoKit.Brass, new[] { V(0.022f, top, s * 1.06f), V(0.022f, 5.55f, s * 1.06f) }, 0.030f, 0.030f, false, 10);
            }
            b.Box(CasinoKit.Walnut, V(0.44f, 0.09f, 2.28f), V(-0.15f, 5.575f, 0), 0.016f);
            b.Bar(CasinoKit.Brass, new[] { V(0.072f, 5.55f, -1.13f), V(0.072f, 5.55f, 1.13f) }, 0.020f, 0.020f, false, 10);
            // the screen stands on two brass legs in front of the wall, clear of the iron
            foreach (float s in new[] { -1f, 1f })
                b.Rod(CasinoKit.Brass, 0.012f, 0.30f, V(0.245f, top + 0.13f, 0.845f + s * 0.13f));
            // the board the four step buttons sit on
            b.Box(CasinoKit.Walnut, V(0.09f, 0.27f, 1.08f), V(0.352f, 1.17f, 0), 0.012f);
            b.Box(CasinoKit.Brass, V(0.004f, 0.245f, 1.055f), V(0.397f, 1.17f, 0), 0.002f);
            b.Box(CasinoKit.Leather(CasinoKit.Ink), V(0.006f, 0.232f, 1.042f), V(0.398f, 1.17f, 0), 0.002f);
            b.Done();
        }

        public static void Cross(Transform m)
        {
            var body = CasinoKit.Lacquer(Coat("cross"));
            var b = new KitBuilder(m, default, default, "cross cabinet");
            Shell(b, body, -0.65f, -0.30f, 1.9f, 2.70f, 0.98f, 0.54f, 0.06f);
            b.Box(body, V(0.05f, 0.42f, 1.80f), V(-0.375f, 1.965f, 0), 0.004f);
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), V(0.02f, 0.80f, 1.80f), V(-0.615f, 1.38f, 0), 0.002f);
            // the lower body under the street, its panel towards the player
            b.Box(CasinoKit.Walnut, V(0.62f, 0.96f, 1.80f), V(0.0f, 0.50f, 0), 0.014f);
            b.Board(CasinoKit.Walnut, new[] { new Vector2(-0.33f, 0.96f), new Vector2(0.22f, 0.96f), new Vector2(-0.33f, 1.38f) }, 1.66f, default);
            // the tray the street lies in, wooden cheeks and a brass line along them
            var rot = V(0, 0, -(float)CrossTable.StreetTilt);
            b.Box(body, V(0.93f, 0.14f, 1.72f), CrossTable.OnStreet(0, 0, -0.084), 0.012f, rot);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(CasinoKit.Walnut, V(0.95f, 0.17f, 0.055f), CrossTable.OnStreet(s * 0.835, 0, -0.03), 0.012f, rot);
                b.Bar(CasinoKit.Brass, new[] { CrossTable.OnStreet(s * 0.835, -0.46, 0.057), CrossTable.OnStreet(s * 0.835, 0.46, 0.057) }, 0.014f, 0.014f, false, 10);
            }
            SignBulbs(b, -0.236f, 2.215f, 2.635f, 1.66f, 16);
            b.Done();
        }

        // ------------------------------------------------------------------ BLOWOUT

        /// <summary>A station's console: the same desk, steeper, on a slim body in the station's colour.</summary>
        public static void Station(Transform root, Rgba col)
        {
            var b = new KitBuilder(root, default, default, "balloon station");
            var n = BalloonTable.SdN();
            b.Desk(BalloonTable.Sd, n, BalloonTable.SdD(), 1.0f, BalloonTable.SdDepth);
            b.Box(CasinoKit.Walnut, V(0.42f, 0.17f, 0.90f), BalloonTable.Sd - n * 0.13f, 0.014f, V(0, 0, -(float)BalloonTable.STilt));
            b.Pedestal(V(0.30f, 0.95f, 0.90f), V(0.595f, 0, 0), CasinoKit.Lacquer(new Rgba(col.R * 0.42f, col.G * 0.42f, col.B * 0.42f)));
            b.Done();
        }

        /// <summary>The scoreboard over the balloon, facing the room (-Z), and the bulbs that run round it.</summary>
        public static void Scoreboard(Transform root, Vec3 at, float w, float h)
        {
            var b = new KitBuilder(root, at, V(0, 90, 0), "balloon scoreboard");
            b.Box(CasinoKit.Walnut, V(0.10f, h + 0.26f, w + 0.26f), V(-0.02f, 0, 0), 0.020f);
            b.Window(w, h, V(0.036f, 0, 0), CasinoKit.BlackGlass, 0.030f);
            var o = new List<Vec3>();
            int nx = 22, ny = 6;
            float hw = w * 0.5f + 0.075f, hh = h * 0.5f + 0.075f;
            for (int i = 0; i < nx; i++) o.Add(V(0.034f, hh, -hw + 2f * hw * i / nx));
            for (int i = 0; i < ny; i++) o.Add(V(0.034f, hh - 2f * hh * i / ny, hw));
            for (int i = 0; i < nx; i++) o.Add(V(0.034f, -hh, hw - 2f * hw * i / nx));
            for (int i = 0; i < ny; i++) o.Add(V(0.034f, -hh + 2f * hh * i / ny, -hw));
            b.Bulbs(o, Vec3.UnitX, 0.024f, CasinoKit.Amber);
            b.Done();
        }

        /// <summary>The pump's base: a stepped walnut and brass foot on the floor.</summary>
        public static void PumpBase(Transform root, Vec3 floor)
        {
            var b = new KitBuilder(root, floor, default, "balloon base");
            b.Turn(CasinoKit.OldBrass, new[] { new Vector2(0, 0), new Vector2(0.545f, 0), new Vector2(0.55f, 0.022f), new Vector2(0.53f, 0.034f), new Vector2(0, 0.034f) }, default, default, 56);
            b.Turn(CasinoKit.Mahogany, new[] { new Vector2(0.52f, 0.034f), new Vector2(0.525f, 0.060f), new Vector2(0.50f, 0.078f), new Vector2(0.485f, 0.092f), new Vector2(0, 0.092f) }, default, default, 56);
            b.Done();
        }
    }
}
