using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The ghost train: a castle of plywood with its props showing, a skull over each end; inside, black paint, violet lamps and fluorescent horrors by somebody's
    /// brother-in-law. The road's own edges shine, so you can always read it.</summary>
    public sealed partial class BeachView
    {
        readonly List<Transform> _sheets = new List<Transform>();

        static readonly string[][] Horrors =
        {
            new[] { "g M50,10 C64,10 68,26 60,36 L60,42 L40,42 L40,36 C32,26 36,10 50,10", "g M43,24 L47,28 M47,24 L43,28 M53,24 L57,28 M57,24 L53,28 M44,38 L56,38", "g M50,42 L50,70 M36,50 L64,50 M38,57 L62,57 M41,64 L59,64", "g M36,50 L18,38 L10,22 M64,50 L82,60 L92,48", "g M50,70 L36,82 L40,98 M50,70 L66,80 L78,94", "p M10,22 L6,14 M10,22 L14,12 M10,22 L10,10" },   // (a skeleton, dancing)
            new[] { "p M50,0 L50,44", "o M50,44 C66,44 70,64 50,68 C30,64 34,44 50,44", "o M38,50 L16,34 L6,52 M37,56 L14,56 L4,74 M40,62 L22,74 L18,94 M62,50 L84,34 L94,52 M63,56 L86,56 L96,74 M60,62 L78,74 L82,94", "g M45,58 L45,59 M55,58 L55,59 M44,64 L47,70 M56,64 L53,70" },                       // (a spider)
            new[] { "c M22,96 L22,40 C22,4 78,4 78,40 L78,96 L68,84 L58,96 L50,84 L42,96 L32,84 Z", "o M36,38 C32,38 32,48 36,48 C40,48 40,38 36,38 M60,38 C56,38 56,48 60,48 C64,48 64,38 60,38 M40,64 C46,56 54,56 58,64", "y M80,54 L84,76 L96,76 L100,54 Z M78,52 C80,46 98,46 102,52" },                 // (a ghost with a pint)
            new[] { "v M50,30 C44,24 38,26 34,34 C24,22 12,24 2,36 C12,34 18,40 20,48 C28,42 36,44 42,52 L50,62 L58,52 C64,44 72,42 80,48 C82,40 88,34 98,36 C88,24 76,22 66,34 C62,26 56,24 50,30", "o M44,38 L46,40 M56,38 L54,40", "v M24,74 C20,70 14,72 10,78 C16,76 20,80 24,84 C28,80 32,76 38,78 C34,72 28,70 24,74 M76,84 C72,80 66,82 62,88 C68,86 72,90 76,94 C80,90 84,86 90,88 C86,82 80,80 76,84" },   // (bats)
            new[] { "g M20,96 L20,40 C20,14 80,14 80,40 L80,96 Z", "p M50,30 L50,58 M38,40 L62,40", "o M34,96 C32,82 40,78 40,68 L40,60 M40,68 L46,56 M42,74 L54,62 M44,80 L58,72 M46,96 C48,90 56,86 60,78", "y M4,97 L96,97" },   // (a hand coming out of a grave)
            new[] { "c M0,0 L50,50 L100,0 M50,50 L0,60 M50,50 L100,62 M50,50 L50,0 M50,50 L34,100 M50,50 L70,100", "c M50,36 C42,34 38,38 36,44 C36,52 40,58 46,62 C54,64 60,60 63,54 C64,46 58,38 50,36", "c M50,20 C36,18 28,26 22,40 C18,56 26,72 40,80 C58,84 74,74 78,58 C80,38 68,22 50,20", "o M66,60 L70,64 M70,60 L66,64" },   // (a cobweb)
        };

        static Color UvC(char c) => c switch { 'g' => C3(0.3, 1.0, 0.35), 'p' => C3(1.0, 0.25, 0.75), 'o' => C3(1.0, 0.45, 0.08), 'c' => C3(0.3, 0.85, 1.0), 'y' => C3(1.0, 0.92, 0.2), _ => C3(0.65, 0.35, 1.0) };

        /// <summary>The horrors in a row, painted with a wide brush that was running out.</summary>
        static Texture2D HorrorPic()
        {
            const int S = 176;
            var segs = new List<(Vector2 A, Vector2 B, Color C)>[Horrors.Length];
            for (int k = 0; k < Horrors.Length; k++)
            {
                segs[k] = new List<(Vector2, Vector2, Color)>();
                foreach (var l in Horrors[k])
                    foreach (var pl in NeonTubes.Flatten(l.Substring(2)))
                        for (int i = 0; i + 1 < pl.Count; i++)
                            segs[k].Add((pl[i], pl[i + 1], UvC(l[0])));
            }
            return Paint("horrors", S * Horrors.Length, S, (x, y) =>
            {
                int k = x / S;
                var p = new Vector2((x % S + 0.5f) / S * 112f - 6f, 106f - (y + 0.5f) / S * 112f);
                p += new Vector2(Wn(x, y, S * Horrors.Length, 90, 241, 15) - 0.5f, Wn(x, y, S * Horrors.Length, 90, 242, 15) - 0.5f) * 3f;
                float best = 9f;
                Color c = Color.black, fill = Color.black;
                foreach (var (a, b, q) in segs[k])
                {
                    if (p.x - best > a.x && p.x - best > b.x || p.x + best < a.x && p.x + best < b.x || p.y - best > a.y && p.y - best > b.y || p.y + best < a.y && p.y + best < b.y)
                        continue;   // (further off than the nearest so far)
                    var ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude)), d = (p - a - ab * t).magnitude;
                    if (d < best) { best = d; c = q; }
                }
                float ink = Step(3.0f, 1.9f, best) * (0.72f + 0.5f * Wn(x, y, S * Horrors.Length, 200, 243, 20)), halo = 0.09f * Mathf.Exp(-best * 0.22f);
                return c * (ink + halo) + fill;
            }, true);
        }

        void GhostTrain()
        {
            var sh = Ghosts;
            var ply = Painted(new Color(0.42f, 0.3f, 0.52f));
            var dark = Skin("ghost_black", PeelPic(), 0.08f, new Color(0.16f, 0.12f, 0.22f));
            var uv = Mats.Glowing(new Color(0.5f, 0.5f, 0.5f), Color.white * 1.9f, "beach_horrors");
            var pic = HorrorPic();
            uv.SetTexture("_BaseMap", pic);
            uv.SetTexture("_EmissionMap", pic);
            float high = (float)sh.High, half = (float)sh.HalfW;
            var art = new RockMesh();
            int n = 0;
            foreach (float side in new[] { -1f, 1f })
                foreach (var (a0, b0, p, q) in Pieces(sh.S0, sh.S1, side * (half + 0.1), 4.7))
                {
                    Vector3 a = U(a0, 0), b = U(b0, 0), inn = Way(Vec2.Normalize(LineAt((p + q) * 0.5, 0) - (a0 + b0) * 0.5f)), m = (a + b) * 0.5f;
                    float len = Vector3.Distance(a, b);
                    var r = Quaternion.LookRotation(b - a);
                    _fab.Box(dark, m + Vector3.up * high * 0.5f, new Vector3(0.14f, high, len), r);
                    _fab.Box(n % 2 == 0 ? ply : Painted(new Color(0.34f, 0.24f, 0.44f)), m - inn * 0.34f + Vector3.up * (high * 0.5f + 0.4f), new Vector3(0.14f, high + 0.8f + 0.7f * (n % 2), len), r);
                    // (what holds it up, outside)
                    _fab.Beam(_oldWood, m - inn * 0.4f + Vector3.up * high * 0.8f, m - inn * 3.4f, 0.16f);
                    _fab.Beam(_oldWood, m - inn * 0.4f + Vector3.up * high * 0.35f, m - inn * 2.0f, 0.12f);
                    // a horror to a panel
                    int k = (n * 5 + (side > 0 ? 2 : 0)) % Horrors.Length;
                    Vector3 c = m + inn * 0.12f + Vector3.up * 3.7f, right = Vector3.Cross(inn, Vector3.up), u = Vector3.up * 2.9f;
                    float u0 = (k + 0.01f) / Horrors.Length, u1 = (k + 0.99f) / Horrors.Length;
                    int i = art.Vertex(c - right * 2.2f - u, inn, new Vector2(u0, 0), 1f);
                    art.Vertex(c + right * 2.2f - u, inn, new Vector2(u1, 0), 1f); art.Vertex(c + right * 2.2f + u, inn, new Vector2(u1, 1), 1f); art.Vertex(c - right * 2.2f + u, inn, new Vector2(u0, 1), 1f);
                    if (Vector3.Dot(Vector3.Cross(right, u), inn) > 0f) { art.Index(i, i + 1, i + 2); art.Index(i, i + 2, i + 3); }
                    else { art.Index(i, i + 2, i + 1); art.Index(i, i + 3, i + 2); }
                    n++;
                }
            art.Commit(Root, "horrors", uv, false);
            // the roof, violet tubes under it, webs, the rail down the middle
            var tube = Mats.Glowing(new Color(0.5f, 0.25f, 1f), new Color(1.3f, 0.5f, 3.4f), "beach_blacklight");
            var web = Mats.Glowing(new Color(0.3f, 0.5f, 0.6f), new Color(0.35f, 0.9f, 1.1f), "beach_web");
            n = 0;
            foreach (var (a0, b0, p, _) in Pieces(sh.S0, sh.S1, 0, 4.7))
            {
                Vector3 a = U(a0, 0), b = U(b0, 0), m = (a + b) * 0.5f, d = (b - a).normalized, r = Vector3.Cross(Vector3.up, d);
                float len = Vector3.Distance(a, b);
                _fab.Box(dark, m + Vector3.up * (high + 0.1f), new Vector3(half * 2f + 0.6f, 0.2f, len + 0.02f), Quaternion.LookRotation(d));
                _fab.Box(_slate, m + Vector3.up * (high + 0.35f), new Vector3(half * 2f + 1.4f, 0.2f, len + 0.02f), Quaternion.LookRotation(d));
                foreach (float x in new[] { -5.5f, 5.5f })
                    _fab.Beam(tube, m + r * x + Vector3.up * (high - 0.35f) - d * 1.3f, m + r * x + Vector3.up * (high - 0.35f) + d * 1.3f, 0.14f);
                if (n % 2 == 0)
                    Lit(m + Vector3.up * (high - 2.2f), new Color(0.62f, 0.34f, 1f), 17, 46);
                else
                {
                    float s = n % 4 == 1 ? 1f : -1f;
                    Vector3 corner = m + r * (s * (half - 0.2f)) + Vector3.up * (high - 0.2f);
                    for (int k = 0; k < 5; k++)
                    {
                        float ang = k * Mathf.PI / 8f;
                        Vector3 W(int j, float l) => corner - r * (s * Mathf.Cos(j * Mathf.PI / 8f) * l) - Vector3.up * (Mathf.Sin(j * Mathf.PI / 8f) * l);
                        _fab.Beam(web, corner, W(k, 3.4f), 0.025f);
                        if (k < 4)
                            foreach (float l in new[] { 1.1f, 2.0f, 2.9f })
                                _fab.Beam(web, W(k, l), W(k + 1, l), 0.022f);
                    }
                }
                _fab.Beam(_steel, a + Vector3.up * 0.075f, b + Vector3.up * 0.075f, 0.1f, 0.04f);
                n++;
            }
            // sheets on wires, somebody's best
            for (int k = 0; k < 4; k++)
            {
                double s = GdMath.Lerp(sh.S0, sh.S1, 0.16 + 0.22 * k), lat = k % 2 == 0 ? 7.4 : -7.6;
                var g = Node("sheet");
                g.localPosition = U(LineAt(s, lat), 5.4);
                g.localRotation = Quaternion.LookRotation(Way(-Going(s, 3)));
                var m = new PaintMesh();
                m.At(Matrix4x4.identity);
                m.Skin(18, 8, (i, j) =>
                {
                    float a = i * Mathf.PI * 2f / 18, v = j / 7f, r = Mathf.Sin(Mathf.Min(1f, v * 2.6f) * Mathf.PI * 0.5f) * (0.62f + 0.55f * v) * (1f + 0.13f * v * Mathf.Sin(a * 5f));
                    return new Vector3(Mathf.Cos(a) * r, 0.9f - 2.5f * v - 0.16f * v * Mathf.Sin(a * 5f + 1f), Mathf.Sin(a) * r * 0.85f);
                }, (i, j) => C3(0.55, 0.95, 1.0), j => new Vector3(0, 0.9f - 2.5f * j / 7f - 0.4f, 0));
                foreach (float e in new[] { -0.24f, 0.24f })
                    m.Ball(new Vector3(e, 0.42f, 0.62f), new Vector3(0.12f, 0.19f, 0.08f), C3(0.02, 0.0, 0.05), 8, 6);
                m.Ball(new Vector3(0, 0.02f, 0.72f), new Vector3(0.16f, 0.24f, 0.08f), C3(0.02, 0.0, 0.05), 8, 6);
                m.Commit(g, "sheet", false, PaintMesh.Glowing("beach_sheet", 0.8f));
                _sheets.Add(g);
            }
            GhostFront(sh.S0, -1);
            GhostFront(sh.S1, 1);
            _fab.Commit(Root, "ghost train");
        }

        /// <summary>An end of it: two plywood towers, battlements, and a skull whose top teeth you go in under.</summary>
        void GhostFront(double s, int way)
        {
            Vec2 d = Going(s, 1.0) * way;   // (out of it)
            Vec2 c = LineAt(s, 0) + d * 0.3f, r = new Vec2(-d.Y, d.X);
            float high = (float)Ghosts.High;
            var ply = Painted(new Color(0.42f, 0.3f, 0.52f));
            var ply2 = Painted(new Color(0.3f, 0.36f, 0.5f));
            Vector3 A(double x, double y, double z) => U(c + r * (float)x + d * (float)z, y);
            var q = Along(d);
            _fab.Box(ply, A(0, high + 2.6, 0), new Vector3(24f, 5.2f, 0.3f), q);
            for (int k = 0; k < 8; k++)
                _fab.Box(k % 2 == 0 ? ply2 : ply, A(-10.5 + 3 * k, high + 5.9, 0), new Vector3(1.7f, 1.6f, 0.3f), q);
            foreach (double x in new[] { -12.4, 12.4 })
            {
                _fab.Lathe(ply2, A(x, 0, 0), new[] { (2.4f, 0f), (2.2f, 0.4f), (2.0f, high + 6f), (2.6f, high + 6.8f), (2.6f, high + 8f) }, 8);
                _fab.Lathe(Painted(new Color(0.5f, 0.16f, 0.36f)), A(x, high + 8, 0), new[] { (2.8f, 0f), (1.3f, 3.2f), (0.2f, 6.6f), (0f, 7.4f) }, 8);
                foreach (double y in new[] { 5.0, 10.5 })   // (a lit slit with someone in it)
                {
                    _fab.Box(_uvGreen, A(x, y, 1.98), new Vector3(0.8f, 1.7f, 0.14f), q);
                    _fab.Box(_black, A(x, y - 0.3, 2.03), new Vector3(0.4f, 1.0f, 0.12f), q);
                }
                for (int k = 0; k < 8; k++)
                    Bulb(A(x, high + 7.9, 0) + new Vector3(Mathf.Cos(k * 0.785f), 0, Mathf.Sin(k * 0.785f)) * 2.75f, 0.16f, k % 2 == 0 ? GreenB : PinkB, k % 3);
            }
            var m = new PaintMesh();
            m.At(Frame(c + d * 0.2f, high, d));
            Color bone = C3(0.86, 0.9, 0.72), shade = C3(0.12, 0.07, 0.17);
            m.Ball(new Vector3(0, 4.6f, 0.2f), new Vector3(5.0f, 4.6f, 1.9f), bone, 26, 14);
            m.Box(new Vector3(0, 1.0f, 0.6f), new Vector3(6.6f, 2.3f, 1.8f), bone, true);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Ball(new Vector3(x * 2.0f, 4.4f, 1.75f), new Vector3(1.45f, 1.65f, 0.55f), shade, 18, 10);
                m.Ball(new Vector3(x * 3.7f, 2.5f, 1.0f), new Vector3(1.25f, 0.8f, 0.9f), bone, 12, 8);
            }
            m.Quad(new Vector3(-0.65f, 2.5f, 2.02f), new Vector3(0.65f, 2.5f, 2.02f), new Vector3(0, 3.8f, 2.16f), new Vector3(0, 3.8f, 2.16f), Vector3.forward, shade);
            for (int k = 0; k < 8; k++)
                if (k != 5)
                    m.Box(new Vector3(-2.8f + 0.8f * k, 0.32f, 1.3f), new Vector3(0.68f, 1.1f + 0.2f * (k % 2), 0.7f), bone * (0.86f + 0.14f * Hs(k, way, 251)), true);
            m.Bar(new Vector3(-1.2f, 8.4f, 1.6f), new Vector3(0.6f, 6.0f, 2.1f), 0.07f, shade, 5);   // (a crack)
            m.Commit(Root, "skull");
            var eyes = new PaintMesh();
            eyes.At(Frame(c + d * 0.2f, high, d));
            foreach (float x in new[] { -1f, 1f })
                eyes.Ball(new Vector3(x * 2.0f - 0.2f, 4.2f, 2.3f), new Vector3(0.45f, 0.45f, 0.2f), C3(1.0, 0.2, 0.08), 10, 6);
            eyes.Commit(Root, "skull eyes", false, _bulbM[4]);
            for (int k = 0; k <= 26; k++)
                Bulb(A(-10.0 + 20.0 * k / 26, high + 0.12, 0.35), 0.15f, k % 2 == 0 ? GreenB : PinkB, k % 3);
        }

        void GhostFrame(float now)
        {
            for (int k = 0; k < _sheets.Count; k++)
            {
                var p = _sheets[k].localPosition;
                p.y = 5.3f + 0.5f * Mathf.Sin(now * 1.3f + k * 1.9f);
                _sheets[k].localPosition = p;
            }
        }
    }
}
