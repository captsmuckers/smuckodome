using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The arcade machine's own cast, our drawings, in glowing cubes: a kart, a bat with fangs, a martini, a skull with a crown, a
    /// cherry with a grin. They drift about its walls each their own way, and take shots at each other across the road (over the karts'
    /// heads, for show).</summary>
    public sealed partial class NeonView
    {
        /// <summary>p pink, c cyan, v violet, y yellow, g green, o orange, w white, k dark; '.' nothing.</summary>
        static readonly string[][] Sprites =
        {
            new[] { "....ww........", "...wwpp.......", "...wpp..y.....", ".o.cppccy..c..", ".cccccccccccc.", "oooooooccccccc", ".vvv.cccc.vvv.", "vvwvv....vvwvv", ".vvv......vvv." },
            new[] { "v.....v.v.....v", "vv....vvv....vv", "vvv..vvvvv..vvv", "vvvvvvyvyvvvvvv", "vvvvvvvvvvvvvvv", "vv.vvvwvwvvv.vv", "v...vvwvwvv...v", "......v.v......" },
            new[] { "........r..", "ccccccccrcc", ".cgggggrgc.", "..cggrrgc..", "...cggrc...", "....cgc....", ".....c.....", ".....c.....", ".....c.....", "...ccccc..." },
            new[] { "y....y....y", "yy..yyy..yy", "yyyyyyyyyyy", ".wwwwwwwww.", "wwwwwwwwwww", "wrr.www.rrw", "w...www...w", "wwwww.wwwww", ".wwwwwwwww.", "..w.w.w.w..", "..wwwwwww.." },
            new[] { "......g......", ".....g.ggg...", ".....g.gggg..", "....g...gg...", "..rrrrrrrr...", ".rrrrrrrrrr..", "rrwwrrrrwwrr.", "rrwkrrrrwkrr.", "rrrrrrrrrrrr.", "rwwwwwwwwwwr.", ".rwkwkwkwkw..", "..rrrrrrrr..." },
            // (the bat again, wings down; and a heart, blown by the dancer)
            new[] { "......v.v......", "......vvv......", "..vvvvvvvvvvv..", ".vvvvvyvyvvvvv.", "vvvvvvvvvvvvvvv", "vv.vvvwvwvvv.vv", "vv..vvwvwvv..vv", "v.............v", "v.............v" },
            new[] { ".pp...pp.", "pppp.pppp", "ppwpppppp", "ppppppppp", ".ppppppp.", "..ppppp..", "...ppp...", "....p...." },
            // (a star; the ace of spades; a die)
            new[] { "....y....", "...yyy...", "yyyyyyyyy", ".yyyyyyy.", "..yyyyy..", ".yyy.yyy.", ".y.....y." },
            new[] { ".ccccccccccc.", "cwwwwwwwwwwwc", "cwvwwwwwwwwwc", "cwwwwwvwwwwwc", "cwwwwvvvwwwwc", "cwwwvvvvvwwwc", "cwwvvvvvvvwwc", "cwwvvwvwvvwwc", "cwwwwwvwwwwwc", "cwwwwvvvwwwwc", "cwwwwwwwwwvwc", "cwwwwwwwwwwwc", ".ccccccccccc." },
            new[] { ".rrrrrrrrr.", "rrrrrrrrrrr", "rrwwrrrwwrr", "rrwwrrrwwrr", "rrrrrrrrrrr", "rrrrwwwrrrr", "rrrrwwwrrrr", "rrrrrrrrrrr", "rrwwrrrwwrr", "rrwwrrrwwrr", "rrrrrrrrrrr", ".rrrrrrrrr." },
        };

        static Material Ink(char c) => c switch
        {
            'p' => Tube(0), 'c' => Tube(1), 'v' => Tube(2), 'y' => Tube(3), 'g' => Tube(4), 'o' => Tube(5), 'r' => Glows("pix_red", 2.2f, 0.16f, 0.2f),
            'w' => Glows("pix_white", 1.7f, 1.7f, 1.8f), _ => Lit("pix_dark", new Color(0.02f, 0.02f, 0.03f)),
        };

        sealed class Sprite { public Transform T = null!; public Vector3 At, Along; public float Room, Seed; }
        readonly List<Sprite> _sprites = new List<Sprite>();
        readonly List<(Transform T, int From, int To, float Phase)> _shots = new List<(Transform, int, int, float)>();

        /// <summary>One of them, px a cube, its middle at the origin, facing +z.</summary>
        Transform PixelArt(Transform parent, int kind, float px)
        {
            var g = new GameObject("pixel art").transform;
            g.SetParent(parent, false);
            var h = new Heap();
            var pic = Sprites[kind % Sprites.Length];
            for (int r = 0; r < pic.Length; r++)
                for (int c = 0; c < pic[r].Length; c++)
                    if (pic[r][c] != '.')
                        h.Box(Ink(pic[r][c]), new Vector3(((pic[r].Length - 1) * 0.5f - c) * px, ((pic.Length - 1) * 0.5f - r) * px, 0), Vector3.one * px * 0.9f);
            h.Put(g, "cubes");
            return g;
        }

        void ArcadeCast(Vec2 a, Vec2 d, Vec2 n, float len, float half, float wide)
        {
            // inside: three on each wall, never two alike side by side; outside: big ones on its flanks
            for (int k = 0; k < 6; k++)
            {
                float w = k % 2 == 0 ? 1f : -1f;
                var g = PixelArt(Root, new[] { 0, 3, 1, 2, 4, 1 }[k], 0.36f);
                g.localRotation = Quaternion.LookRotation(Face(-n) * w);
                _sprites.Add(new Sprite { T = g, At = U(a + d * (len * (0.17f + 0.33f * (k / 2))) + n * w * (half - 0.35f), 7.4), Along = Face(d), Room = len * 0.11f, Seed = k * 2.3f });
            }
            for (int k = 0; k < 6; k++)
            {
                float w = k % 2 == 0 ? 1f : -1f;
                var g = PixelArt(Root, k + 1, 0.42f);
                g.localPosition = U(a + d * (len * (0.17f + 0.33f * (k / 2))) + n * w * (wide + 0.25f), 9.6);
                g.localRotation = Quaternion.LookRotation(Face(n) * w);
            }
            for (int k = 0; k < 6; k++)
            {
                var b = new GameObject("shot").transform;
                b.SetParent(Root, false);
                var h = new Heap();
                for (int q = 0; q < 3; q++)
                    h.Box(Tube(k + 3), Vector3.forward * (0.34f * q), Vector3.one * 0.26f);
                h.Put(b, "cubes");
                _shots.Add((b, k, (k % 2 == 0 ? 1 : 0) + 2 * ((k * 2 + 1) % 3), k * 0.61f));
            }
        }

        void PixelFrame(double t)
        {
            // (a step at a time, like the machine they're in; calm: gliding)
            float tick = (Calm.On ? (float)t : Mathf.Floor((float)t * 8f) / 8f);
            foreach (var s in _sprites)
                s.T.localPosition = s.At + s.Along * (s.Room * Mathf.Sin(tick * 0.7f + s.Seed) + 0.3f * Mathf.Sin(tick * 2.3f + s.Seed * 3f)) + Vector3.up * (1.5f * Mathf.Sin(tick * 1.1f + s.Seed * 1.7f));
            foreach (var (b, from, to, ph) in _shots)
            {
                float u = Mathf.Repeat((float)t * 0.45f + ph, 1f) / 0.4f;
                bool on = u < 1f;
                if (b.gameObject.activeSelf != on)
                    b.gameObject.SetActive(on);
                if (!on)
                    continue;
                Vector3 p = _sprites[from].T.localPosition, q = _sprites[to].T.localPosition;
                b.localPosition = Vector3.Lerp(p, q, u);
                b.localScale = Vector3.one * (Calm.On ? Mathf.Max(0.01f, Mathf.Sin(u * Mathf.PI)) : 1f);
                b.localRotation = Quaternion.LookRotation(q - p + Vector3.up * 0.001f);
            }
        }
    }
}
