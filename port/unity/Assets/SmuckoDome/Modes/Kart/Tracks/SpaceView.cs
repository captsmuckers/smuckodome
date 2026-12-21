using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-12: scripts/modes/kart/space.gd, STAR STATION: a walled track on the deck of an orbital station, the planet
    /// hanging overhead. Zig-zag corridors between glowing barrier walls, past the hangar, round the reactor ring and back
    /// along the observation deck. Walls everywhere: no grass to fall back on, so brake for the corners. Data: Core
    /// <see cref="SpaceTrack"/>.
    /// </summary>
    public sealed partial class SpaceView : KitView
    {
        /// <summary>space.gd:6 DECK.</summary>
        static readonly Rgba Deck = new Rgba(0.26f, 0.28f, 0.32f);
        /// <summary>space.gd:7 WALL.</summary>
        static readonly Rgba Wall = new Rgba(0.55f, 0.58f, 0.64f);
        /// <summary>space.gd:8 CYAN.</summary>
        static readonly Rgba Cyan = new Rgba(0.2f, 0.85f, 1.0f);
        /// <summary>space.gd:9 MAGENTA.</summary>
        static readonly Rgba Magenta = new Rgba(1.0f, 0.25f, 0.75f);
        /// <summary>space.gd:10 WALL_H.</summary>
        const double WallH = 1.6;
        /// <summary>space.gd:11 WALL_OFF: m past the road edge.</summary>
        const double WallOff = 1.2;

        /// <summary>space.gd:32-37 (define's visual half: ground and lamp colours, the space sky).</summary>
        protected override void Define()
        {
            GroundC = Col(0.18, 0.19, 0.22);
            GroundSurface = "kart_moon";   // (ground pass: alien rock off the deck)
            GroundTile = 9f;
            LampColor = Cyan;
            Look["top"] = Col(0.0, 0.0, 0.02);
            Look["horizon"] = Col(0.05, 0.03, 0.12);
            Look["haze"] = Col(0.2, 0.1, 0.35);
            Look["ground"] = Col(0.0, 0.0, 0.02);
            Look["clouds"] = 0.0;
            Look["sky_energy"] = 0.5;
            Look["ambient"] = 0.4;
            Look["sun"] = 1.1;
            Look["sun_color"] = Col(0.85, 0.9, 1.0);
            Look["sun_rot"] = new List<object?> { -55.0, 30.0, 0.0 };
            Look["fog"] = Col(0.02, 0.02, 0.06);
            Look["fog_begin"] = 80.0;
            Look["fog_end"] = 400.0;
            Look["exposure"] = 1.15;
        }

        /// <summary>space.gd:40-57 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(Deck, false);
            DeckGrid();
            Walls();
            var rng = new GodotRng(7901);
            Reactor(V(137, -60));
            Hangar(V(82, -24));
            Sky(rng);
            // cargo crates and antenna masts off the track
            Rgba[] crateC = { Wall, Col(0.8, 0.45, 0.15), Col(0.3, 0.32, 0.38) };
            Rgba[] tipC = { Cyan, Magenta };
            for (int k = 0; k < 40; k++)
            {
                var p = new Vec2(rng.RandfRange(-40f, 200f), rng.RandfRange(-150f, 100f));
                if (SpotOk(p, 1.5))
                {
                    Claim(p, 1.5);
                    double h = rng.RandfRange(1.0f, 3.0f);
                    Box(V3(2.2, h, 2.2), W3(p, h * 0.5), crateC[k % 3]);
                    Glow(V3(0.2, 0.2, 0.2), W3(p, h + 0.1), tipC[k % 2], 0.0, 3.0);
                }
            }
            Dress();
        }

        /// <summary>space.gd:60-76 _deck_grid: glowing guide lines along the lanes and a deck-plate grid (visual).</summary>
        void DeckGrid()
        {
            if (!Draws)
                return;   // (all visual)
            var xfs = new List<(Vec3 Pos, double Yaw)>();
            for (int i = 0; i < Wp.Count; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % Wp.Count];
                double L = a.DistanceTo(b);
                var f = (b - a) / (float)L;
                double k = 2.0;
                while (k < L - 1.0)
                {
                    xfs.Add((W3(a + f * (float)k, 0.055), YawDeg(f)));
                    k += 4.0;
                }
            }
            MultiBox(xfs, V3(W - 0.6, 0.01, 0.06), Col(0.12, 0.13, 0.16));
            for (int i = 0; i < Wp.Count; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % Wp.Count];
                Glow(V3(0.18, 0.02, a.DistanceTo(b)), W3((a + b) * 0.5f, 0.06), Cyan.Darkened(0.3), YawDeg(b - a), 1.2);
            }
        }

        /// <summary>space.gd:79-106 _walls: barrier walls along both sides of every corridor (mitred at the corners) with
        /// a light strip on top, except at the start gate.</summary>
        void Walls()
        {
            int n = Wp.Count;
            double off = W * 0.5 + WallOff;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var pts = new List<Vec2>();
                for (int i = 0; i < n; i++)
                {
                    var a = Wp[(i - 1 + n) % n];
                    var b = Wp[i];
                    var c = Wp[(i + 1) % n];
                    var n0 = new Vec2(-(b - a).Normalized().Y, (b - a).Normalized().X);
                    var n1 = new Vec2(-(c - b).Normalized().Y, (c - b).Normalized().X);
                    var mi = (n0 + n1).Normalized();
                    pts.Add(b + mi * (float)side * (float)off / (float)Math.Max(mi.Dot(n0), 0.4));
                }
                for (int i = 0; i < n; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % n];
                    if (i == 0)
                        a = a.Lerp(b, 3.0 / a.DistanceTo(b));   // (clear of the gate posts at the line)
                    if (i == n - 1)
                        b = b.Lerp(a, 3.0 / a.DistanceTo(b));
                    var d = b - a;
                    double yaw = YawDeg(d);
                    Box(V3(0.5, WallH, d.LengthGd() + 0.5), W3((a + b) * 0.5f, WallH * 0.5), Wall, Yaw(yaw));
                    Glow(V3(0.52, 0.12, d.LengthGd() + 0.5), W3((a + b) * 0.5f, WallH + 0.06), side > 0 ? Magenta : Cyan, yaw, 2.0);
                    if (d.LengthGd() > 30.0)
                        Light(W3((a + b) * 0.5f, 2.5), side > 0 ? Magenta : Cyan, 18.0, 1.4);
                }
            }
        }

        /// <summary>space.gd:109-118 _reactor: the reactor inside the east loop: a glowing core in a ring (solid).</summary>
        void Reactor(Vec2 p)
        {
            Claim(p, 16.0);
            Cyl(12.0, 1.0, W3(p, 0.5), Col(0.3, 0.32, 0.36));
            Cyl(3.0, 14.0, W3(p, 8.0), Col(0.3, 0.32, 0.36));
            Glow(V3(3.4, 8.0, 3.4), W3(p, 9.0), Cyan, 45.0, 4.0);
            for (int k = 0; k < 8; k++)
            {
                double a = k * GdMath.TAU / 8.0;
                Box(V3(1.0, 6.0, 1.0), W3(p + V(Math.Cos(a), Math.Sin(a)) * 9.0f, 4.0), Wall);
            }
            Light(W3(p, 12.0), Cyan, 30.0, 3.0);
        }

        /// <summary>space.gd:121-125 _hangar: the hangar the cargo drone slides out of.</summary>
        void Hangar(Vec2 p)
        {
            Block(p + V(0, 4), V3(14, 8, 10), Col(0.4, 0.42, 0.48), 0.0, true);
            Glow(V3(10, 0.3, 0.1), W3(p + V(0, -1.06), 6.0), Col(1.0, 0.75, 0.1), 0.0, 3.0);
            NoScenery.Add(new Rect2(p + V(-6, -12), V(12, 14)));
        }

        /// <summary>space.gd:128-153 _sky: stars, the planet and a ring of station modules on the horizon (visual).
        /// DELIBERATE CHANGE: the GDScript returns early on a dedicated server (`if Net.dedicated: return`), which skips
        /// the 220 stars' random draws there, so the server's cargo crates (solid, drawn from the same rng right after)
        /// land in different places than on the clients. Here the draws always run (Glow itself skips where nothing
        /// draws), so every peer gets the same crates.</summary>
        void Sky(GodotRng rng)
        {
            var c = W3(K.Extent().GetCenter());
            for (int k = 0; k < 220; k++)
            {
                var dir = new Vec3(rng.RandfRange(-1f, 1f), rng.RandfRange(0.05f, 1f), rng.RandfRange(-1f, 1f)).Normalized();
                double s = rng.RandfRange(0.8f, 2.2f);
                Glow(V3(s, s, s), c + dir * 600.0f, k % 5 != 0 ? Col(1, 1, 1) : Col(0.7, 0.8, 1.0), rng.Randf() * 90.0, 2.0);
            }
            if (!Draws)
                return;
            // the planet: (visual: a 160 m emissive sphere at c + (-300, 260, -500), albedo (0.25, 0.45, 0.85), emission
            // (0.1, 0.2, 0.45), no shadow. Build has no sphere yet: skipped until the look pass.)
            for (int k = 0; k < 10; k++)
            {
                double a = k * GdMath.TAU / 10.0;
                var at = c + V3(Math.Cos(a), 0, Math.Sin(a)) * 260.0f + V3(0, -8, 0);
                // map pass: the alien rocks (ground pass), else the kit's boulders, as the asteroid ring; else the old blocks
                if (Model(k % 2 == 0 ? "kart/space/rock_d" : "kart/space/rock_c", at - V3(0, 6, 0), V3(30, 12, 30), GdMath.RadToDeg(a), true) == null
                    && Model(k % 2 == 0 ? "rock/big_a" : "rock/big_b", at - V3(0, 6, 0), V3(30, 12, 30), GdMath.RadToDeg(a), true) == null)
                    Box(V3(30, 12, 30), at, Col(0.35, 0.37, 0.42), V3(0, GdMath.RadToDeg(a), 0), false);
            }
        }
    }
}
