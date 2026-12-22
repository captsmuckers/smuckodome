using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Gridlock's signs, from the sign kit: shop fronts let into the towers' ground floors (flush with the solid wall, so no
    /// kart drives into one), blades and a few tubes over them, a marquee at each of the hotel's doors, and wherever a bend points
    /// the driver at a building, something to look at on it: an old advert painted on the bricks, a billboard, one video wall.
    /// Visual only.</summary>
    public sealed partial class GridlockView
    {
        static Color Rgb(int c) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);

        static readonly SignKit.Shop[] CityShops =
        {
            new SignKit.Shop("sh_ramen", "NOODLE DEN", 'r', Rgb(0x9c1f28), Rgb(0xe0cfa8), "bowl", "bl_ramen", 0xffb060),
            new SignKit.Shop("sh_pawn", "HOCK IT", 'y', Rgb(0xa8701c), Rgb(0x2c2440), "dice", "bl_pawn", 0xffd080),
            new SignKit.Shop("sh_bottles", "THE DRIP", 'g', Rgb(0x1c4a32), Rgb(0xd0b070), "bottle", "bl_jazz", 0xffb45a),
            new SignKit.Shop("sh_barber", "SHORT BACK", 'r', Rgb(0x96222c), Rgb(0xd8d4cc), "skull", "bl_pins", 0xc8e0f4),
            new SignKit.Shop("sh_records", "B-SIDE", 'v', Rgb(0x44246e), Rgb(0xc08c30), "note", "bl_jazz", 0xa050d0),
            new SignKit.Shop("sh_laundry", "HUNG OUT", 'c', Rgb(0x28688c), Rgb(0xd4dcdc), "bubbles", "bl_eye", 0xb8e4f4),
            new SignKit.Shop("sh_mannequin", "SIN & SONS", 'p', Rgb(0x6a1840), Rgb(0xd090a8), "lips", "bl_eye", 0xff6aa8),
        };
        static readonly string[] SmallNames = { "KEYS", "HOT PIE", "LOANS", "BAIT", "WIGS", "CIGARS", "BAGELS", "FUSES" };

        /// <summary>Something on a wall the driver is pointed at: at At (its foot) facing N, W wide.</summary>
        readonly List<(Vec2 At, Vec2 N, double W, double Roof)> _ahead = new List<(Vec2, Vec2, double, double)>();

        static Vector3 Way(Vec2 v) => U(v) - U(Vec2.Zero);

        /// <summary>Before the towers are drawn: who has a real shop front, and which walls the bends look at.</summary>
        void SignPlan()
        {
            int k = 0;
            foreach (var t in _towers)
            {
                if (t.Row != 0 || t.Wide < 6.4 || t.Deep < 5.0)
                    continue;
                float most = t.Seg <= 8 || t.Seg >= 30 ? 0.85f : 0.4f;
                if (RockMesh.Hash(t.Seed, 1, 8901) < most)
                    t.Front = k++;
            }
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2 p = Wp[(i + 1) % n], d = Vec2.Normalize(p - Wp[i]);
                if (!Street(p))
                    continue;
                Tower? hit = null;
                double near = 48.0;
                Vec2 norm = d;
                foreach (var t in _towers)
                    if (RayBox(p, d, t.C, t.X, t.Z, t.Wide * 0.5, t.Deep * 0.5, near) is (double at, Vec2 nm))
                    {
                        near = at;
                        hit = t;
                        norm = nm;
                    }
                bool shut = false;
                foreach (var r in new[] { T.Rooms[0].Floor, SmuckoDome.Core.Kart.AlleyTrack.Site })
                    shut |= RayBox(p, d, r.GetCenter(), V(1, 0), V(0, 1), r.Size.X * 0.5, r.Size.Y * 0.5, near) != null;
                if (hit == null || shut || hit.Bare || Vec2.Dot(norm, d) > -0.55f)
                    continue;
                bool wide = Math.Abs(Vec2.Dot(norm, hit.Z)) > 0.5f;
                double face = wide ? hit.Wide : hit.Deep, half = wide ? hit.Deep * 0.5 : hit.Wide * 0.5;
                if (face < 5.5)
                    continue;
                var along = new Vec2(-norm.Y, norm.X);
                double w = Math.Min(face - 0.8, 11.0), room = Math.Max(0.0, (face - w) * 0.5 - 0.4);
                double x = Math.Clamp(Vec2.Dot(p + d * (float)near - hit.C, along), -room, room);
                hit.Bare = true;
                _ahead.Add((hit.C + norm * (float)half + along * (float)x, norm, w, hit.High));
            }
        }

        /// <summary>How far along d from p a box is entered, and the face's normal (null: not within `most`).</summary>
        static (double, Vec2)? RayBox(Vec2 p, Vec2 d, Vec2 c, Vec2 x, Vec2 z, double hx, double hz, double most)
        {
            double t0 = 0.0, t1 = most;
            Vec2 n = -d;
            foreach (var (a, h) in new[] { (x, hx), (z, hz) })
            {
                double o = Vec2.Dot(p - c, a), v = Vec2.Dot(d, a);
                if (Math.Abs(v) < 1e-6)
                {
                    if (Math.Abs(o) > h)
                        return null;
                    continue;
                }
                double u0 = (-h - o) / v, u1 = (h - o) / v;
                if (u0 > u1)
                    (u0, u1) = (u1, u0);
                if (u0 > t0)
                {
                    t0 = u0;
                    n = a * (v > 0.0 ? -1f : 1f);
                }
                t1 = Math.Min(t1, u1);
                if (t0 > t1)
                    return null;
            }
            return t0 > 0.0 ? (t0, n) : ((double, Vec2)?)null;
        }

        void Signs()
        {
            var kit = new SignKit(Root, 8902);
            int blades = 0;
            foreach (var t in _towers)
            {
                if (t.Row != 0)
                    continue;
                float H(int k) => RockMesh.Hash(t.Seed, k, 8903);
                var f = Way(t.Z);
                Vector3 On(double x, double z, double y) => U(t.C + t.X * (float)x + t.Z * (float)(t.Deep * 0.5 + z), y);
                if (t.Front < 0)
                {
                    if (H(1) < 0.3f && t.Wide > 6.0)
                        kit.Name(SmallNames[(int)(H(2) * SmallNames.Length * 0.999f)], "rycg"[(int)(H(3) * 3.99f)], On(0, 0.03, 4.08), f, 0.4f);
                    continue;
                }
                var shop = CityShops[t.Front * 3 % CityShops.Length];
                kit.ShopFront(shop, On(0, -SignKit.FrontD + 0.02, 0), f, (float)t.Wide);
                double s = EscapeAt(t) > 0.0 ? -1.0 : 1.0, bx = s * (t.Wide * 0.5 - 0.7);
                bool clear = t.Bare || t.Style > 1 || Math.Abs(bx - EscapeAt(t)) > 2.6;
                if (clear && H(4) < 0.6f && t.High > 14.0)
                    kit.Blade(shop.Blade, On(bx, 0.0, 5.7), f, 4.2f, "rycgvo"[blades++ % 6]);
                if (t.Style > 1 && !t.Bare && H(5) < 0.3f)
                    kit.Neon(shop.Neon, On(-s * t.Wide * 0.22, 0.0, 5.7), f, 2.4f);
            }

            // what the bends look at
            var walls = new[] { "pw_rat", "pw_fist", "pw_pigeon", "pw_mug" };
            var boards = new[] { "bb_gator", "bb_skull", "bb_noodle", "bb_dentist", "bb_tequila" };
            int wall = 0, board = 0;
            for (int i = 0; i < _ahead.Count; i++)
            {
                var (at, n, w, high) = _ahead[i];
                if (i == 0)
                {   // (the avenue's end)
                    float v = (float)Math.Min(w, 8.0);
                    kit.Video("vw_lips", U(at + n * 0.1f, 6.4), Way(n), v, v);
                }
                else if (i % 3 == 0)
                    kit.Billboard(boards[board++ % boards.Length], U(at + n * 0.3f, 6.4), Way(n), (float)Math.Min(w, 10.0), 0f);
                else
                {
                    double ww = Math.Min(w, 8.4), hh = Math.Min(ww * 4.0 / 3.0, high - 7.5);
                    ww = hh * 0.75;
                    SignKit.Board(Root, walls[wall++ % walls.Length], U(at + n * 0.05f, 5.6 + hh * 0.5), Way(n), (float)ww, (float)hh);
                    var side = new Vec2(-n.Y, n.X);
                    foreach (float x in new[] { -0.3f, 0.3f })
                    {   // (two lamps on arms over it)
                        var c = at + side * (float)(x * ww);
                        Bar(Batch(_iron, c), c + n * 0.7f - side * 0.04f, c + n * 0.7f + side * 0.04f, 1.4f, 5.7 + hh, 5.78 + hh);
                        Bar(Batch(_iron, c), c + n * 1.4f - side * 0.3f, c + n * 1.4f + side * 0.3f, 0.35f, 5.56 + hh, 5.8 + hh);
                        Bar(Batch(_lamp, c), c + n * 1.4f - side * 0.24f, c + n * 1.4f + side * 0.24f, 0.28f, 5.5 + hh, 5.56 + hh);
                    }
                    CityLight(at + n * 3.2f, 5.0 + hh * 0.75, Col(1.0, 0.86, 0.68), 12.0, 20.0);
                }
            }

            // the hotel's doors: bulbs along the canopy, a crown over it, its blade beside
            var mid = T.Rooms[0].Floor.GetCenter();
            foreach (var g in T.Openings)
            {
                var d = Vec2.Normalize(g.B - g.A);
                var o = new Vec2(-d.Y, d.X);
                var c = (g.A + g.B) * 0.5f;
                if (Vec2.Dot(o, c - mid) < 0f)
                    o = -o;
                kit.Marquee(U(c + o * 3.6f, DoorHigh - 1.72), Way(o), 13f, new Color(0.42f, 0.05f, 0.07f), "crown");
                kit.Rooftop("crown", U(c + o * 2.0f, DoorHigh - 0.6), Way(o), 3.4f);
                kit.Blade("bl_hotel", U(g.A - d * 1.6f + o * 0.55f, DoorHigh - 1.0), Way(o), 8f, 'y');
            }
            FlushBlocks("sign lamps");
        }
    }
}
