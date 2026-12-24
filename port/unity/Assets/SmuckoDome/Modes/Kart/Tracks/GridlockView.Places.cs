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
    /// <summary>Gridlock's places: the hotel's lobby, the building site, the platforms, the sewer's pipes, the burst street.</summary>
    public sealed partial class GridlockView
    {
        /// <summary>A floor of the half-built tower; the crane's jib; the lobby's columns' half width.</summary>
        const double SiteFloor = 5.5, JibY = 38.0, ColumnHalf = 1.1;

        // ------------------------------------------------------------------ solid (every peer)

        List<Vec2> LobbyColumns()
        {
            var f = T.Rooms[0].Floor;
            var o = new List<Vec2>();
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    var p = f.Position + V(8.0 + 13.0 * i, 8.0 + 13.0 * j);
                    if (ShortcutDist(p) > 7.0)
                        o.Add(p);
                }
            return o;
        }

        static readonly Vec2 Desk = V(80, -106), Mast = V(93, 33);

        void PlacesSolid()
        {
            double high = T.Rooms[0].High;
            foreach (var p in LobbyColumns())
                Collider(V3(ColumnHalf * 2, high, ColumnHalf * 2), W3(p, high * 0.5));
            Collider(V3(20, 1.5, 2.4), W3(Desk, 0.75));
            // the site: its fence is solid, so nobody drives in
            foreach (var (a, b) in SiteFence())
                Collider(V3(0.4, 3.0, Vec2.Distance(a, b)), W3((a + b) * 0.5f, 1.5), YawDeg(b - a));
        }

        /// <summary>Round the site, its corner at the bend cut off (3 m clear of the road's edge there too).</summary>
        static IEnumerable<(Vec2 A, Vec2 B)> SiteFence()
        {
            var r = AlleyTrack.Site.Grow(-0.4f);
            const double Cut = 2.2;
            var c = new[] { r.Position, r.Position + V(r.Size.X, 0), r.End, r.Position + V(Cut, r.Size.Y), r.Position + V(0, r.Size.Y - Cut) };
            for (int i = 0; i < c.Length; i++)
                yield return (c[i], c[(i + 1) % c.Length]);
        }

        static IEnumerable<(Vec2 A, Vec2 B)> Edges(Rect2 r)
        {
            var c = new[] { r.Position, r.Position + V(r.Size.X, 0), r.End, r.Position + V(0, r.Size.Y) };
            for (int i = 0; i < 4; i++)
                yield return (c[i], c[(i + 1) % 4]);
        }

        // ------------------------------------------------------------------ looks

        void PlacesLook()
        {
            Lobby();
            Site();
            Platforms();
            SewerThings();
            BurstStreet();
            FlushBlocks("places");
        }

        Material _dusk = null!;

        void Lobby()
        {
            var room = T.Rooms[0];
            var f = room.Floor;
            var marble = Paint("city_marble", Color.white, 0.35f);
            marble.SetTexture("_BaseMap", Checker());
            var wall = Paint("city_lobby_wall", new Color(0.72f, 0.5f, 0.32f), 0.2f);
            var panel = Paint("city_lobby_panel", new Color(0.3f, 0.14f, 0.09f), 0.35f);
            var ceil = Paint("city_lobby_ceiling", new Color(0.82f, 0.7f, 0.52f), 0.1f);
            var carpet = Paint("city_carpet", new Color(0.55f, 0.06f, 0.08f), 0.05f);
            _dusk = Mats.Glowing(new Color(0.5f, 0.3f, 0.2f), new Color(0.95f, 0.5f, 0.24f), "city_dusk");
            const int N = 7;
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    Vec2 a = f.Position + V(f.Size.X * i / N, f.Size.Y * j / N), b = f.Position + V(f.Size.X * (i + 1) / N, f.Size.Y * (j + 1) / N);
                    var m = new RockMesh();
                    m.Quad(U(a, 0.03), U(V(b.X, a.Y), 0.03), U(b, 0.03), U(V(a.X, b.Y), 0.03), Vector3.up, 6f);
                    m.Commit(Root, "marble", marble, false);
                    var c = new RockMesh();
                    c.Quad(U(a, room.High), U(V(b.X, a.Y), room.High), U(b, room.High), U(V(a.X, b.Y), room.High), Vector3.down, 6f);
                    c.Commit(Root, "ceiling", ceil, false);
                    var q = (a + b) * 0.5f;
                    Bar(Batch(_brass, q), a + V(0, 0.2), V(b.X, a.Y + 0.2f), 0.4f, room.High - 0.5, room.High);
                }
            // the walls from inside: dark panelling, warm plaster, a balcony all round
            foreach (var (a0, b0) in Edges(f))
            {
                var d = Vec2.Normalize(b0 - a0);
                var inw = new Vec2(-d.Y, d.X);
                if (Vec2.Dot(inw, f.GetCenter() - a0) < 0f)
                    inw = -inw;
                int n = 11;
                for (int k = 0; k < n; k++)
                {
                    Vec2 a = Vec2.Lerp(a0, b0, (float)k / n) + inw * 0.52f, b = Vec2.Lerp(a0, b0, (float)(k + 1) / n) + inw * 0.52f, mid = (a + b) * 0.5f;
                    bool door = false;
                    foreach (var g in T.Openings)
                        door |= Seg(mid, g.A, g.B).D < 2.8;
                    var m = new RockMesh();
                    if (!door)
                    {
                        Bar(Batch(panel, a), a, b, 0.1f, 0.0, 3.4);
                        Bar(Batch(_brass, a), a, b, 0.24f, 3.4, 3.62);
                    }
                    m.Quad(U(a, door ? DoorHigh : 3.5), U(b, door ? DoorHigh : 3.5), U(b, room.High), U(a, room.High), U(inw) - U(Vec2.Zero), 6f);
                    m.Commit(Root, "lobby wall", wall, false);
                    // the balcony, its rail, tall lit windows over it
                    Bar(Batch(_stone, a), a + inw * 1.6f, b + inw * 1.6f, 3.2f, DoorHigh + 0.6, DoorHigh + 1.1);
                    Bar(Batch(_brass, a), a + inw * 3.1f, b + inw * 3.1f, 0.12f, DoorHigh + 2.1, DoorHigh + 2.25);
                    for (int q = 0; q < 5; q++)
                    {
                        var r = Vec2.Lerp(a, b, q / 5f) + inw * 3.1f;
                        Bar(Batch(_brass, a), r - d * 0.05f, r + d * 0.05f, 0.1f, DoorHigh + 1.1, DoorHigh + 2.1);
                    }
                    Bar(Batch(_dusk, a), Vec2.Lerp(a, b, 0.2f), Vec2.Lerp(a, b, 0.8f), 0.12f, DoorHigh + 3.4, room.High - 3.0);
                    foreach (float q in new[] { 0.2f, 0.5f, 0.8f })
                        Bar(Batch(panel, a), Vec2.Lerp(a, b, q) - d * 0.12f, Vec2.Lerp(a, b, q) + d * 0.12f, 0.24f, DoorHigh + 3.2, room.High - 2.8);
                    foreach (double q in new[] { DoorHigh + 3.2, DoorHigh + 7.4, room.High - 3.0 })
                        Bar(Batch(panel, a), Vec2.Lerp(a, b, 0.2f), Vec2.Lerp(a, b, 0.8f), 0.24f, q, q + 0.24);
                }
            }
            foreach (var p in LobbyColumns())
            {
                Batch(_stone, p).Butte(U(p, 0.0), 1.05f, 1.05f, (float)room.High, 0f, 8601, 20, 0.94f);
                Bar(Batch(_brass, p), p - V(1.3, 0), p + V(1.3, 0), 2.6f, 0.0, 0.9);
                Bar(Batch(_brass, p), p - V(1.3, 0), p + V(1.3, 0), 2.6f, room.High - 1.6, room.High - 0.5);
            }
            // the carpet along the way through
            var pts = T.Shortcuts[0].Pts;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Stripe(Batch(carpet, pts[i]), pts[i], pts[i + 1], 4.6f, 0.05 + 0.002 * i, 0f);
                if (i > 0)
                {   // (the bend's outside)
                    var bend = RockMesh.Put(Root, "carpet", RockMesh.Ring(0f), carpet, false)!.transform;
                    bend.localPosition = U(pts[i], 0.049);
                    bend.localScale = new Vector3(2.3f, 1f, 2.3f);
                }
                foreach (float e in new[] { -2.4f, 2.4f })
                    Stripe(Batch(_brass, pts[i]), pts[i], pts[i + 1], 0.22f, 0.056, e);
            }
            // the chandelier over the middle, high up: three rings of lamps
            var c0 = f.GetCenter() + V(0, 0);
            var ch = new ToyMesh();
            ch.Rod(new Vector3(0, 3f, 0), new Vector3(0, 9f, 0), 0.12f, C.Gold).Lathe(Vector3.zero, C.Gold, new[] { (0f, -1f), (0.7f, 0f), (0.35f, 1.2f), (0.9f, 2.2f), (0.2f, 3.2f) }, 14);
            foreach (var (r, y, n) in new[] { (5.2f, 0.4f, 18), (3.5f, 1.9f, 12), (1.9f, 3.1f, 8) })
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n, b = (k + 1) * Mathf.PI * 2f / n;
                    Vector3 p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), q = new Vector3(Mathf.Cos(b) * r, y, Mathf.Sin(b) * r);
                    ch.Rod(p, q, 0.1f, C.Gold, 5).Ball(p + Vector3.up * 0.42f, 0.24f, C.Lamp, 1.4f).Lathe(p, C.Cold, new[] { (0f, -0.75f), (0.12f, -0.4f), (0f, -0.05f) }, 5);
                    if (k % 3 == 0)
                        ch.Rod(p, new Vector3(0, y + 0.6f, 0), 0.05f, C.Gold, 5);
                }
            ch.Put(Root, "chandelier", false)!.localPosition = U(c0, room.High - 9.0);
            foreach (var p in new[] { V(66, -86), V(82, -88), V(98, -87), V(80, -104), V(80, -68) })
                CityLight(p, 8.5, Col(1.0, 0.8, 0.52), 27.0, 150.0);
            // the desk, keys behind it, palms, heaps of luggage
            Bar(Batch(panel, Desk), Desk - V(10, 0), Desk + V(10, 0), 2.4f, 0.0, 1.35);
            Bar(Batch(marble, Desk), Desk - V(10.3, 0), Desk + V(10.3, 0), 2.8f, 1.35, 1.52);
            for (int k = 0; k < 5; k++)
                Bar(Batch(_lamp, Desk), Desk + V(-8.2 + 4.1 * k, 0.6), Desk + V(-7.8 + 4.1 * k, 0.6), 0.4f, 1.6, 2.2);
            var bags = new[] { C.Brown, C.Wine, C.Teal, C.Tan, C.Navy, C.Red };
            foreach (var p in new[] { V(62, -96), V(73, -97), V(90, -98), V(101, -97), V(64, -73), V(85, -76), V(99, -76) })
            {
                var m = new ToyMesh();
                for (int k = 0; k < 6; k++)
                {
                    float w = 1.3f - 0.13f * k + 0.3f * RockMesh.Hash(k, (int)p.X, 8602);
                    m.Box(new Vector3((RockMesh.Hash(k, 1, (int)p.X) - 0.5f) * 0.4f, 0.22f + 0.43f * k, 0), new Vector3(w, 0.4f, 0.8f), bags[(k + (int)p.X) % 6], Quaternion.Euler(0, 30f * RockMesh.Hash(k, 2, (int)p.X), 0));
                    m.Box(new Vector3(0, 0.22f + 0.43f * k, 0.43f), new Vector3(0.2f, 0.12f, 0.08f), C.Gold);
                }
                m.Put(Root, "luggage")!.localPosition = U(p, 0.04);
            }
            foreach (var p in new[] { V(58, -108), V(106, -108), V(58, -60), V(106, -60), V(68, -106.5), V(92, -106.5) })
            {
                var m = new ToyMesh().Lathe(Vector3.zero, C.Gold, new[] { (0.6f, 0f), (0.85f, 1.1f), (0.7f, 1.1f), (0f, 1.0f) }, 12).Rod(new Vector3(0, 1f, 0), new Vector3(0, 3.6f, 0), 0.16f, C.Brown);
                for (int k = 0; k < 9; k++)
                {
                    var r = Quaternion.Euler(0, k * 40f, 0);
                    m.Box(r * new Vector3(0, 3.9f, 0.75f), new Vector3(0.42f, 0.05f, 1.6f), C.Green, r * Quaternion.Euler(-18f, 0, 0)).Box(r * new Vector3(0, 3.6f, 1.9f), new Vector3(0.3f, 0.05f, 1.1f), C.Green, r * Quaternion.Euler(42f, 0, 0));
                }
                m.Put(Root, "palm")!.localPosition = U(p, 0.03);
            }
        }

        // LARGE: brown and white by turns under the kart, twelve a second
        static Texture2D Checker()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (float)x / N, v = (float)y / N;
                        bool dark = (x / 64 + y / 64) % 2 == 0;
                        float vein = Mathf.Abs(Mathf.Sin((u * 2f + v) * Mathf.PI * 2f + 2f * Mathf.Sin(v * Mathf.PI * 4f) + 1.3f * Mathf.Sin(u * Mathf.PI * 6f)));
                        var c = (Calm.On ? dark ? new Color(0.6f, 0.49f, 0.4f) : new Color(0.7f, 0.6f, 0.5f) : dark ? new Color(0.26f, 0.13f, 0.1f) : new Color(0.86f, 0.78f, 0.66f))
                            * (vein < 0.08f ? Calm.On ? (dark ? 1.06f : 0.94f) : (dark ? 1.7f : 0.78f) : 1f);   // (two close tones: dark brown and white flashed twelve times a second)
                        if (x % 64 < 2 || y % 64 < 2)
                            c = (Calm.On ? new Color(0.63f, 0.52f, 0.4f) : new Color(0.62f, 0.44f, 0.2f));
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Tex("city_checker", N, N, sheet);
        }

        void Site()
        {
            var s = AlleyTrack.Site;
            var steel = Paint("city_steel", new Color(0.62f, 0.2f, 0.09f), 0.3f, 0.2f);
            var crane = Paint("city_crane", new Color(0.95f, 0.62f, 0.06f), 0.35f);
            var hoard = new[] { Paint("city_hoard_a", new Color(0.12f, 0.35f, 0.5f)), Paint("city_hoard_b", new Color(0.85f, 0.8f, 0.7f)) };
            var c = s.GetCenter();
            const int F = 7;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    var p = s.Position + V(2.5 + 7.0 * i, 2.5 + 7.0 * j);
                    int top = F - (i + j) % 3;   // (ragged)
                    Bar(Batch(steel, p), p - V(0.25, 0), p + V(0.25, 0), 0.5f, 0.0, top * SiteFloor);
                    for (int f = 1; f <= top; f++)
                    {
                        if (i < 3 && f <= F - (i + 1 + j) % 3)
                            Bar(Batch(steel, p), p, p + V(7, 0), 0.34f, f * SiteFloor - 0.45, f * SiteFloor);
                        if (j < 3 && f <= F - (i + j + 1) % 3)
                            Bar(Batch(steel, p), p, p + V(0, 7), 0.34f, f * SiteFloor - 0.45, f * SiteFloor);
                        if (i < 3 && j < 3 && f <= 3 && (i * 3 + j + f) % 4 != 0)
                            Bar(Batch(_kerb, p), p + V(0, 3.5), p + V(7, 3.5), 7f, f * SiteFloor, f * SiteFloor + 0.18);
                    }
                }
            foreach (var (a, b) in SiteFence())
            {
                int n = Math.Max(1, (int)Math.Round(Vec2.Distance(a, b) / 1.95));
                for (int k = 0; k < n; k++)
                    Bar(Batch(hoard[k % 2], a), Vec2.Lerp(a, b, (float)k / n), Vec2.Lerp(a, b, (k + 1f) / n), 0.3f, 0.0, 3.0);
            }
            foreach (var p in new[] { s.Position + V(3, 26.3), s.Position + V(13, 26.3), s.Position + V(23, 26.3), s.Position + V(-0.3, 20) })
                Bar(Batch(_lamp, p), p - V(0.25, 0), p + V(0.25, 0), 0.3f, 3.0, 3.35);
            CityLight(V(93, 41.0), 6.0, Col(1.0, 0.86, 0.6), 24.0, 110.0);
            CityLight(V(93, 62.0), 6.0, Col(1.0, 0.8, 0.5), 20.0, 70.0);
            // the crane: a lattice mast in the site, its jib out over the ball
            Vec2 hook = V(96, 49), d = Vec2.Normalize(hook - Mast), r = new Vec2(-d.Y, d.X);
            foreach (var (x, y) in new[] { (-0.8f, -0.8f), (0.8f, -0.8f), (0.8f, 0.8f), (-0.8f, 0.8f) })
                Bar(Batch(crane, Mast), Mast + V(x - 0.1, y), Mast + V(x + 0.1, y), 0.2f, 0.0, JibY + 5.0);
            for (int k = 0; k < 20; k++)
                Bar(Batch(crane, Mast), Mast - V(0.8, k % 2 == 0 ? 0.8 : -0.8), Mast + V(0.8, k % 2 == 0 ? -0.8 : 0.8), 0.14f, 1.0 + k * 2.0, 1.16 + k * 2.0);
            foreach (float side in new[] { -0.6f, 0.6f })
                Bar(Batch(crane, Mast), Mast - d * 10f + r * side, hook + d * 4f + r * side, 0.2f, JibY, JibY + 0.25);
            Bar(Batch(crane, Mast), Mast - d * 6f, hook + d * 3f, 0.2f, JibY + 1.4, JibY + 1.65);
            for (int k = 0; k < 16; k++)
            {
                var p = Mast - d * 9f + d * (1.9f * k);
                Bar(Batch(crane, Mast), p - r * 0.6f, p + r * 0.6f, 0.14f, JibY, JibY + 0.16);
            }
            Bar(Batch(_kerb, Mast), Mast - d * 10f, Mast - d * 7.5f, 1.8f, JibY - 2.0, JibY);
            Bar(Batch(crane, Mast), Mast + r * 1.6f - d * 0.8f, Mast + r * 1.6f + d * 0.8f, 1.5f, JibY - 2.2, JibY - 0.1);
            // heaps along the outside of the fence
            foreach (var (p, k) in new[] { (s.Position + V(6, 27.2), 0), (s.Position + V(19, 27.2), 1) })
                if (RoadDist(p) > W * 0.5 + 3.0)
                    for (int q = 0; q < 3; q++)
                        Bar(Batch(k == 0 ? _timber : _metal, p), p + V(-1.8, 0.3 * q - 0.3), p + V(1.8, 0.3 * q - 0.3), 0.26f, 0.0, 0.3 + 0.12 * (q % 2));
        }

        /// <summary>The station: turnstiles pushed aside by the first bend, benches, clocks and a map in pictures on its walls.</summary>
        void Platforms()
        {
            var c = _cuts[0];
            int k = 0;
            foreach (var w in CutWalls(c))
            {
                if (!c.Dip.RoofedAt(w.S) || InShell(w.S) || w.Bottom > -8.5 || Vec2.Distance(w.A, w.B) < 3.5f)
                    continue;
                var d = Vec2.Normalize(w.B - w.A);
                var mid = (w.A + w.B) * 0.5f - w.Out * 0.08f;
                double y = -c.Dip.DepthAt(w.S);
                k++;
                if (k % 3 == 0)
                {   // a map: coloured lines and dots in a frame
                    Bar(Batch(_iron, mid), mid - d * 1.5f, mid + d * 1.5f, 0.1f, y + 1.1, y + 3.1);
                    Bar(Batch(_cloth[4], mid), mid - d * 1.4f, mid + d * 1.4f, 0.16f, y + 1.2, y + 3.0);
                    for (int q = 0; q < 4; q++)
                    {
                        double h = y + 1.45 + 0.4 * q;
                        float x = 0.3f * ((q * 7 + k) % 5 - 2);
                        Bar(Batch(_cloth[q], mid), mid - d * 1.2f, mid + d * x, 0.2f, h, h + 0.09);
                        Bar(Batch(_cloth[q], mid), mid + d * (x - 0.045f), mid + d * (x + 0.045f), 0.2f, h, h + 0.45);
                        Bar(Batch(_iron, mid), mid + d * (x - 0.09f), mid + d * (x + 0.09f), 0.23f, h - 0.04, h + 0.14);
                    }
                }
                else if (k % 3 == 1)
                {   // a bench
                    var p = mid - w.Out * 0.45f;
                    Bar(Batch(_timber, p), p - d * 1.3f, p + d * 1.3f, 0.6f, y + 0.42, y + 0.54);
                    Bar(Batch(_timber, p), mid - d * 1.3f, mid + d * 1.3f, 0.12f, y + 0.75, y + 1.15);
                    foreach (float x in new[] { -1f, 1f })
                        Bar(Batch(_iron, p), p + d * (x - 0.06f), p + d * (x + 0.06f), 0.5f, y, y + 0.42);
                }
                else
                {   // a turnstile or two against the wall
                    for (int q = 0; q < 2; q++)
                    {
                        var p = mid - w.Out * 0.5f + d * (q * 1.4f - 0.7f);
                        Bar(Batch(_metal, p), p - d * 0.18f, p + d * 0.18f, 0.9f, y, y + 1.05);
                        Bar(Batch(_red, p), p - d * 0.1f, p + d * 0.1f, 0.94f, y + 0.8, y + 0.92);
                    }
                }
            }
        }

        void SewerThings()
        {
            var c = _cuts[1];
            foreach (var h in T.Hazards)
            {
                if (h.Id != "gator")
                    continue;
                // its pipe: a dark round mouth in the wall with a stone ring
                var road = OnRoad(h.A);
                var o = Vec2.Normalize(h.A - road);
                var d = new Vec2(-o.Y, o.X);
                var p = road + o * (float)(c.Dip.HalfW - 0.08);
                double y = GroundH(h.A);
                var ring = new RockMesh();
                var hole = new RockMesh();
                for (int k = 0; k < 20; k++)
                {
                    double a0 = k * Math.PI / 10, a1 = (k + 1) * Math.PI / 10;
                    Vector3 P(double a, double r, float off) => U(p - o * off + d * (float)(Math.Cos(a) * r), y + 1.5 + Math.Sin(a) * r);
                    hole.Tri(U(p, y + 1.5), P(a0, 1.55, 0f), P(a1, 1.55, 0f), U(-o) - U(Vec2.Zero));
                    ring.Quad(P(a0, 1.5, 0.12f), P(a1, 1.5, 0.12f), P(a1, 1.95, 0.12f), P(a0, 1.95, 0.12f), U(-o) - U(Vec2.Zero), 2f);
                }
                hole.Commit(Root, "gator's pipe", _hole, false);
                ring.Commit(Root, "gator's pipe", _stone, false);
            }
            // pipes along the roof's shoulder, and rusty drains
            int n = 0;
            foreach (var w in CutWalls(c))
            {
                if (!c.Dip.RoofedAt(w.S))
                    continue;
                double y = -c.Dip.DepthAt(w.S);
                n++;
                if (w.Out.X + w.Out.Y * 0.3f > 0f)
                    Bar(Batch(_metal, w.A), w.A - w.Out * 0.3f, w.B - w.Out * 0.3f, 0.4f, Math.Min(-1.0, y + 4.2), Math.Min(-0.6, y + 4.6));
                if (n % 4 == 0)
                {
                    var p = (w.A + w.B) * 0.5f - w.Out * 0.1f;
                    var d = Vec2.Normalize(w.B - w.A);
                    Bar(Batch(_slime, p), p - d * 0.35f, p + d * 0.35f, 0.14f, y, y + 2.0);
                    Bar(Batch(_iron, p), p - d * 0.5f, p + d * 0.5f, 0.3f, y + 1.9, y + 2.5);
                }
            }
        }

        /// <summary>Where the sewer comes up: the street has burst. Slabs of road tipped up along both sides, barriers.</summary>
        void BurstStreet()
        {
            var c = _cuts[1];
            for (double s = c.Roof1 + 3.0; s < c.Dip.S1; s += 9.0)
                CityLight(T.AtLap(s), 1.6, Col(1.0, 0.62, 0.34), 19.0, 60.0);
            int k = 0;
            for (double s = c.Roof1 + 1.0; s < c.Dip.S1 + 5.0; s += 2.3)
                foreach (float side in new[] { -1f, 1f })
                {
                    k++;
                    var d = DirAtLap(s);
                    var r = new Vec2(-d.Y, d.X) * side;
                    var p = T.AtLap(s) + r * (float)(c.Dip.HalfW + 1.9 + 0.5 * RockMesh.Hash(k, 1, 8620));
                    if (RoadDist(p) < c.Dip.HalfW + 1.2)
                        continue;
                    var g = Node("slab");
                    g.localPosition = U(p, 0.5 + 0.4 * RockMesh.Hash(k, 2, 8620));
                    g.localRotation = Along(r) * Quaternion.Euler(-38f - 24f * RockMesh.Hash(k, 3, 8620), 24f * (RockMesh.Hash(k, 4, 8620) - 0.5f), 14f * (RockMesh.Hash(k, 5, 8620) - 0.5f));
                    var m = new RockMesh();
                    float w = 1.0f + 0.5f * RockMesh.Hash(k, 6, 8620), l = 1.1f + 0.5f * RockMesh.Hash(k, 7, 8620);
                    var q = new[] { new Vector3(-w, 0, -l), new Vector3(w * 0.8f, 0, -l * 0.7f), new Vector3(w, 0, l * 0.8f), new Vector3(-w * 0.5f, 0, l) };
                    var down = Vector3.down * 0.4f;
                    m.Quad(q[0], q[1], q[2], q[3], Vector3.up, 6f);
                    m.Quad(q[0] + down, q[1] + down, q[2] + down, q[3] + down, Vector3.down, 6f);
                    for (int e = 0; e < 4; e++)
                        m.Quad(q[e], q[(e + 1) % 4], q[(e + 1) % 4] + down, q[e] + down, (q[e] + q[(e + 1) % 4]) * 0.5f, 6f);
                    m.Commit(g, "slab", k % 3 == 0 ? _pave : _asphalt);
                }
        }
    }
}
