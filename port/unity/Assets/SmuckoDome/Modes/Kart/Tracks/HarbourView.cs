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
    /// P4-KART-12: scripts/modes/kart/harbour.gd, PIRATE COVE: a harbour town of timber wharves round a deep bay. North
    /// along the quay past the galleon at anchor, round the lighthouse point, down the cliff road, over the drawbridge
    /// across the channel and back along the market wharf. The bay and the channel are deep (back to the last
    /// checkpoint). A cannon cart rolls out of the fort gate on the cliff road. Data: Core <see cref="HarbourTrack"/>.
    /// </summary>
    public sealed class HarbourView : KitView
    {
        /// <summary>harbour.gd:9 PLANK.</summary>
        static readonly Rgba Plank = new Rgba(0.5f, 0.36f, 0.24f);
        /// <summary>harbour.gd:10 SAIL.</summary>
        static readonly Rgba Sail = new Rgba(0.92f, 0.88f, 0.76f);

        /// <summary>harbour.gd:30-32 (define's visual half: ground colour and sky).</summary>
        protected override void Define()
        {
            GroundC = Col(0.42, 0.55, 0.32);
            GroundSurface = "kart_grass";   // (ground pass)
            Look["top"] = Col(0.3, 0.5, 0.8);
            Look["horizon"] = Col(0.8, 0.82, 0.8);
            Look["haze"] = Col(1.0, 0.86, 0.62);
            Look["clouds"] = 0.55;
            Look["fog"] = Col(0.78, 0.8, 0.82);
            Look["fog_begin"] = 45.0;
            Look["fog_end"] = 260.0;
        }

        /// <summary>(stopgap: the old course's water, so this compiles against the new Core until Pirate Cove's own view lands)</summary>
        static readonly Rect2 OldBay = new Rect2(V(22, -112), V(78, 92)), OldChannel = new Rect2(V(62, -20), V(12, 90));

        /// <summary>harbour.gd:35-62 build_scene.</summary>
        protected override void BuildScene()
        {
            var channel = OldChannel;
            var bay = OldBay;
            BuildGround();
            BuildFlatRoad(Col(0.45, 0.42, 0.4), false);   // (cobbles)
            // the drawbridge over the channel: timber deck and rails
            double cy = 50.0;
            Bridge(V(channel.Position.X - 2.0, cy), V(channel.End.X + 2.0, cy));
            Box(V3(channel.Size.X + 4.0, 0.06, W - 0.4), V3(channel.GetCenter().X, 0.04, cy), Plank, Vec3.Zero, false);
            foreach (double s in new[] { -1.0, 1.0 })
                Box(V3(0.8, 7.0, 0.8), V3(channel.Position.X - 3.0, 3.5, cy + s * (W * 0.5 + 2.6)), Plank.Darkened(0.3));
            Box(V3(0.5, 0.5, W + 3.6), V3(channel.Position.X - 3.0, 7.0, cy), Plank.Darkened(0.3), Vec3.Zero, false);
            var rng = new GodotRng(7601);
            Wharf();
            Galleon(V(60, -70));
            Lighthouse(V(70, -150));
            Fort(V(146, -20));
            // market stalls and barrels along the outside of the road
            Rgba[] awnings = { Col(0.85, 0.2, 0.2), Col(0.95, 0.9, 0.8), Col(0.2, 0.4, 0.75) };
            AlongRoad(W * 0.5 + 6.0, 15.0, (p, face, f) =>
            {
                if (bay.Grow(6.0f).HasPoint(p) || channel.Grow(6.0f).HasPoint(p))
                    return;
                if (rng.Randf() < 0.5f)
                {
                    if (Block(p, V3(3.0, 2.4, 2.4), Col(0.6, 0.45, 0.3), GdMath.RadToDeg(Math.Atan2(face.X, face.Y))))
                        Box(V3(3.4, 0.2, 2.8), W3(p, 2.6), awnings[rng.Randi() % 3u],
                            V3(10, GdMath.RadToDeg(Math.Atan2(face.X, face.Y)), 0), false);
                }
                else
                    SolidModel("survival/barrel", p, V3(0, 1.1, 0), V3(0.9, 1.1, 0.9));
            });
            Scatter(rng, 30, 30);
            PictureSign(V(-14, -20), V(1, 0), "pb_pirate");
            GreenDress(7601, 6.0, 0.6, DressOk);   // (ground pass: visual only, last)
        }

        /// <summary>harbour.gd:65-77 _wharf: timber wharf edging round the bay: planks along the water's edge and mooring
        /// posts; a jetty out into the bay with small boats.</summary>
        void Wharf()
        {
            var r = OldBay;
            var specs = new List<(Vec2 P, Vec3 Size)>
            {
                (V(r.Position.X - 1.5, r.GetCenter().Y), V3(3, 0.3, r.Size.Y)),
                (V(r.GetCenter().X, r.Position.Y - 1.5), V3(r.Size.X, 0.3, 3)),
                (V(r.End.X + 1.5, r.GetCenter().Y), V3(3, 0.3, r.Size.Y)),
            };
            foreach (var spec in specs)
                Box(spec.Size, W3(spec.P, 0.05), Plank, Vec3.Zero, false);
            for (int k = 0; k < 10; k++)
            {
                Cyl(0.25, 1.2, V3(r.Position.X + 0.3, 0.6, r.Position.Y + 6 + k * 9.0), DarkWood);
                Cyl(0.25, 1.2, V3(r.End.X - 0.3, 0.6, r.Position.Y + 6 + k * 9.0), DarkWood);
            }
            // a jetty out into the bay with small boats
            Box(V3(4, 0.4, 30), V3(r.Position.X + 18, -0.2, r.End.Y - 15), Plank);
            for (int k = 0; k < 3; k++)
                Box(V3(2.0, 0.8, 5.0), V3(r.Position.X + 22.5, -1.6, r.End.Y - 8 - k * 9), Col(0.6, 0.3, 0.2), Vec3.Zero, false);
        }

        /// <summary>harbour.gd:80-93 _galleon: a galleon at anchor in the bay (visual: hull, decks, masts, sails, a black
        /// flag).</summary>
        void Galleon(Vec2 c)
        {
            if (!Draws)
                return;   // (all visual)
            Box(V3(9, 4.0, 30), W3(c, -1.0), Col(0.35, 0.22, 0.14), Vec3.Zero, false);
            Box(V3(8.6, 2.5, 8), W3(c + V(0, 12), 2.2), Col(0.38, 0.24, 0.15), Vec3.Zero, false);
            Box(V3(9.2, 0.3, 30.2), W3(c, 1.05), Col(0.7, 0.6, 0.3), Vec3.Zero, false);
            for (int k = 0; k < 3; k++)
            {
                var mp = c + V(0, -9 + k * 9);
                Cyl(0.3, 18.0 - k * 2.0, W3(mp, 9.0 - k), DarkWood, Vec3.Zero, false);
                for (int j = 0; j < 2; j++)
                    Box(V3(10 - j * 2.0, 4.5, 0.15), W3(mp, 7.0 + j * 5.0 - k), Sail, Vec3.Zero, false);
            }
            Box(V3(2.4, 1.6, 0.05), W3(c + V(1.2, -9), 18.5), Col(0.05, 0.05, 0.05), Vec3.Zero, false);
            for (int k = 0; k < 5; k++)
                foreach (double s in new[] { -1.0, 1.0 })
                    Cyl(0.25, 1.2, W3(c + V(s * 4.7, -8 + k * 4.0), 0.4), Col(0.1, 0.1, 0.1), V3(0, 0, 90), false);
        }

        /// <summary>harbour.gd:96-102 _lighthouse: a striped tower on a stone base (solid), the lamp on top.</summary>
        void Lighthouse(Vec2 p)
        {
            if (!Block(p, V3(5, 3, 5), Col(0.6, 0.58, 0.55), 0.0, true))
                return;
            for (int k = 0; k < 6; k++)
                Cyl(2.2 - k * 0.15, 3.0, W3(p, 4.5 + k * 3.0), k % 2 == 0 ? Col(0.95, 0.95, 0.95) : Col(0.85, 0.2, 0.2));
            Cyl(1.6, 2.0, W3(p, 22.0), Col(0.3, 0.3, 0.32));
            Glow(V3(2.2, 1.4, 2.2), W3(p, 22.0), Col(1.0, 0.95, 0.6), 45.0, 3.0);
        }

        /// <summary>harbour.gd:105-114 _fort: the fort on the cliff road: stone walls with a gate the cannon cart rolls
        /// out of.</summary>
        void Fort(Vec2 p)
        {
            var stone = Col(0.55, 0.53, 0.5);
            Block(p + V(4, -10), V3(8, 7, 14), stone, 0.0, true);
            Block(p + V(4, 10), V3(8, 7, 14), stone, 0.0, true);
            Block(p + V(14, 0), V3(6, 9, 34), stone.Darkened(0.1), 0.0, true);
            for (int k = 0; k < 6; k++)
                Box(V3(1.0, 1.0, 1.0), W3(p + V(0.5, -16 + k * 6.4), 7.5), stone, Vec3.Zero, false);
            Box(V3(0.1, 1.5, 2.2), W3(p + V(0, -10), 5.0), Col(0.05, 0.05, 0.05), Vec3.Zero, false);
            NoScenery.Add(new Rect2(p + V(-12, -5), V(14, 10)));
        }
    }
}
