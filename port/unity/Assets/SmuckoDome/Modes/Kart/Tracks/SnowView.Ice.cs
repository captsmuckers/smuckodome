using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The glacier: one white hump over Core's ice tunnel and ice hall, and the two of them inside it, vaulted, on the road's own
    /// climb. A shell's wall and roof are one skin, solid from inside, with blocks behind the walls. What the ice took is behind
    /// clear panes in the outer wall: two mammoths, and a longship with its crew.
    /// </summary>
    public sealed partial class SnowView
    {
        /// <summary>How far past a shell's wall the glacier goes, and over its roof.</summary>
        const double Thick = 15.0, Over = 5.0;

        KartShell Shell(string id) => T.Shells.Find(s => s.Id == id)!;

        bool InIce(Vec2 p)
        {
            foreach (var sh in T.Shells)
                if (sh.Id != "cable_station" && Near(sh, p, out double d, out _) && d < sh.HalfW)
                    return true;
            return false;
        }

        bool OffIce(Vec2 p) => T.Shells.TrueForAll(sh => Seen(sh, p).D > sh.HalfW + Thick + 2.0);

        /// <summary>How far p is from the shell's middle line, and where along the lap; false when it's beyond its ends.</summary>
        bool Near(KartShell sh, Vec2 p, out double d, out double s)
        {
            var r = Seen(sh, p);
            d = r.D;
            s = r.S;
            return r.Past <= 0.01;
        }

        /// <summary>p from the shell's middle line: how far off it, where along the lap, and how far beyond its ends.</summary>
        (double D, double S, double Past) Seen(KartShell sh, Vec2 p)
        {
            double near = 1e9, d = 1e9, s = 0.0, past = 0.0;
            for (int i = 0; i < Wp.Count; i++)
            {
                if (T.Cum[i + 1] <= sh.S0 + 0.01 || T.Cum[i] >= sh.S1 - 0.01)
                    continue;
                double a = Math.Max(sh.S0, T.Cum[i]), b = Math.Min(sh.S1, T.Cum[i + 1]);
                Vec2 pa = T.AtLap(a), pb = T.AtLap(b - 0.001);
                var r = Seg(p, pa, pb);
                if (r.D >= near)
                    continue;
                near = d = r.D;
                s = a + (b - a) * r.T;
                var way = Vec2.Normalize(pb - pa);
                past = a == sh.S0 && r.T <= 0.0 ? -Vec2.Dot(p - pa, way) : b == sh.S1 && r.T >= 1.0 ? Vec2.Dot(p - pb, way) : 0.0;
                if (past > 0.0)
                    d = Math.Abs((p.X - pa.X) * way.Y - (p.Y - pa.Y) * way.X);
            }
            return (d, s, past);
        }

        /// <summary>The glacier's surface over p; -100 where there's none. The hall's hump comes down over what it opens into.</summary>
        double IceTop(Vec2 p)
        {
            const double Slope = 17.0;
            double y = -100.0;
            foreach (var sh in T.Shells)
            {
                if (sh.Id == "cable_station")
                    continue;
                var (d, s, past) = Seen(sh, p);
                bool hall = sh.Id == "ice_hall";
                if (past > Slope)
                    continue;
                bool toe = !hall && past > 0.01;
                if (toe && (s > sh.S0 + 1.0 || d < sh.HalfW + 5.0 || RoadDist(p) < 15.0))
                    continue;   // (the way in stays open; beside it the glacier's toes run out into the snow)
                var next = Shell(s < (sh.S0 + sh.S1) * 0.5 ? "ice_tunnel" : "cable_station");
                double f = ManorMotion.Smooth(0.0, Slope, past), half = toe ? sh.HalfW + Thick : GdMath.Lerp(sh.HalfW + Thick, next.HalfW + 5.0, f), high = toe ? GdMath.Lerp(sh.High + Over, -3.0, f) : GdMath.Lerp(sh.High + Over, next.High + 3.0, f), k = d / half;
                if (k < 1.0)
                    y = Math.Max(y, N.Land.ProfAt(s) - 24.0 + (high + 24.0) * Math.Pow(1.0 - Math.Pow(k, 2.6), 1.0 / 2.6));
            }
            return y;
        }

        /// <summary>A point of the shell's vault: f 0..1 along it, a 0..1 from the left wall's foot over the roof to the right one's; grow:
        /// metres further out. The walls stand on Core's own mitred lines, so nothing crosses in the bend.</summary>
        sealed class Vault
        {
            public readonly KartShell Sh;
            public readonly List<Vec2> C, Lft, Rgt;
            public readonly List<double> S = new List<double>();
            readonly Func<double, double> _road;

            public Vault(KartTrack t, KartShell sh, Func<double, double> road)
            {
                Sh = sh;
                _road = road;
                List<Vec2> Cut(List<Vec2> l)
                {
                    var o = new List<Vec2> { l[0] };
                    for (int i = 0; i < l.Count - 1; i++)
                    {
                        int n = Math.Max(1, (int)Math.Round((ends[i + 1] - ends[i]) / 2.2));
                        for (int k = 1; k <= n; k++)
                            o.Add(Vec2.Lerp(l[i], l[i + 1], (float)k / n));
                    }
                    return o;
                }
                ends = new List<double> { sh.S0 };
                for (int i = 0; i < t.Wp.Count; i++)
                    if (t.Cum[i] > sh.S0 + 0.01 && t.Cum[i] < sh.S1 - 0.01)
                        ends.Add(t.Cum[i]);
                ends.Add(sh.S1);
                C = Cut(t.Offset(sh.S0, sh.S1, 0.0));
                Lft = Cut(t.Offset(sh.S0, sh.S1, -sh.HalfW));
                Rgt = Cut(t.Offset(sh.S0, sh.S1, sh.HalfW));
                S.Add(sh.S0);
                for (int i = 0; i < ends.Count - 1; i++)
                {
                    int n = Math.Max(1, (int)Math.Round((ends[i + 1] - ends[i]) / 2.2));
                    for (int k = 1; k <= n; k++)
                        S.Add(ends[i] + (ends[i + 1] - ends[i]) * k / n);
                }
            }

            readonly List<double> ends;

            /// <summary>Across and up of a (0..1): straight walls, a round roof; below 0.08 and over 0.92 it goes down under the ground.</summary>
            public static (float X, float Y) Arch(float a)
            {
                float t = Mathf.Clamp01((a - 0.08f) / 0.84f) * Mathf.PI, c = Mathf.Cos(t), s = Mathf.Sin(t);
                return (-Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.62f), Mathf.Pow(Mathf.Max(0f, s), 0.8f));
            }

            public Vector3 At(int i, float a, float grow = 0f)
            {
                var (x, y) = Arch(a);
                var side = x < 0f ? Lft[i] : Rgt[i];
                var o = Vec2.Lerp(C[i], side, Mathf.Abs(x));
                if (grow != 0f)
                {
                    var d = side - C[i];
                    o += Vec2.Normalize(d) * (grow * Mathf.Abs(x));
                }
                double foot = a < 0.08f ? -14.0 * (1.0 - a / 0.08f) : a > 0.92f ? -14.0 * (1.0 - (1.0 - a) / 0.08f) : 0.0;
                return U(o, _road(S[i]) + foot + y * (Sh.High + 0.4 + grow));
            }

            public Vector3 Heart(int i) => U(C[i], _road(S[i]) + Sh.High * 0.4);
        }

        Vault _tunnel = null!, _hall = null!, _station = null!;

        void IceSolid()
        {
            _tunnel = new Vault(T, Shell("ice_tunnel"), N.Land.ProfAt);
            _hall = new Vault(T, Shell("ice_hall"), N.Land.ProfAt);
            _station = new Vault(T, Shell("cable_station"), N.Land.ProfAt);
            foreach (var v in new[] { _tunnel, _hall, _station })
            {
                const int Na = 20;
                var m = new RockMesh();
                for (int i = 0; i < v.C.Count - 1; i++)
                    for (int k = 0; k < Na; k++)
                    {
                        float a = (float)k / Na, b = (k + 1f) / Na;
                        Vector3 p = v.At(i, a), q = v.At(i + 1, a), r = v.At(i + 1, b), s = v.At(i, b);
                        m.Quad(p, q, r, s, v.Heart(i) - (p + r) * 0.5f);
                    }
                // the hall's two ends, round the way in and the way out
                if (v == _hall)
                {
                    End(m, v, 0, _tunnel, _tunnel.C.Count - 1, true);
                    End(m, v, v.C.Count - 1, _station, 0, true);
                    Neck(m);
                }
                var g = new GameObject("shell " + v.Sh.Id);
                g.transform.SetParent(Root, false);
                g.AddComponent<MeshCollider>().sharedMesh = m.ToMesh("shell " + v.Sh.Id);
                // blocks behind the walls: a skin alone lets a fast kart through
                foreach (var (wall, side) in new[] { (v.Lft, -1f), (v.Rgt, 1f) })
                    for (int i = 0; i < wall.Count - 1; i++)
                    {
                        float len = Vec2.Distance(wall[i], wall[i + 1]);
                        if (len < 0.05f)
                            continue;
                        var d = Vec2.Normalize(wall[i + 1] - wall[i]);
                        Collider(V3(2.4, 14, len + 0.3), W3((wall[i] + wall[i + 1]) * 0.5f + new Vec2(-d.Y, d.X) * (side * 1.6f), N.Land.ProfAt(v.S[i]) + 1.0), YawDeg(d));
                    }
            }
        }

        /// <summary>From the hall's end wall to the station's front: the station's own shape, in ice.</summary>
        void Neck(RockMesh m)
        {
            const int Na = 40, i = 0;
            int last = _hall.C.Count - 1;
            var off = U(_hall.C[last]) - U(_station.C[0]);
            off.y = (float)(N.Land.ProfAt(_hall.S[last]) - N.Land.ProfAt(_station.S[0]));
            for (int k = 0; k < Na; k++)
            {
                Vector3 a = _station.At(i, (float)k / Na), b = _station.At(i, (k + 1f) / Na);
                m.Quad(a, b, b + off, a + off, _station.Heart(i) - (a + b) * 0.5f, 31f);
            }
        }

        /// <summary>The way in, as ice breaks: seracs leaning together round the mouth, a fringe of icicles, drifts over its foot.</summary>
        void Mouth()
        {
            var ice = new RockMesh();
            var snow = new WildMesh();
            var fwd = -(U(Going(_tunnel.Sh.S0 + 0.7)) - U(Vec2.Zero));
            var flat = V(fwd.x, -fwd.z);
            void Serac(Vec2 p, double foot, float r, float high, int k)
            {
                if (RoadDist(p) < 8.4 + r)
                    return;
                ice.Butte(U(p, foot), r, r * (0.7f + 0.4f * Hs(k, 1, 8401)), high, k * 37f, k, 5 + k % 3, 0.35f + 0.35f * Hs(k, 2, 8401));
                snow.Blob(U(p, foot + high - 0.25), new Vector3(r * 0.62f, 0.45f + 0.1f * r, r * 0.55f), S.Snow, k, 0.2f, 0.7f, 1f);
            }
            var side = new Vec2(-flat.Y, flat.X);
            var c = _tunnel.C[0];
            for (int k = 0; k < 64; k++)
            {
                float s = k % 2 == 0 ? -1f : 1f, u = Hs(k, 3, 8401), w = Hs(k, 4, 8401);
                var p = c + side * (s * (10.6f + 17f * u)) + flat * (15f * w * w - 1.5f);
                double top = Math.Max(IceTop(p), Lie(p));
                Serac(p, Math.Min(top, Lie(p)) - 1.5, 1.2f + 2.2f * Hs(k, 5, 8401), (float)(top - Math.Min(top, Lie(p))) + 1.5f + (9.5f - 0.3f * 17f * u) * (0.35f + 0.65f * Hs(k, 6, 8401)) * (1f - 0.55f * w), k);
            }
            for (int k = 0; k < 26; k++)   // (over the arch: blocks about to come down, ragged against the sky)
            {
                float a = Mathf.Lerp(0.14f, 0.86f, (k + 0.6f * Hs(k, 7, 8401)) / 26f), r = 1.1f + 1.5f * Hs(k, 8, 8401);
                var o = _tunnel.At(0, a, 2.2f + 3.5f * Hs(k, 9, 8401)) + fwd * (0.5f - 1.4f * Hs(k, 10, 8401));
                float high = 2.5f + 4.5f * Hs(k, 11, 8401);
                ice.Butte(o, r, r * 0.8f, high, k * 61f, k + 70, 5 + k % 3, 0.4f);
                snow.Blob(o + Vector3.up * (high - 0.2f), new Vector3(r * 0.6f, 0.5f, r * 0.55f), S.Snow, k, 0.2f, 0.7f, 1f);
            }
            for (int k = 0; k < 74; k++)
            {
                float a = Mathf.Lerp(0.12f, 0.88f, Hs(k, 12, 8401)), y = Vault.Arch(a).Y;
                float len = (0.7f + 3.1f * Hs(k, 13, 8401) * Hs(k, 14, 8401)) * y;
                ice.Spike(_tunnel.At(0, a, 0.35f) + fwd * (0.2f + 0.9f * Hs(k, 15, 8401)), 0.1f + len * 0.1f, len, k, 6);
            }
            for (int k = 0; k < 54; k++)   // (drifts: over every foot of it)
            {
                float s = k % 2 == 0 ? -1f : 1f, r = 1.8f + 2.8f * Hs(k, 16, 8401);
                var p = c + side * (s * (11.5f + 19f * Hs(k, 17, 8401))) + flat * (-2f + 21f * Hs(k, 18, 8401));
                if (RoadDist(p) > 7.6 + r * 1.3)
                    snow.Blob(L(p, -0.3), new Vector3(r * 1.35f, r * 0.55f, r * 1.1f), S.Snow, k, 0.14f, 0.6f, 1f, null, 11, 6);
            }
            ice.Commit(Root, "seracs", _ice);
            snow.Commit(Root, "drifts on the snout", true);
        }

        /// <summary>The wall between two mouths at one place: from v's own vault in to the smaller one's, both faces.</summary>
        static void End(RockMesh m, Vault v, int i, Vault small, int j, bool both, float grow = 0f)
        {
            const int Na = 40;
            // (the small mouth's shape, moved along to where v ends)
            var move = (v.C[i] - small.C[j]);
            for (int k = 0; k < Na; k++)
            {
                float a = (float)k / Na, b = (k + 1f) / Na;
                var off = U(move) - U(Vec2.Zero);
                Vector3 p = v.At(i, a, grow), q = v.At(i, b, grow), r = small.At(j, b) + off, s = small.At(j, a) + off, n = v.Heart(Math.Min(v.C.Count - 1, i + 1)) - v.Heart(Math.Max(0, i - 1));
                m.Quad(p, q, r, s, n);
                if (both)
                    m.Quad(p, q, r, s, -n);
            }
        }

        // ------------------------------------------------------------------ how it looks

        /// <summary>The panes in the hall's outer wall: where (0..1 along it), how long, how high, how deep behind.</summary>
        static readonly (float F, float Half, float High, float Deep)[] Panes = { (0.2f, 5.5f, 8.5f, 8f), (0.5f, 14f, 13f, 9f), (0.8f, 5.5f, 8.5f, 8f) };

        void IceLooks()
        {
            // the glacier from outside: snow on top, blue where it breaks
            const float G = 2.5f;
            const int Nx = 64, Nz = 60;
            var org = V(-8, -176);
            var top = new double[Nx, Nz];
            for (int j = 0; j < Nz; j++)
                for (int i = 0; i < Nx; i++)
                    top[i, j] = IceTop(org + V(i * G, j * G));
            Vec2 At(int i, int j) => org + V(i * G, j * G);
            Sheet("glacier", Nx, Nz, At, p => Math.Max(IceTop(p), N.Land.At(p) - 4.0) + 0.9 * Noise(p, 5f, 8101), (p, y, flat) =>
                Color.Lerp(new Color(0.34f, 0.7f, 0.95f) * (0.8f + 0.4f * Noise(p, 4f, 8102)), Color.white, Soft(0.45, 0.72, flat)), 7f, 1.6f,
                (i, j) =>
                {
                    int none = 0;
                    for (int q = 0; q < 4; q++)
                    {
                        int x = i + q % 2, y = j + q / 2;
                        if (top[x, y] > -50.0)
                            continue;
                        none++;
                        // (not across the way in, nor the way out)
                        foreach (var sh in new[] { _tunnel.Sh, _station.Sh })
                        {
                            var (d, s, past) = Seen(sh, At(x, y));
                            if (d < sh.HalfW + (sh == _tunnel.Sh ? Thick + 3.0 : 4.0) && (sh == _tunnel.Sh ? past > 0.01 && s < sh.S0 + 1.0 : past < 0.01 || s > sh.S0 + 1.0))
                                return true;
                        }
                    }
                    return none == 4;
                }, _snow, true);
            var skin = new RockMesh();
            Skin(skin, _tunnel, 1.0f, null);
            Skin(skin, _hall, 2.2f, Panes);
            // (out of the hall to the station: still in the ice)
            Neck(skin);
            End(skin, _hall, 0, _tunnel, _tunnel.C.Count - 1, true, 3f);
            End(skin, _hall, _hall.C.Count - 1, _station, 0, true, 3f);
            // the snout: a broken blue cliff over the way in, only as deep as the seracs hide
            for (int k = 0; k < 40; k++)
            {
                float a = k / 40f, b = (k + 1) / 40f;
                Vector3 P(float x, float g) => _tunnel.At(0, x, g);
                Vector3 n = _tunnel.Heart(0) - _tunnel.Heart(1);
                skin.Quad(P(a, 0f), P(b, 0f), P(b, 5.5f), P(a, 5.5f), n, 27f);
            }
            // (no sun gets in but through the ice itself)
            var shell = skin.Commit(Root, "ice", _ice, true);
            if (shell != null)
                shell.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            Mouth();
            Crack();
            Icicles();
            Behind();
        }

        /// <summary>A vault's inside: facets pushed out by up to `rough`, and out of the way where there's a pane.</summary>
        void Skin(RockMesh m, Vault v, float rough, (float F, float Half, float High, float Deep)[]? panes)
        {
            const int Na = 34;
            int n = v.C.Count;
            float len = (float)(v.Sh.S1 - v.Sh.S0);
            bool Pane(int i, float a)
            {
                if (panes == null || a < 0.5f)
                    return false;
                float s = (float)(v.S[i] - v.Sh.S0), up = Vault.Arch(a).Y * (float)v.Sh.High;
                foreach (var p in panes)
                    if (Mathf.Pow(Mathf.Abs(s - p.F * len) / p.Half, 2.4f) + Mathf.Pow(up / p.High, 2.4f) < 1f)
                        return true;
                return false;
            }
            Vector3 P(int i, int k)
            {
                float a = (float)k / Na;
                float g = i == 0 || i == n - 1 ? 0f : rough * Hs(i, k, 8111);
                return v.At(i, a, g);
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < Na; k++)
                {
                    Vector3 a = P(i, k), b = P(i + 1, k), c = P(i + 1, k + 1), d = P(i, k + 1), h = v.Heart(i);
                    // (two halves, each there or not: a pane's edge is cut slantwise, not in steps)
                    bool p00 = Pane(i, (float)k / Na), p10 = Pane(i + 1, (float)k / Na), p11 = Pane(i + 1, (k + 1f) / Na), p01 = Pane(i, (k + 1f) / Na);
                    if (!(p00 || p10 || p11 || p01))
                        m.Quad(a, b, c, d, h - (a + c) * 0.5f, 31f);
                    else if (p00 == p11)
                    {
                        if (!(p00 && p10) && !(p10 && p11) && !p00) m.Tri(a, b, c, h - b, 31f);
                        if (!(p00 && p01) && !(p01 && p11) && !p00) m.Tri(a, c, d, h - d, 31f);
                    }
                    else
                    {
                        if (!p00 || !p10 && !p01) { if (!p00) m.Tri(a, b, d, h - a, 31f); }
                        if (!p11 || !p10 && !p01) { if (!p11) m.Tri(b, c, d, h - c, 31f); }
                    }
                }
        }

        /// <summary>The crack in the hall's roof: daylight in it, and shafts of it coming down.</summary>
        void Crack()
        {
            var m = new RockMesh();
            int n = _hall.C.Count;
            for (int i = n / 6; i < n * 5 / 6; i++)
            {
                float Wd(int k) => (0.006f + 0.026f * Hs(k, 1, 8121)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01((k - n / 6f) / (n * 4f / 6f))) + 0.001f;
                float Mid(int k) => 0.53f + 0.03f * Mathf.Sin(k * 0.55f) + 0.012f * Hs(k, 2, 8121);
                float w0 = Wd(i), w1 = Wd(i + 1), a0 = Mid(i), a1 = Mid(i + 1);
                Vector3 a = _hall.At(i, a0 - w0, -0.4f), b = _hall.At(i + 1, a1 - w1, -0.4f), c = _hall.At(i + 1, a1 + w1, -0.4f), d = _hall.At(i, a0 + w0, -0.4f);
                m.Quad(a, b, c, d, Vector3.down);
                if (i % 4 == 2)
                    Beam((a + c) * 0.5f, _hall.At(i, 0.42f + 0.2f * Hs(i, 3, 8121)).WithY((float)Lie(_hall.C[i])) + Vector3.right * (4f * (Hs(i, 4, 8121) - 0.5f)), 1.6f + 1.4f * Hs(i, 5, 8121));
            }
            m.Commit(Root, "crack", _white, false);
        }

        Material? _beam;

        void Beam(Vector3 top, Vector3 foot, float w)
        {
            if (_beam == null)
            {
                const int Wd = 64, Hd = 128;
                var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
                {
                    Pics.Rows(Hd, y =>
                    {
                        for (int x = 0; x < Wd; x++)
                        {
                            float u = Mathf.Abs((x + 0.5f) / Wd * 2f - 1f), a = Mathf.Pow(Mathf.Clamp01(1f - u), 1.6f) * Mathf.SmoothStep(0f, 1f, y / (Hd * 0.6f)) * 0.8f;
                            px[y * Wd + x] = new Color(a, a, a, a);
                        }
                    });
                });
                _beam = Mats.Unlit(new Color(1.1f, 1.5f, 1.7f, 0.9f), "snow_beam", true, true);
                _beam.SetTexture("_BaseMap", Picture_("snow_beam", Wd, Hd, sheet, true));
            }
            var m = new RockMesh();
            var d = (top - foot).normalized;
            Vector3 a0 = Vector3.Cross(d, Vector3.forward).normalized, b0 = Vector3.Cross(d, a0).normalized;
            for (int k = 0; k < 4; k++)
            {
                float t = k * Mathf.PI / 4f;
                var s = (a0 * Mathf.Cos(t) + b0 * Mathf.Sin(t)) * w;
                int v = m.Vertex(foot - s * 1.4f, Vector3.up, new Vector2(0, 0), 1f);
                m.Vertex(foot + s * 1.4f, Vector3.up, new Vector2(1, 0), 1f);
                m.Vertex(top + s, Vector3.up, new Vector2(1, 1), 1f);
                m.Vertex(top - s, Vector3.up, new Vector2(0, 1), 1f);
                m.Index(v, v + 1, v + 2);
                m.Index(v, v + 2, v + 3);
            }
            m.Commit(Root, "shaft of light", _beam, false);
        }

        void Icicles()
        {
            var m = new RockMesh();
            foreach (var (v, many, big) in new[] { (_tunnel, 60, 1.4f), (_hall, 190, 4.2f) })
                for (int k = 0; k < many; k++)
                {
                    int i = 1 + (int)(Hs(k, 1, 8131) * (v.C.Count - 2));
                    float a = 0.26f + 0.48f * Hs(k, 2, 8131), h = big * (0.35f + 0.65f * Hs(k, 3, 8131));
                    m.Spike(v.At(i, a, 0.6f), 0.1f + h * 0.085f, h, k, 6);
                }
            m.Commit(Root, "icicles", _ice, false);
        }

        /// <summary>What's in the wall: a bright blue cave behind each pane, what stands in it, the pane over it.</summary>
        void Behind()
        {
            var back = new RockMesh();
            var pane = new RockMesh();
            var deep = Mats.Glowing(new Color(0.4f, 0.6f, 0.7f), new Color(1.7f, 2.2f, 2.3f), "snow_deep_ice");
            deep.SetTexture("_BaseMap", IcePic());
            deep.SetTexture("_EmissionMap", deep.GetTexture("_BaseMap"));
            var clear = Mats.Lit(new Color(0.75f, 0.97f, 1f, 0.42f), "snow_pane");
            clear.SetTexture("_BaseMap", IcePic());
            clear.SetFloat("_Smoothness", 0.96f);
            var things = new WildMesh();
            int n = _hall.C.Count;
            float len = (float)(_hall.Sh.S1 - _hall.Sh.S0);
            for (int q = 0; q < Panes.Length; q++)
            {
                var w = Panes[q];
                int i0 = n, i1 = 0, im = 0;
                float best = 1e9f;
                for (int i = 0; i < n; i++)
                {
                    float s = (float)(_hall.S[i] - _hall.Sh.S0);
                    if (Mathf.Abs(s - w.F * len) < w.Half) { i0 = Math.Min(i0, i); i1 = Math.Max(i1, i); }
                    if (Mathf.Abs(s - w.F * len) < best) { best = Mathf.Abs(s - w.F * len); im = i; }
                }
                i1 = Math.Min(n - 1, i1 + 1);
                Vec2 Out(int i, double d) => _hall.Rgt[i] + Vec2.Normalize(_hall.Rgt[i] - _hall.C[i]) * (float)d;
                double y0 = N.Land.ProfAt(_hall.S[i0]) - 1.0, y1 = N.Land.ProfAt(_hall.S[i1]) + w.High + 1.5;
                for (int i = i0; i < i1; i++)
                {
                    back.Quad(U(Out(i, w.Deep), y0), U(Out(i + 1, w.Deep), y0), U(Out(i + 1, w.Deep), y1), U(Out(i, w.Deep), y1), _hall.Heart(i) - U(Out(i, w.Deep), y0), 34f);
                    back.Quad(U(Out(i, -0.5), y0), U(Out(i + 1, -0.5), y0), U(Out(i + 1, w.Deep), y0), U(Out(i, w.Deep), y0), Vector3.up);
                    back.Quad(U(Out(i, 2.4), y1), U(Out(i + 1, 2.4), y1), U(Out(i + 1, w.Deep), y1), U(Out(i, w.Deep), y1), Vector3.down);
                }
                foreach (var (i, s) in new[] { (i0, 1f), (i1, -1f) })
                    back.Quad(U(Out(i, 2.4), y0), U(Out(i, w.Deep), y0), U(Out(i, w.Deep), y1), U(Out(i, 2.4), y1), (U(Going(_hall.S[i])) - U(Vec2.Zero)) * s);
                // (it stands across the wall itself: its head, or its bow, out in the hall, the rest of it still in the ice)
                things.At = Matrix4x4.TRS(U(Out(im, q == 1 ? 2.2 : 2.1), N.Land.ProfAt(_hall.S[im]) + (q == 1 ? 0.8 : 0.0)),
                    Along(Going(_hall.S[im]) * (q == 2 ? -1f : 1f)) * Quaternion.Euler(q == 1 ? 6f : 0f, (q == 2 ? 1f : -1f) * (q == 1 ? 24f : 62f), q == 1 ? 9f : 3f), Vector3.one * (q == 1 ? 1.12f : 1.6f));
                Crusted(i0, i1, w, q);
                if (q == 1)
                    Longship(things);
                else
                    Mammoth(things);
            }
            back.Commit(Root, "deep ice", deep, false);
            Put(Root, "frozen", things, Bright(2.8f), false);
            Window(pane);
            pane.Commit(Root, "panes", clear, false);
        }

        /// <summary>Clear ice where the wall's own isn't: the same facets, so it's all one face, and seen through only just.</summary>
        void Window(RockMesh m)
        {
            const int Na = 34;
            int n = _hall.C.Count;
            float len = (float)(_hall.Sh.S1 - _hall.Sh.S0);
            for (int i = 0; i < n - 1; i++)
                for (int k = Na / 2; k < Na; k++)
                {
                    float up = Vault.Arch((k + 0.5f) / Na).Y * (float)_hall.Sh.High, s = (float)(_hall.S[i] - _hall.Sh.S0);
                    if (!Array.Exists(Panes, p => Mathf.Abs(s - p.F * len) < p.Half + 2f && up < p.High + 2f))
                        continue;
                    Vector3 P(int x, int y) => _hall.At(x, (float)y / Na, 0.12f + 2.2f * Hs(x, y, 8111) * (x == 0 || x == n - 1 ? 0f : 1f));
                    Vector3 a = P(i, k), b = P(i + 1, k), c = P(i + 1, k + 1), d = P(i, k + 1);
                    m.Quad(a, b, c, d, _hall.Heart(i) - (a + c) * 0.5f, 12f);
                }
        }

        readonly List<(Transform T, Vector3 Mid, float R)> _shards = new List<(Transform, Vector3, float)>();

        void ShardFrame()
        {
            foreach (var (t, mid, r) in _shards)
            {
                float k = Mathf.Max(0.001f, SoftPuff.Near(Root.TransformPoint(t.localPosition + mid), r));
                if (Mathf.Abs(t.localScale.x - k) > 0.001f)
                    t.localScale = Vector3.one * k;
            }
        }

        /// <summary>Where it comes out of the wall: shards and lumps of ice grown over it, thickest at its foot.</summary>
        void Crusted(int i0, int i1, (float F, float Half, float High, float Deep) w, int q)
        {
            for (int k = 0; k < (q == 1 ? 74 : 46); k++)
            {
                float f = Hs(k, q, 8411), x = Mathf.Lerp(i0, i1, f), up = Hs(k, q + 5, 8411);
                int i = Mathf.Clamp((int)x, 0, _hall.C.Count - 2);
                var p = Vec2.Lerp(_hall.Rgt[i], _hall.Rgt[i + 1], x - i);
                var into = Vec2.Normalize(_hall.C[i] - _hall.Rgt[i]);
                bool foot = k % 3 != 0;
                float r = foot ? (q == 1 ? 0.7f + 1.5f * Hs(k, q + 9, 8411) : 0.5f + 0.8f * Hs(k, q + 9, 8411)) : 0.5f + 0.6f * Hs(k, q + 9, 8411);
                double y = N.Land.ProfAt(_hall.S[i]);
                var m = new RockMesh();
                float high = foot ? 1.4f + r * (0.8f + 1.6f * Hs(k, q + 17, 8411)) : 1.2f + 2.6f * r;
                Vector3 at = foot ? U(p + into * (0.4f + 2.4f * Hs(k, q + 13, 8411)), y - 1.0) : U(p + into * (0.5f + 1.2f * up), y + w.High * (0.62f + 0.3f * up));
                if (foot)
                    m.Butte(Vector3.zero, r, r * 0.8f, high, k * 53f, k, 5 + k % 3, 0.35f);
                else   // (icicles off its brow)
                    m.Spike(Vector3.zero, 0.16f + 0.12f * r, high, k, 6);
                // (each by itself: the camera swings through them behind a kart by the wall, so they shrink away before the lens: ShardFrame)
                if (m.Commit(Root, "crust", _ice, false) is GameObject g)
                {
                    g.transform.localPosition = at;
                    _shards.Add((g.transform, Vector3.up * (foot ? high * 0.5f : -high * 0.5f), Mathf.Max(r, high * 0.5f)));
                }
            }
        }

        /// <summary>A mammoth, 5.5 m long, walking along z (a stand-in: slot frozen_mammoth).</summary>
        static void Mammoth(WildMesh m)
        {
            m.Blob(new Vector3(0, 2.5f, -0.5f), new Vector3(1.15f, 1.35f, 1.9f), S.Russet, 1, 0.16f, 0f, 0.55f, null, 12, 8);
            m.Blob(new Vector3(0, 3.35f, 0.7f), new Vector3(0.95f, 1.0f, 1.0f), S.Russet, 2, 0.16f, 0f, 0.6f, null, 11, 7);
            m.Blob(new Vector3(0, 3.5f, 1.9f), new Vector3(0.75f, 0.95f, 0.75f), S.Russet, 3, 0.14f, 0f, 0.65f, null, 11, 7);
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 == 0 ? -0.62f : 0.62f, z = k < 2 ? 0.75f : -1.6f, st = k == 0 || k == 3 ? 0.35f : -0.2f;
                m.Limb(new Vector3(x, 2.2f, z), new Vector3(x, 0f, z + st), 0.5f, 0.42f, S.Russet, 9, k, 0.1f, true, 0f, 0.4f);
            }
            for (int k = 0; k < 26; k++)   // (its skirt of hair)
            {
                float a = k * Mathf.PI * 2f / 26f;
                var p = new Vector3(1.05f * Mathf.Cos(a), 1.75f, -0.4f + 1.85f * Mathf.Sin(a));
                m.Limb(p + Vector3.up * 0.5f, p + Vector3.down * (0.5f + 0.3f * Hs(k, 1, 8141)), 0.24f, 0.02f, S.Russet, 4, k, 0f, false, 0.35f, 0f);
            }
            Vector3 o = new Vector3(0, 3.1f, 2.5f);
            for (int k = 0; k < 7; k++)   // (its trunk, curling up)
            {
                float f = (k + 1) / 7f;
                var e = new Vector3(0, 3.1f - 2.5f * Mathf.Sin(f * 2.2f) * 0.95f, 2.5f + 1.25f * f);
                m.Limb(o, e, 0.3f - 0.03f * k, 0.27f - 0.03f * k, S.Russet, 7, k, 0f, false, 0.2f, 0.5f);
                o = e;
            }
            foreach (float s in new[] { -1f, 1f })
            {
                o = new Vector3(0.36f * s, 2.95f, 2.35f);
                for (int k = 0; k < 9; k++)
                {
                    float f = (k + 1) / 9f;
                    var e = new Vector3(s * (0.36f + 0.75f * Mathf.Sin(f * 2.7f)), 2.95f - 1.35f * Mathf.Sin(f * 2.6f) + 0.9f * f * f, 2.35f + 2.0f * f);
                    m.Limb(o, e, 0.15f - 0.013f * k, 0.138f - 0.013f * k, S.Snow, 6, k, 0f, k == 8, 0.6f, 1f);
                    o = e;
                }
                m.Blob(new Vector3(0.78f * s, 3.4f, 1.55f), new Vector3(0.12f, 0.5f, 0.36f), S.Russet, 9, 0.1f, 0.1f, 0.4f);
                m.Blob(new Vector3(0.55f * s, 3.7f, 2.35f), Vector3.one * 0.1f, S.Dark, 0, 0f);
            }
        }

        /// <summary>A longship 20 m long down by the bow, its sail still set, six of its crew at the rail with their axes up.</summary>
        static void Longship(WildMesh m)
        {
            var keep = m.At;
            m.At = keep * Matrix4x4.TRS(new Vector3(0, 0.6f, 0), Quaternion.Euler(7f, 0, 5f), Vector3.one);
            const int Nz = 16;
            Vector3 Rib(int k, int r, float s)
            {
                float f = k / (float)Nz * 2f - 1f, w = 2.3f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(f), 2.6f))), a = r / 5f;
                return new Vector3(s * w * Mathf.Sin(a * Mathf.PI * 0.5f), 1.9f * (1f - Mathf.Cos(a * Mathf.PI * 0.5f)) + 2.4f * Mathf.Pow(Mathf.Abs(f), 3.2f), f * 10f);
            }
            for (int k = 0; k < Nz; k++)
                foreach (float s in new[] { -1f, 1f })
                    for (int r = 0; r < 5; r++)
                    {
                        Vector3 a = Rib(k, r, s), b = Rib(k + 1, r, s), c = Rib(k + 1, r + 1, s), d = Rib(k, r + 1, s), n = new Vector3(s, -0.4f, 0);
                        m.Quad(a, b, c, d, n, r % 2 == 0 ? S.Plank : S.Bark, 0.25f, 0.75f).Quad(a, b, c, d, -n, S.Plank, 0.1f, 0.4f);
                    }
            foreach (float e in new[] { -1f, 1f })   // (stem and stern, each curling into a spiral)
            {
                Vector3 o = new Vector3(0, 4.2f, e * 9.9f);
                for (int k = 0; k < 15; k++)
                {
                    float a = k * 0.55f, r = 1.15f - 0.068f * k;
                    var p = new Vector3(0, 6.3f + r * Mathf.Sin(a - 0.3f), e * (10.6f - r * Mathf.Cos(a - 0.3f)));
                    m.Limb(o, p, 0.24f - 0.01f * k, 0.23f - 0.01f * k, S.Plank, 6, k, 0f, k == 14, 0.3f, 0.7f);
                    o = p;
                }
            }
            for (int k = 0; k < 9; k++)
                foreach (float s in new[] { -1f, 1f })
                {
                    var p = Rib(4 + k, 5, s) + new Vector3(0.16f * s, 0.05f, 0);
                    if (4 + k > Nz - 4)
                        continue;
                    m.Limb(p, p + new Vector3(0.09f * s, 0, 0), 0.52f, 0.5f, k % 2 == 0 ? S.Paint : S.Gold, 12, k, 0f, true, 0.4f, 0.8f).Blob(p + new Vector3(0.12f * s, 0, 0), Vector3.one * 0.16f, S.Dark, k, 0f);
                }
            m.Limb(new Vector3(0, 0.3f, 0), new Vector3(0, 10f, 0), 0.2f, 0.14f, S.Bark, 7).Limb(new Vector3(-3.4f, 8.9f, 0), new Vector3(3.4f, 8.9f, 0), 0.12f, 0.12f, S.Bark, 6, 0, 0f, true);
            for (int k = 0; k < 8; k++)   // (the sail, striped and stiff)
                for (int j = 0; j < 4; j++)
                {
                    Vector3 P(int x, int y) => new Vector3(-3.2f + 0.8f * x, 8.8f - 1.35f * y, 0.25f + 1.3f * Mathf.Sin(y / 4f * 2.6f) * Mathf.Sin(Mathf.PI * (x + 0.6f) / 9.2f));
                    m.Quad(P(k, j), P(k + 1, j), P(k + 1, j + 1), P(k, j + 1), Vector3.forward, k % 2 == 0 ? S.Paint : S.Snow, 0.7f, 0.5f).Quad(P(k, j), P(k + 1, j), P(k + 1, j + 1), P(k, j + 1), Vector3.back, k % 2 == 0 ? S.Paint : S.Snow, 0.5f, 0.35f);
                }
            for (int k = 0; k < 6; k++)
                Viking(m, new Vector3(-1.25f + 0.3f * (k % 2), 1.0f, -6f + 2.3f * k + (k > 2 ? 0.9f : 0f)), k);
            m.At = keep;
        }

        static void Viking(WildMesh m, Vector3 p, int k)
        {
            var keep = m.At;
            m.At = keep * Matrix4x4.TRS(p, Quaternion.Euler(0, -90f + 40f * (Hs(k, 1, 8151) - 0.5f), 0), Vector3.one * 1.15f);
            m.Limb(new Vector3(-0.14f, 0, 0), new Vector3(-0.12f, 0.8f, 0), 0.12f, 0.14f, S.Bark, 6).Limb(new Vector3(0.14f, 0, 0), new Vector3(0.12f, 0.8f, 0), 0.12f, 0.14f, S.Bark, 6);
            m.Limb(new Vector3(0, 0.7f, 0), new Vector3(0, 1.4f, 0), 0.27f, 0.3f, k % 2 == 0 ? S.Olive : S.Russet, 9, k, 0f, true);
            m.Blob(new Vector3(0, 1.64f, 0), Vector3.one * 0.2f, S.Tan, k, 0f).Blob(new Vector3(0, 1.5f, 0.12f), new Vector3(0.17f, 0.24f, 0.12f), k % 3 == 0 ? S.Gold : S.Orange, k, 0.2f);
            m.Skirt(new Vector3(0, 1.7f, 0), 0.23f, 0.26f, S.Rock, k, 0.5f, 1f, 9);
            m.Limb(new Vector3(0.28f, 1.32f, 0), new Vector3(0.45f, 1.95f, 0.15f), 0.09f, 0.08f, S.Tan, 6).Limb(new Vector3(0.45f, 1.6f, 0.1f), new Vector3(0.5f, 2.6f, 0.25f), 0.035f, 0.035f, S.Bark, 5);
            m.Box(new Vector3(0.5f, 2.5f, 0.42f), new Vector3(0.05f, 0.42f, 0.36f), S.Rock, null, 0.95f);
            m.Limb(new Vector3(-0.28f, 1.3f, 0), new Vector3(-0.42f, 0.9f, 0.25f), 0.09f, 0.08f, S.Tan, 6);
            m.At = keep;
        }
    }

    static class SnowVec
    {
        public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
    }
}
