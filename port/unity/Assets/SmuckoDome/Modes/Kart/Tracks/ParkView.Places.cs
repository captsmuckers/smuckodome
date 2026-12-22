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
    /// <summary>Stampede Valley's places: the jump, the gate with its queue, the campground, the lookout, fences and log piles. What's
    /// solid is placed first, on every peer; the looks stand on the same spots.</summary>
    public sealed partial class ParkView
    {
        // ------------------------------------------------------------------ the jump

        void RampSolid()
        {
            double y = GroundH(ParkTrack.RampTop - ParkTrack.JumpDir * 2.0f), top = P.RampLipY, foot = P.RampFootY, yaw = YawDeg(ParkTrack.JumpDir);
            var bse = ParkTrack.RampTop - ParkTrack.JumpDir * (float)ParkTrack.RampLen;
            var g = Ramp(ParkTrack.RampW, ParkTrack.RampLen, top - foot, V3((bse.X + ParkTrack.RampTop.X) * 0.5, (foot + top) * 0.5 - 0.1, (bse.Y + ParkTrack.RampTop.Y) * 0.5), yaw, Col(0.5, 0.33, 0.2));
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                r.enabled = false;   // (.RampLook draws it)
            Collider(V3(ParkTrack.RampW, top - y + 0.2, 0.6), V3(ParkTrack.RampTop.X, (top + y) * 0.5 - 0.5, ParkTrack.RampTop.Y) - W3(ParkTrack.JumpDir * 0.6f), yaw);   // (nobody drives under its lip)
        }

        /// <summary>A jetty of planks on log trestles, a bright lip and arrows of paint up it.</summary>
        void RampLook()
        {
            var bse = ParkTrack.RampTop - ParkTrack.JumpDir * (float)ParkTrack.RampLen;
            float len = (float)ParkTrack.RampLen, hw = (float)ParkTrack.RampW * 0.5f, rise = (float)(P.RampLipY - P.RampFootY);
            var m = new WildMesh { At = Frame(bse, P.RampFootY, ParkTrack.JumpDir) };
            Vector3 Q(float x, float z, float up) => new Vector3(x, rise * z / len + up, z);
            const int N = 14;
            for (int k = 0; k < N; k++)
            {
                float z0 = len * k / N, z1 = len * (k + 1) / N - 0.05f, tone = 0.45f + 0.35f * Hs(k, 1, 9301);
                var s = k >= N - 2 ? S.Trim : S.Plank;
                m.Quad(Q(-hw, z0, 0.02f), Q(hw, z0, 0.02f), Q(hw, z1, 0.02f), Q(-hw, z1, 0.02f), Vector3.up, s, tone, tone + 0.12f, 0f, 5f);
                m.Quad(Q(-hw, z1, 0.02f), Q(hw, z1, 0.02f), Q(hw, z1, -0.16f), Q(-hw, z1, -0.16f), Vector3.forward, s, 0.2f, 0.2f);
            }
            for (int k = 0; k < 3; k++)
            {   // (chevrons)
                float z = 1.0f + 1.35f * k;
                foreach (float x in new[] { -1f, 1f })
                    m.Quad(Q(0, z + 0.8f, 0.035f), Q(0, z + 0.4f, 0.035f), Q(x * 1.5f, z - 0.35f, 0.035f), Q(x * 1.5f, z + 0.05f, 0.035f), Vector3.up, S.Orange, 0.6f, 0.7f);
            }
            foreach (float x in new[] { -hw + 0.1f, 0f, hw - 0.1f })
            {
                m.Limb(Q(x, 0f, -0.15f), Q(x, len, -0.15f), 0.16f, 0.16f, S.Bark, 7, 1, 0.1f, true);
                foreach (float z in new[] { 3f, 5.7f })
                    m.Limb(Q(x, z, -0.2f), new Vector3(x, -1.8f, z), 0.2f, 0.22f, S.Bark, 8, 2, 0.1f, true);
            }
            m.Limb(new Vector3(-hw, 0.1f, 5.7f), Q(hw, 5.7f, -0.3f), 0.11f, 0.11f, S.Bark, 6);
            m.Commit(Root, "jetty");
        }

        // ------------------------------------------------------------------ solid things and where they stand

        struct Thing { public string Kind; public Vec2 P, Face; public int Seed; }

        readonly List<Thing> _things = new List<Thing>();

        /// <summary>One solid thing: a box `size` (across, high, along its face) where it stands.</summary>
        void Set(string kind, Vec2 p, Vec2 face, Vec3Size size, int seed = 0)
        {
            face = Vec2.Normalize(face);
            _things.Add(new Thing { Kind = kind, P = p, Face = face, Seed = seed });
            double rad = Math.Sqrt(size.X * size.X + size.Z * size.Z) * 0.5;
            Claim(p, rad);
            Collider(V3(size.X, size.Y, size.Z), W3(p, Lie(p) + size.Y * 0.5 - 0.2), YawDeg(face));
        }

        readonly struct Vec3Size
        {
            public readonly double X, Y, Z;
            public Vec3Size(double x, double y, double z) { X = x; Y = y; Z = z; }
        }

        static Vec3Size Sz(double x, double y, double z) => new Vec3Size(x, y, z);

        readonly List<(Vec2 A, Vec2 B)> _fences = new List<(Vec2, Vec2)>();

        /// <summary>A split-rail fence along the lap from s0 to s1, lat metres to one side (skipping what's near a shortcut or built on).</summary>
        void Fence(double s0, double s1, double lat)
        {
            for (double s = s0; s < s1; s += 3.6)
            {
                Vec2 Q(double at) { var d = Going(at % T.LapLen); return T.AtLap(at % T.LapLen) + new Vec2(-d.Y, d.X) * (float)lat; }
                Vec2 a = Q(s), b = Q(s + 3.6), m = (a + b) * 0.5f;
                if (Math.Min(Math.Min(RoadDist(a), RoadDist(b)), RoadDist(m)) < W * 0.5 + 2.6 || Math.Min(ShortcutDist(a), ShortcutDist(b)) < 6.5 || Vec2.Distance(a, b) > 6f || Vec2.Distance(a, b) < 1f || LaneNear(m))
                    continue;
                _fences.Add((a, b));
                Collider(V3(0.3, 1.4, Vec2.Distance(a, b)), W3(m, Lie(m) + 0.5), YawDeg(b - a));
                Claim(m, 1.6);
            }
        }

        /// <summary>Is p on some animal's way over the road?</summary>
        bool LaneNear(Vec2 p)
        {
            foreach (var h in T.Hazards)
                if (h.R > 0.0 && h.A != h.B)
                {
                    var d = Vec2.Normalize(h.B - h.A) * 12f;
                    if (Seg(p, h.A - d, h.B + d).D < 4.5)
                        return true;
                }
            return false;
        }

        static Vec2 MidOf(Rect2 r) => r.GetCenter();

        void PlacesSolid()
        {
            // the gate: two booths, and the queue that never moves
            var g = MidOf(ParkTrack.Gate);
            Set("booth", g + V(0.6, -3.5), V(-1, 0), Sz(3, 4, 3));
            Set("booth", V(-10.6, 9.5), V(1, 0), Sz(3, 4, 3), 1);
            for (int k = 0; k < 5; k++)
                Set("car", V(12.2, 14.5 + 6.4 * k), V(-0.05, -1), Sz(2.1, 1.9, 4.6), k);
            for (int k = 0; k < 4; k++)
                Set("car", V(-12.4, 15.0 + 6.6 * k), V(0.04, -1), Sz(2.1, 1.9, 4.6), 6 + k);
            // the campground
            var c = ParkTrack.Campground.Position;
            Set("tent", c + V(4, 9.5), V(0.5, -1), Sz(3.4, 2.4, 4), 0);
            Set("tent", c + V(10, 11.5), V(0.1, -1), Sz(3.4, 2.4, 4), 1);
            Set("tent", c + V(27, 10.5), V(-0.5, -1), Sz(3.4, 2.4, 4), 2);
            Set("tent", c + V(21.5, 12), V(-0.1, -1), Sz(3.4, 2.4, 4), 3);
            Set("motorhome", c + V(16, 12.5), V(1, 0.05), Sz(2.8, 3.4, 7), 4);
            Set("table", c + V(8.5, 4.5), V(1, 0.2), Sz(2.0, 0.9, 2.4));
            Set("table", c + V(23, 5), V(1, -0.3), Sz(2.0, 0.9, 2.4));
            Set("fire", c + V(15.5, 6), V(0, 1), Sz(1.5, 0.6, 1.5));
            // the lookout: a railed platform on the edge of everything
            var l = ParkTrack.Lookout;
            var lc = MidOf(l);
            foreach (var (p, d, len) in new[] { (V(lc.X, l.Position.Y + 0.3), V(1, 0), l.Size.X), (V(l.Position.X + 0.3, lc.Y), V(0, 1), l.Size.Y) })
            {
                Collider(V3(0.4, 1.6, len), W3(p, Lie(p) + 0.7), YawDeg(d));
                _rails.Add((p - d * (len * 0.5f), p + d * (len * 0.5f)));
            }
            for (int k = 0; k < 3; k++)
                Set("telescope", V(l.Position.X + 4.0 + 4.2 * k, l.Position.Y + 1.4), V(0, -1), Sz(0.5, 1.6, 0.5), k);
            Set("shelter", V(l.Position.X + 3.2, l.End.Y - 2.6), V(1, 0), Sz(3.6, 4, 3.6));
            // log piles: at the head of the big downhill (the one that gets away comes off it), and in the woods
            var log = T.Hazards.Find(h => h.Id == "log")!;
            var side = new Vec2(-Vec2.Normalize(log.B - log.A).Y, Vec2.Normalize(log.B - log.A).X) * LogSide(log);
            Set("logs", OnRoad(log.A) + side * 10.2f, side, Sz(5.2, 2.4, 3));
            foreach (var (s, lat) in new[] { (96.0, 10.0), (160.0, -11.0), (420.0, 11.5), (575.0, 10.5) })
            {
                var d = Going(s);
                var p = T.AtLap(s) + new Vec2(-d.Y, d.X) * (float)lat;
                if (SpotOk(p, 2.6))
                    Set("logs", p, T.AtLap(s) - p, Sz(5.2, 2.4, 3), (int)s);
            }
            // boulders by the way (each side of the cave's road, round the lake)
            for (int k = 0; k < 60; k++)
            {
                double s = T.LapLen * (k + Hs(k, 1, 9302)) / 60.0;
                var d = Going(s);
                float r = 1.0f + 1.5f * Hs(k, 2, 9302);
                var p = T.AtLap(s) + new Vec2(-d.Y, d.X) * ((k % 2 == 0 ? 1f : -1f) * (float)(W * 0.5 + 3.4 + r * 1.4 + 5.0 * Hs(k, 3, 9302)));
                if (Hs(k, 4, 9302) < 0.55f && SpotOk(p, r * 1.3) && !LaneNear(p) && RiverDist(p) > 5.0)
                    Set("boulder", p, V(Hs(k, 5, 9302) - 0.5, 1), Sz(r * 1.7, r * 1.7, r * 1.5), k);
            }
            // fences: the shelf at the gate, the lookout's bend, the outside of the lake
            Fence(6, 50, 9.0);
            Fence(6, 50, -9.0);
            Fence(236, 283, -8.6);
            Fence(262, 283, 8.8);
            Fence(440, 520, 9.4);
            Fence(440, 520, -9.4);
            Fence(600, 640, 9.4);
        }

        /// <summary>The side of the road the log's hill is on.</summary>
        float LogSide(KartHazard log)
        {
            var d = Vec2.Normalize(log.B - log.A);
            var n = new Vec2(-d.Y, d.X);
            return Vec2.Dot(log.A - OnRoad(log.A), n) >= 0f ? 1f : -1f;
        }

        Vec2 OnRoad(Vec2 p)
        {
            double best = 1e9;
            var o = p;
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
                var r = Seg(p, a, b);
                if (r.D < best)
                {
                    best = r.D;
                    o = Vec2.Lerp(a, b, (float)r.T);
                }
            }
            return o;
        }

        readonly List<(Vec2 A, Vec2 B)> _rails = new List<(Vec2, Vec2)>();
        Transform? _fire;

        // ------------------------------------------------------------------ how they look

        void Places()
        {
            RampLook();
            var b = new Blocks();
            foreach (var q in _things)
            {
                var m = b.At(q.P);
                m.At = Frame(q.P, Lie(q.P), q.Face);
                switch (q.Kind)
                {
                    case "booth": Booth(m); break;
                    case "tent": Tent(m, q.Seed); break;
                    case "table": Table(m); break;
                    case "fire": Fire(m, q); break;
                    case "shelter": Shelter(m); break;
                    case "logs":
                        for (int k = 0; k < 9; k++)
                        {
                            int row = k < 4 ? 0 : k < 7 ? 1 : 2, i = row == 0 ? k : row == 1 ? k - 4 : k - 7;
                            float z = (i - (3 - row) * 0.5f) * 0.8f, y = 0.35f + row * 0.68f, x = 0.2f * (Hs(k, q.Seed, 9303) - 0.5f);
                            m.Limb(new Vector3(-2.5f + x, y, z), new Vector3(2.5f + x, y, z), 0.39f, 0.37f, S.Bark, 10, k, 0.08f, true, 0.35f, 0.7f);
                        }
                        break;
                    case "boulder":
                    {
                        float r = 1.0f + 1.5f * Hs(q.Seed, 2, 9302);
                        m.Crag(Vector3.zero, r * 0.95f, r * 0.85f, r * 1.35f, 0f, q.Seed, q.Seed % 3 == 0 ? S.Tan : S.Rock, 8, 0.55f);
                        m.Blob(new Vector3(0, r * 1.3f, 0), new Vector3(r * 0.55f, r * 0.14f, r * 0.5f), S.Olive, q.Seed, 0.2f, 0.4f, 0.8f, null, 7, 3);
                        break;
                    }
                    case "car": Car(U(q.P, Lie(q.P)), Along(q.Face), q.Seed); break;
                    case "motorhome": Camper(Root, U(q.P, Lie(q.P)), Along(q.Face), 7f, C.Teal); break;
                    case "telescope":
                    {
                        var t = new ToyMesh { At = m.At };
                        t.Rod(Vector3.zero, new Vector3(0, 1.15f, 0), 0.07f, C.Dark).Rod(new Vector3(0, 1.3f, -0.35f), new Vector3(0, 1.22f, 0.45f), 0.15f, C.Teal, 12).Rod(new Vector3(0, 1.22f, 0.45f), new Vector3(0, 1.21f, 0.52f), 0.19f, C.Silver, 12)
                            .Box(new Vector3(0, 1.12f, 0), new Vector3(0.3f, 0.12f, 0.3f), C.Silver).Put(Root, "telescope");
                        break;
                    }
                }
                m.At = Matrix4x4.identity;
            }
            foreach (var (p, q) in _fences)
                RailFence(b.At(p), p, q, 1.05f, 2, true);
            foreach (var (p, q) in _rails)
                RailFence(b.At(p), p, q, 1.25f, 3, false);
            // the lookout's deck, and stone under its edge
            var l = ParkTrack.Lookout;
            var dk = b.At(MidOf(l));
            int n = (int)(l.Size.X / 0.4f);
            for (int k = 0; k < n; k++)
            {
                float x = l.Position.X + (k + 0.5f) * l.Size.X / n, tone = 0.4f + 0.35f * Hs(k, 1, 9304);
                for (int j = 0; j < 4; j++)
                {
                    float z0 = l.Position.Y + l.Size.Y * j / 4f, z1 = z0 + l.Size.Y / 4f;
                    dk.Quad(L(V(x - 0.18, z0), 0.14), L(V(x + 0.18, z0), 0.14), L(V(x + 0.18, z1), 0.14), L(V(x - 0.18, z1), 0.14), Vector3.up, S.Plank, tone, tone + 0.08f, 0f, 3f);
                }
            }
            b.Commit(Root, "places", true, true);
        }

        void RailFence(WildMesh m, Vec2 a, Vec2 b, float high, int rails, bool rough)
        {
            int n = Math.Max(1, (int)Math.Round(Vec2.Distance(a, b) / 3.6));
            for (int k = 0; k < n; k++)
            {
                Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (k + 1f) / n);
                int id = (int)(p.X * 13f + p.Y * 7f);
                foreach (var e in k == n - 1 ? new[] { p, q } : new[] { p })
                    m.Limb(L(e, -0.3), L(e, high + 0.15), 0.13f, 0.12f, S.Bark, 6, id, 0.15f, true, 0.3f, 0.7f);
                for (int r = 0; r < rails; r++)
                {
                    float y = high * (r + 0.75f) / rails, w = rough ? 0.12f : 0f;
                    m.Limb(L(p, y + w * (Hs(id, r, 9305) - 0.5f)), L(q, y + w * (Hs(id, r + 5, 9305) - 0.5f)), 0.075f, 0.065f, S.Plank, 5, id + r, 0.2f, false, 0.45f, 0.65f);
                }
            }
        }

        void Booth(WildMesh m)
        {
            m.Box(new Vector3(0, 0.6f, 0), new Vector3(2.8f, 1.3f, 2.8f), S.Rock, null, 0.45f);
            foreach (float x in new[] { -1.25f, 1.25f })
                foreach (float z in new[] { -1.25f, 1.25f })
                    m.Limb(new Vector3(x, 1.2f, z), new Vector3(x, 3.2f, z), 0.15f, 0.15f, S.Bark, 7);
            m.Box(new Vector3(0, 2.05f, -1.2f), new Vector3(2.4f, 1.7f, 0.12f), S.Plank).Box(new Vector3(0, 1.32f, 1.35f), new Vector3(2.7f, 0.12f, 0.6f), S.Plank, null, 0.65f);
            // a big shingled hat of a roof
            var top = new Vector3(0, 5.0f, 0);
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0, 90f * k, 0);
                for (int r = 0; r < 5; r++)
                {
                    float f0 = r / 5f, f1 = (r + 1.2f) / 5f, w0 = 2.5f * (1f - f0), w1 = Mathf.Max(0f, 2.5f * (1f - f1));
                    m.Quad(q * new Vector3(-w0, 3.05f + 1.95f * f0 + 0.1f, w0), q * new Vector3(w0, 3.05f + 1.95f * f0 + 0.1f, w0), q * new Vector3(w1, 3.05f + 1.95f * Mathf.Min(1f, f1), w1), q * new Vector3(-w1, 3.05f + 1.95f * Mathf.Min(1f, f1), w1), q * new Vector3(0, 1, 1), S.Paint, 0.3f, 0.6f, 0f, 4f);
                }
            }
            m.Quad(new Vector3(-2.5f, 3.06f, -2.5f), new Vector3(2.5f, 3.06f, -2.5f), new Vector3(2.5f, 3.06f, 2.5f), new Vector3(-2.5f, 3.06f, 2.5f), Vector3.down, S.Plank, 0.2f, 0.25f);
            m.Blob(top, Vector3.one * 0.25f, S.Gold, 1, 0f, 0.5f, 1f);
        }

        void Shelter(WildMesh m)
        {
            foreach (float x in new[] { -1.5f, 1.5f })
                foreach (float z in new[] { -1.5f, 1.5f })
                    m.Limb(new Vector3(x, -0.3f, z), new Vector3(x, 2.9f, z), 0.2f, 0.18f, S.Bark, 8);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Quad(new Vector3(-2.3f, 2.6f, s * 2.4f), new Vector3(2.3f, 2.6f, s * 2.4f), new Vector3(2.3f, 4.1f, 0), new Vector3(-2.3f, 4.1f, 0), new Vector3(0, 1, s), S.Paint, 0.35f, 0.65f, 0f, 5f);
                m.Quad(new Vector3(-2.3f, 2.52f, s * 2.4f), new Vector3(2.3f, 2.52f, s * 2.4f), new Vector3(2.3f, 4.02f, 0), new Vector3(-2.3f, 4.02f, 0), new Vector3(0, -1, 0), S.Plank, 0.2f, 0.3f);
            }
            m.Box(new Vector3(-1.3f, 0.5f, 0), new Vector3(0.6f, 0.14f, 2.8f), S.Plank).Box(new Vector3(-1.3f, 0.2f, 0), new Vector3(0.4f, 0.5f, 2.4f), S.Rock);
        }

        void Tent(WildMesh m, int k)
        {
            var c = (S)((int)S.Canvas1 + k % 3);
            for (int i = 0; i < 6; i++)
            {   // (a sagging ridge tent, striped)
                float z0 = -2f + 4f * i / 6f, z1 = z0 + 4f / 6f, y0 = 2.2f - 0.2f * Mathf.Sin(Mathf.PI * i / 6f), y1 = 2.2f - 0.2f * Mathf.Sin(Mathf.PI * (i + 1) / 6f);
                foreach (float x in new[] { -1f, 1f })
                    m.Quad(new Vector3(x * 1.7f, 0, z0), new Vector3(x * 1.7f, 0, z1), new Vector3(0, y1, z1), new Vector3(0, y0, z0), new Vector3(x, 0.8f, 0), i % 2 == 0 ? c : S.Canvas3, 0.35f, 0.75f);
            }
            m.Tri(new Vector3(-1.7f, 0, -2f), new Vector3(1.7f, 0, -2f), new Vector3(0, 2.2f, -2f), Vector3.back, c, 0.2f, 0.5f);
            m.Tri(new Vector3(-1.7f, 0, 1.96f), new Vector3(1.7f, 0, 1.96f), new Vector3(0, 2.16f, 1.96f), Vector3.forward, S.Dark, 0.5f, 0.2f);
            foreach (float x in new[] { -1f, 1f })
                m.Tri(new Vector3(x * 1.7f, 0, 2f), new Vector3(x * 0.75f, 0, 2.3f), new Vector3(0, 2.2f, 2f), Vector3.forward, c, 0.45f, 0.75f);
            foreach (float z in new[] { -3f, 3f })
                m.Limb(new Vector3(0, 2.2f, z * 0.67f), new Vector3(0, 0, z * 1.1f), 0.025f, 0.025f, S.Rope, 4);
        }

        void Table(WildMesh m)
        {
            m.Box(new Vector3(0, 0.8f, 0), new Vector3(0.95f, 0.1f, 2.3f), S.Plank, null, 0.65f);
            foreach (float x in new[] { -0.85f, 0.85f })
                m.Box(new Vector3(x, 0.45f, 0), new Vector3(0.36f, 0.08f, 2.3f), S.Plank, null, 0.6f);
            foreach (float z in new[] { -0.8f, 0.8f })
                foreach (float x in new[] { -1f, 1f })
                    m.Limb(new Vector3(x * 0.8f, 0, z), new Vector3(-x * 0.25f, 0.78f, z), 0.06f, 0.06f, S.Plank, 4);
            new ToyMesh { At = m.At }.Box(new Vector3(0.1f, 0.98f, 0.5f), new Vector3(0.5f, 0.3f, 0.7f), C.Red).Box(new Vector3(0.1f, 1.15f, 0.5f), new Vector3(0.54f, 0.07f, 0.74f), C.White)
                .Ball(new Vector3(-0.2f, 0.93f, -0.4f), 0.14f, C.Green).Rod(new Vector3(0.2f, 0.85f, -0.3f), new Vector3(0.2f, 1.15f, -0.3f), 0.05f, C.Rust).Put(Root, "picnic", false);
        }

        void Fire(WildMesh m, Thing q)
        {
            for (int k = 0; k < 9; k++)
                m.Crag(new Vector3(Mathf.Cos(k * 0.7f) * 0.8f, 0, Mathf.Sin(k * 0.7f) * 0.8f), 0.22f, 0.2f, 0.32f, k * 40f, k, S.Rock, 6, 0.6f);
            for (int k = 0; k < 5; k++)
                m.Limb(new Vector3(Mathf.Cos(k * 1.26f) * 0.55f, 0.05f, Mathf.Sin(k * 1.26f) * 0.55f), new Vector3(0, 0.6f, 0), 0.09f, 0.06f, S.Bark, 6, k);
            foreach (float a in new[] { 0.4f, 2.4f, 4.6f })   // (logs to sit on)
            {
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.4f;
                var d = new Vector3(-o.z, 0, o.x) * 0.42f;
                m.Limb(o - d + Vector3.up * 0.25f, o + d + Vector3.up * 0.25f, 0.27f, 0.25f, S.Bark, 8, 3, 0.1f, true, 0.4f, 0.7f);
            }
            var flame = new RockMesh();
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.26f;
                flame.Blob(new Vector3(Mathf.Cos(a) * 0.16f, 0.45f + 0.12f * (k % 2), Mathf.Sin(a) * 0.16f), 0.2f + 0.04f * (k % 3));
            }
            _fire = flame.Commit(Root, "fire", Mats.Glowing(new Color(1f, 0.5f, 0.1f), new Color(4.5f, 1.5f, 0.25f), "park_fire"), false)?.transform;
            if (_fire != null)
                _fire.localPosition = U(q.P, Lie(q.P));
        }

        static readonly C[] CarPaint = { C.Teal, C.Orange, C.Cream, C.Wine, C.Blue, C.Gold, C.Red, C.White, C.Green, C.Beige };

        /// <summary>A family wagon of no make at all, boxy and overloaded.</summary>
        void Car(Vector3 at, Quaternion rot, int k)
        {
            var p = CarPaint[k % CarPaint.Length];
            var m = new ToyMesh();
            m.Box(new Vector3(0, 0.72f, 0), new Vector3(1.9f, 0.62f, 4.4f), p).Box(new Vector3(0, 1.3f, -0.45f), new Vector3(1.62f, 0.62f, 2.7f), C.Glass).Box(new Vector3(0, 1.64f, -0.45f), new Vector3(1.7f, 0.1f, 2.75f), p);
            foreach (float x in new[] { -0.8f, 0.8f })
            {
                foreach (float z in new[] { -1.75f, -0.5f, 0.85f })
                    m.Box(new Vector3(x, 1.3f, z), new Vector3(0.1f, 0.64f, 0.14f), p);
                foreach (float z in new[] { -1.4f, 1.4f })
                    m.Rod(new Vector3(x * 1.08f - 0.13f, 0.38f, z), new Vector3(x * 1.08f + 0.13f, 0.38f, z), 0.4f, C.Black, 14).Rod(new Vector3(x * 1.08f - 0.15f, 0.38f, z), new Vector3(x * 1.08f + 0.15f, 0.38f, z), 0.2f, C.Silver, 10);
                m.Ball(new Vector3(x * 0.85f, 0.78f, 2.17f), 0.17f, C.Lamp).Box(new Vector3(x * 0.95f, 0.8f, -2.2f), new Vector3(0.24f, 0.24f, 0.06f), C.TailLamp).Box(new Vector3(x * 1.2f, 0.72f, 0), new Vector3(0.03f, 0.16f, 4.1f), k % 2 == 0 ? C.Brown : C.Silver);
            }
            foreach (float z in new[] { -2.25f, 2.25f })
                m.Box(new Vector3(0, 0.48f, z), new Vector3(1.95f, 0.18f, 0.14f), C.Silver);
            // the roof rack: bags, a canoe
            if (k % 3 == 0)
                m.Lathe(new Vector3(0, 1.95f, -2.6f), C.Wine, new[] { (0f, 0f), (0.32f, 0.8f), (0.42f, 2.1f), (0.32f, 3.4f), (0f, 4.2f) }, 8, Quaternion.Euler(90, 0, 0), 0.6f);
            else
                m.Box(new Vector3(-0.25f, 1.9f, -0.9f), new Vector3(0.9f, 0.45f, 0.9f), C.Tan).Box(new Vector3(0.35f, 1.86f, 0.1f), new Vector3(0.7f, 0.36f, 0.7f), C.Navy).Box(new Vector3(-0.35f, 1.84f, 0.15f), new Vector3(0.5f, 0.3f, 0.6f), C.Red);
            var g = m.Put(Root, "car");
            if (g != null)
            {
                g.localPosition = at;
                g.localRotation = rot;
            }
        }

        /// <summary>A motorhome, nose along +z, its middle at `at`.</summary>
        Transform? Camper(Transform parent, Vector3 at, Quaternion rot, float len, C stripe)
        {
            var m = new ToyMesh();
            float h = len * 0.5f;
            m.Box(new Vector3(0, 1.75f, -0.7f), new Vector3(2.4f, 2.3f, len - 1.4f), C.Cream).Box(new Vector3(0, 2.5f, h - 0.75f), new Vector3(2.4f, 0.85f, 1.5f), C.Cream).Box(new Vector3(0, 1.1f, h - 0.6f), new Vector3(2.2f, 1.0f, 1.2f), C.Cream).Box(new Vector3(0, 1.8f, h - 0.75f), new Vector3(2.1f, 0.62f, 1.3f), C.Glass);
            m.Box(new Vector3(0, 1.35f, -0.7f), new Vector3(2.44f, 0.3f, len - 1.36f), stripe).Box(new Vector3(0, 1.68f, -0.7f), new Vector3(2.44f, 0.1f, len - 1.36f), C.Orange);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(new Vector3(x * 1.2f, 2.25f, -h + 1.6f), new Vector3(0.06f, 0.6f, 1.2f), C.Glass).Box(new Vector3(x * 1.2f, 2.25f, 0.6f), new Vector3(0.06f, 0.6f, 1.0f), C.Glass);
                foreach (float z in new[] { -h + 1.3f, h - 1.0f })
                    m.Rod(new Vector3(x * 1.08f - 0.15f, 0.45f, z), new Vector3(x * 1.08f + 0.15f, 0.45f, z), 0.46f, C.Black, 14).Rod(new Vector3(x * 1.08f - 0.17f, 0.45f, z), new Vector3(x * 1.08f + 0.17f, 0.45f, z), 0.22f, C.Silver, 10);
                m.Ball(new Vector3(x * 0.8f, 1.05f, h), 0.17f, C.Lamp).Box(new Vector3(x * 0.95f, 1.0f, -h + 0.0f), new Vector3(0.28f, 0.3f, 0.08f), C.TailLamp);
            }
            m.Box(new Vector3(0, 2.2f, -h), new Vector3(1.4f, 0.7f, 0.06f), C.Glass).Rod(new Vector3(0, 1.25f, -h - 0.25f), new Vector3(0, 1.25f, -h - 0.02f), 0.5f, C.Black, 14).Box(new Vector3(0.3f, 3.0f, -0.6f), new Vector3(1.0f, 0.25f, 0.8f), C.Silver);
            var g = m.Put(parent, "motorhome");
            if (g != null)
            {
                g.localPosition = at;
                g.localRotation = rot;
            }
            return g;
        }
    }
}
