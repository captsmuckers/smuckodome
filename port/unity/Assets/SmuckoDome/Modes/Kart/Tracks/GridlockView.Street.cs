using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What hangs off Gridlock's fronts and lies in its streets: awnings, wall lamps, fire escapes, air conditioners, bins and
    /// boxes against the walls (within a metre of them: karts have the rest), traffic lights on wires, washing, puddles. Visual
    /// only, one mesh to a material and block.</summary>
    public sealed partial class GridlockView
    {
        Material[] _cloth = null!;
        Material _puddle = null!, _signal = null!, _red = null!, _amber = null!, _green = null!, _bag = null!, _metal = null!, _awn = null!;

        void StreetDress()
        {
            _cloth = new[] { Paint("city_cloth_r", new Color(0.72f, 0.13f, 0.1f)), Paint("city_cloth_g", new Color(0.1f, 0.38f, 0.25f)), Paint("city_cloth_b", new Color(0.14f, 0.24f, 0.5f)),
                Paint("city_cloth_y", new Color(0.88f, 0.58f, 0.14f)), Paint("city_cloth_w", new Color(0.85f, 0.8f, 0.7f)) };
            _awn = _cloth[4];
            _puddle = Paint("city_puddle", new Color(0.055f, 0.05f, 0.05f), 0.7f);
            _signal = Paint("city_signal", new Color(0.8f, 0.55f, 0.08f), 0.4f);
            _red = Mats.Glowing(new Color(0.8f, 0.1f, 0.05f), new Color(3f, 0.3f, 0.15f), "city_red");
            _amber = Paint("city_amber_off", new Color(0.3f, 0.2f, 0.05f));
            _green = Paint("city_green_off", new Color(0.05f, 0.25f, 0.12f));
            _bag = Paint("city_bag", new Color(0.06f, 0.06f, 0.08f), 0.7f);
            _metal = Paint("city_metal", new Color(0.5f, 0.52f, 0.54f), 0.45f, 0.4f);
            int lamp = 0;
            foreach (var t in _towers)
                if (t.Row == 0)
                    FrontOf(t, ref lamp);
            foreach (var (seg, at) in new[] { (1, 0.95), (5, 0.05), (7, 0.02), (7, 0.98), (28, 0.05), (32, 0.02) })
                Signals(seg, at);
            for (int k = 0; k < 9; k++)
                Washing(new[] { 27, 27, 28, 29, 30, 31, 31, 26, 30 }[k], new[] { 0.2, 0.75, 0.5, 0.6, 0.3, 0.2, 0.8, 0.5, 0.85 }[k], 8.5 + 2.2 * RockMesh.Hash(k, 1, 8301), k);
            Puddles();
            FlushBlocks("street things");
        }

        /// <summary>A box on a front: x along it from its middle, z out from it, y up; half sizes hx and hz.</summary>
        void On_(Tower t, Material m, double x, double z, double y0, double y1, double hx, double hz)
        {
            var c = t.C + t.X * (float)x + t.Z * (float)(t.Deep * 0.5 + z);
            Bar(Batch(m, t.C), c - t.X * (float)hx, c + t.X * (float)hx, (float)(hz * 2.0), y0, y1);
        }

        /// <summary>Where along its front a tower's fire escape hangs.</summary>
        static double EscapeAt(Tower t) => (RockMesh.Hash(t.Seed, 3, 8302) - 0.5) * (t.Wide - 6.0);

        void FrontOf(Tower t, ref int lamp)
        {
            float H(int k) => RockMesh.Hash(t.Seed, k, 8302);
            double hw = t.Wide * 0.5;
            // awnings, striped: a slope and a hem
            int n = Math.Max(1, (int)(t.Wide / 5.0));
            for (int k = 0; k < n && t.Front < 0; k++)
            {
                if (H(20 + k) < 0.4f)
                    continue;
                double c = -hw + t.Wide * (k + 0.5) / n, w = Math.Min(2.0, t.Wide / n * 0.42);
                var cloth = _cloth[(int)(H(30 + k) * 3.99f)];
                for (int q = 0; q < 6; q++)
                {
                    double x0 = c - w + 2 * w * q / 6, x1 = x0 + w / 3;
                    var m = Batch(q % 2 == 0 ? cloth : _awn, t.C);
                    Vector3 P(double x, double z, double y) => U(t.C + t.X * (float)x + t.Z * (float)(t.Deep * 0.5 + z), y);
                    foreach (var f in new[] { Vector3.up, Vector3.down })
                        m.Quad(P(x0, 0.02, 3.75), P(x1, 0.02, 3.75), P(x1, 1.35, 3.05), P(x0, 1.35, 3.05), f);
                    foreach (var f in new[] { U(t.Z) - U(Vec2.Zero), U(-t.Z) - U(Vec2.Zero) })
                        m.Quad(P(x0, 1.35, 3.05), P(x1, 1.35, 3.05), P(x1, 1.35, 2.75), P(x0, 1.35, 2.75), f);
                }
            }
            // a lamp on an arm; every other one is a real light
            On_(t, _iron, 0.0, 0.75, 5.35, 5.45, 0.05, 0.75);
            On_(t, _iron, 0.0, 1.5, 5.12, 5.4, 0.28, 0.28);
            On_(t, _lamp, 0.0, 1.5, 4.95, 5.12, 0.22, 0.22);
            if (Vec2.Distance(t.C, V(20, 0)) < 200f && lamp++ % 3 == 0)
                CityLight(t.C + t.Z * (float)(t.Deep * 0.5 + 2.2), 4.7, Col(1.0, 0.72, 0.42), 17.0, 46.0);
            // a fire escape up the old ones
            if (t.Style <= 1 && t.Wide > 7.0 && !t.Bare)
            {
                int floors = Math.Min(9, (int)((t.High - ShopH) / Storey) - 1);
                double x = EscapeAt(t);
                for (int f = 1; f <= floors; f++)
                {
                    double y = ShopH + f * Storey - 0.1;
                    On_(t, _iron, x, 0.6, y, y + 0.08, 2.2, 0.55);
                    foreach (double r in new[] { 0.55, 1.05 })
                        On_(t, _iron, x, 1.13, y + r - 0.03, y + r + 0.03, 2.2, 0.03);
                    foreach (double e in new[] { -2.2, -1.1, 0.0, 1.1, 2.2 })
                        On_(t, _iron, x + e, 1.13, y, y + 1.05, 0.03, 0.03);
                    if (f == floors)
                        continue;
                    float way = f % 2 == 0 ? 1f : -1f;
                    var m = Batch(_iron, t.C);
                    for (int s = 0; s < 9; s++)
                        On_(t, _iron, x + way * (-1.6 + 0.4 * s), 0.75, y + 0.2 + s * 0.37, y + 0.26 + s * 0.37, 0.2, 0.3);
                }
            }
            // air conditioners under some windows
            if (t.Style != 3 && !t.Bare)
                for (int k = 0; k < 6; k++)
                {
                    int bays = Math.Max(1, (int)Math.Round(t.Wide / Bay)), b = (int)(H(40 + k) * (bays - 0.01f)), f = 1 + (int)(H(50 + k) * 5.99f);
                    double y = ShopH + f * Storey + Storey * 0.24;
                    if (y < t.High * 0.5)
                        On_(t, _metal, -hw + t.Wide * (b + 0.5) / bays, 0.3, y, y + 0.6, 0.48, 0.32);
                }
            // against the wall: bags, crates, boxes
            for (int k = 0; k < 4; k++)
            {
                double x = (H(60 + k) - 0.5) * (t.Wide - 1.6);
                var c = t.C + t.X * (float)x + t.Z * (float)(t.Deep * 0.5 + 0.5);
                float kind = H(70 + k);
                if (t.Front >= 0 && kind < 0.5f)
                    continue;   // (not in front of a lit window)
                if (kind < 0.3f)
                    for (int q = 0; q < 3; q++)
                        Batch(_bag, t.C).Blob(U(c + t.X * (0.55f * (q - 1)), 0.32 + (q == 1 ? 0.25 : 0.0)), 0.42f);
                else if (kind < 0.5f)
                    On_(t, _timber, x, 0.5, 0.0, 0.6 + 0.6 * H(80 + k), 0.45, 0.4);
                else if (kind < 0.68f)
                {
                    On_(t, _cloth[(int)(H(90 + k) * 3.99f)], x, 0.4, 0.25, 1.15, 0.3, 0.28);
                    On_(t, _iron, x, 0.4, 0.0, 0.25, 0.08, 0.08);
                }
            }
        }

        /// <summary>A wire over the road with traffic lights on it, all red: it's that time of day.</summary>
        void Signals(int seg, double at)
        {
            Vec2 a = Wp[seg], b = Wp[(seg + 1) % Wp.Count];
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X);
            var c = Vec2.Lerp(a, b, (float)at);
            Bar(Batch(_iron, c), c - r * 8.6f, c + r * 8.6f, 0.05f, 8.55, 8.6);
            foreach (float lat in new[] { -2.4f, 2.4f })
            {
                var p = c + r * lat;
                Bar(Batch(_iron, c), p - r * 0.03f, p + r * 0.03f, 0.06f, 8.0, 8.6);
                Bar(Batch(_signal, c), p - r * 0.24f, p + r * 0.24f, 0.42f, 6.75, 8.05);
                for (int k = 0; k < 3; k++)
                    foreach (float f in new[] { -1f, 1f })
                    {
                        var q = p + d * f * 0.24f;
                        Bar(Batch(k == 0 ? _red : k == 1 ? _amber : _green, c), q - r * 0.13f, q + r * 0.13f, 0.06f, 7.66 - 0.4 * k, 7.92 - 0.4 * k);
                    }
            }
        }

        /// <summary>A line of washing from front to front.</summary>
        void Washing(int seg, double at, double y, int seed)
        {
            Vec2 a = Wp[seg], b = Wp[(seg + 1) % Wp.Count];
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X);
            var c = Vec2.Lerp(a, b, (float)at);
            double Sag(double x) => y - 0.7 * (1.0 - x * x / 70.0);
            for (int k = 0; k < 12; k++)
            {
                double x0 = -8.4 + 1.4 * k, x1 = x0 + 1.4;
                Batch(_iron, c).Quad(U(c + r * (float)x0, Sag(x0)), U(c + r * (float)x1, Sag(x1)), U(c + r * (float)x1, Sag(x1) + 0.05), U(c + r * (float)x0, Sag(x0) + 0.05), U(d) - U(Vec2.Zero));
                Batch(_iron, c).Quad(U(c + r * (float)x0, Sag(x0)), U(c + r * (float)x1, Sag(x1)), U(c + r * (float)x1, Sag(x1) + 0.05), U(c + r * (float)x0, Sag(x0) + 0.05), U(-d) - U(Vec2.Zero));
                float h = RockMesh.Hash(k, seed, 8310);
                if (h < 0.25f)
                    continue;
                // a shirt (a body and two sleeves) or a sheet
                var m = Batch(_cloth[(int)(RockMesh.Hash(k, seed, 8311) * 4.99f)], c);
                double mid = x0 + 0.7, top = Sag(mid), w = h < 0.6f ? 0.32 : 0.55, drop = h < 0.6f ? 0.95 : 1.3;
                foreach (var f in new[] { U(d) - U(Vec2.Zero), U(-d) - U(Vec2.Zero) })
                {
                    m.Quad(U(c + r * (float)(mid - w), top), U(c + r * (float)(mid + w), top), U(c + r * (float)(mid + w), top - drop), U(c + r * (float)(mid - w), top - drop), f);
                    if (h < 0.6f)
                        m.Quad(U(c + r * (float)(mid - 0.6), top - 0.35), U(c + r * (float)(mid + 0.6), top - 0.35), U(c + r * (float)(mid + 0.32), top), U(c + r * (float)(mid - 0.32), top), f);
                }
            }
        }

        /// <summary>Puddles in the gutters and dips of the road: they carry the sky and the windows.</summary>
        void Puddles()
        {
            int k = 0;
            for (double s = 6.0; s < T.LapLen; s += 9.0, k++)
            {
                var p = T.AtLap(s);
                if (!Street(p) || RockMesh.Hash(k, 1, 8320) < 0.3f)
                    continue;
                var d = DirAtLap(s);
                var c = p + new Vec2(-d.Y, d.X) * ((RockMesh.Hash(k, 2, 8320) - 0.5f) * 8.4f);
                float r = 0.4f + 0.6f * RockMesh.Hash(k, 3, 8320);
                if (!Street(c + d * r * 2f) || !Street(c - d * r * 2f))
                    continue;
                var m = Batch(_puddle, c);
                Vector3 P(int q)
                {
                    float a = q % 14 * Mathf.PI * 2f / 14f, l = r * (0.85f + 0.2f * RockMesh.Hash(q % 14, k, 8321));
                    return U(c + d * (Mathf.Cos(a) * l * 1.7f) + new Vec2(-d.Y, d.X) * (Mathf.Sin(a) * l), 0.068);
                }
                for (int q = 0; q < 14; q++)
                    m.Tri(U(c, 0.068), P(q), P(q + 1), Vector3.up);
            }
        }

        // ------------------------------------------------------------------ the hotel, from outside

        /// <summary>The grand hotel: pale stone over the lobby's walls, gold bands, a red canopy over each door, its tower on top.</summary>
        void HotelLook()
        {
            var room = T.Rooms[0];
            var mid = room.Floor.GetCenter();
            var stone = _wall[2];
            foreach (var (a, b, _) in T.Walls())
            {
                var d = Vec2.Normalize(b - a);
                var o = new Vec2(-d.Y, d.X);
                if (Vec2.Dot(o, (a + b) * 0.5f - mid) < 0f)
                    o = -o;
                HotelFace(a, b, o, 0.0, room.High, stone);
            }
            foreach (var g in T.Openings)
            {
                var d = Vec2.Normalize(g.B - g.A);
                var o = new Vec2(-d.Y, d.X);
                if (Vec2.Dot(o, (g.A + g.B) * 0.5f - mid) < 0f)
                    o = -o;
                HotelFace(g.A, g.B, o, DoorHigh, room.High, stone);
                var c = (g.A + g.B) * 0.5f + o * 2.0f;
                Bar(Batch(_cloth_(), c), c - d * 6.5f, c + d * 6.5f, 3.4f, DoorHigh - 1.6, DoorHigh - 0.9);
                Bar(Batch(_brass, c), c - d * 6.7f, c + d * 6.7f, 3.7f, DoorHigh - 0.9, DoorHigh - 0.6);
                foreach (var e in new[] { g.A, g.B })
                    Bar(Batch(_brass, c), e + o * 0.6f - d * 0.35f, e + o * 0.6f + d * 0.35f, 0.5f, 0.0, DoorHigh);
                CityLight(c + o * 1.5f, DoorHigh - 2.4, Col(1.0, 0.78, 0.45), 18.0, 70.0);
            }
            double w = room.Floor.Size.X;
            foreach (var (y0, y1, k) in new[] { (room.High + 1.0, room.High + 43.0, 0.82), (room.High + 43.0, room.High + 71.0, 0.6), (room.High + 71.0, room.High + 85.0, 0.36) })
            {
                var t = new Tower { C = mid, X = V(1, 0), Z = V(0, 1), Wide = w * k, Deep = w * k, Style = 2 };
                Shaft(t, stone, w * k, w * k, y0, y1, Storey * 8.0, 9);
                Slab(t, _brass, w * k + 0.9, w * k + 0.9, y1 - 0.3, y1 + 0.7);
            }
            var top = new Tower { C = mid, X = V(1, 0), Z = V(0, 1) };
            Slab(top, _stone, w + 1.6, w + 1.6, room.High + 0.6, room.High + 1.6);
            Batch(_brass, mid).Spike(U(mid, room.High + 85.0), 5f, 22f, 8330, 8);
            FlushBlocks("hotel");
        }

        Material _cloth_() => _awnRed ??= Paint("city_canopy", new Color(0.55f, 0.06f, 0.08f));
        Material? _awnRed;

        void HotelFace(Vec2 a, Vec2 b, Vec2 o, double y0, double y1, Material m)
        {
            float len = Vec2.Distance(a, b);
            a += o * 0.52f;
            b += o * 0.52f;
            Face(Batch(m, a), U(a, y0), U(b, y0), U(b, y1), U(a, y1), U(o) - U(Vec2.Zero), 0f, (float)(y0 / 28.0), len / 24f, (float)(y1 / 28.0));
            foreach (double y in new[] { 0.0, DoorHigh, 18.0 })
                if (y >= y0 - 0.01)
                    Bar(Batch(y == 0.0 ? _stone : _brass, a), a + o * 0.12f, b + o * 0.12f, 0.35f, y, y + (y == 0.0 ? 1.2 : 0.35));
        }
    }
}
