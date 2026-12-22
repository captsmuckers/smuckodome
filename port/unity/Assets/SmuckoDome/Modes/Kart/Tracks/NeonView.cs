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
    /// NEON CITY (the 2026-12-21 rework: the same wet black night of glowing lines, a new course): up the boulevard between the towers,
    /// round a colossal roulette wheel in the casino, through the inside of an arcade machine, round the plaza (or through the velvet
    /// lounge), down the data tunnel, round the dance floor of a nightclub and home. The course and its hazards are Core's
    /// <see cref="NeonTrack"/>. This file: the sky, the streets, the towers, the plaza; .Solid what stops a kart; .Floor the wet ground and
    /// its lights; .Signs the towers' fronts; .Tunnel under the town.
    /// </summary>
    public sealed partial class NeonView : KitView
    {
        /// <summary>neon.gd:9-10 NEONS.</summary>
        static readonly Rgba[] Neons = { new Rgba(1.0f, 0.2f, 0.6f), new Rgba(0.2f, 0.9f, 1.0f), new Rgba(0.7f, 0.3f, 1.0f),
            new Rgba(1.0f, 0.8f, 0.2f), new Rgba(0.3f, 1.0f, 0.5f), new Rgba(1.0f, 0.45f, 0.15f) };
        /// <summary>neon.gd:13 TOWER.</summary>
        static readonly Rgba Tower = new Rgba(0.16f, 0.17f, 0.22f);

        /// <summary>neon.gd:35-39 (define's visual half: ground and lamp colours, the night sky).</summary>
        protected override void Define()
        {
            GroundC = Col(0.2, 0.2, 0.23);
            LampColor = Col(0.75, 0.85, 1.0);
            Look["top"] = Col(0.01, 0.01, 0.04);
            Look["horizon"] = Col(0.12, 0.06, 0.2);
            Look["haze"] = Col(0.35, 0.12, 0.3);
            Look["ground"] = Col(0.05, 0.05, 0.07);
            Look["clouds"] = 0.25;
            Look["cloud_lit"] = Col(0.25, 0.15, 0.35);
            Look["cloud_shade"] = Col(0.05, 0.04, 0.1);
            Look["sky_energy"] = 0.7;
            Look["ambient"] = 0.5;
            Look["sun"] = 0.35;
            Look["sun_color"] = Col(0.55, 0.6, 1.0);
            Look["sun_rot"] = new List<object?> { -50.0, 120.0, 0.0 };
            Look["fog"] = Col(0.12, 0.06, 0.18);
            Look["fog_begin"] = 40.0;
            Look["fog_end"] = 240.0;
            Look["exposure"] = 1.4;
        }

        /// <summary>The plaza ring's segments (no road lines).</summary>
        static bool IsRing(int i) => i >= NeonTrack.ArcadeOut && i < NeonTrack.TunnelTop;

        protected override void BuildScene()
        {
            var ringC = NeonTrack.RingC;
            double ringR = NeonTrack.RingR;
            _cut = new RoadCut(T, T.Dips[0]);
            GroundCuts.Add(_cut.Dig);
            NeonMaterials();   // (ground pass: wet asphalt, the light grid: NeonView.Floor.cs)
            BuildGround();
            _cut.Solid(Root, (size, at, yaw) => Collider(size, at, yaw));
            HallsSolid();
            ArcadeSolid();
            LoungeSolid();
            Streets();
            NeonLines();
            TunnelLooks();
            Plaza();
            // the wheel and the dance floor: their rims
            foreach (var c in new[] { NeonTrack.Wheel, NeonTrack.DanceFloor })
                Cyl(NeonTrack.IslandR, RimHigh, W3(c, RimHigh * 0.5), Col(0.2, 0.1, 0.14));
            var rng = new GodotRng(7201);
            int k = 0;
            // towers both sides, each with a neon sign over the street and lit window strips
            AlongRoad(W * 0.5 + Clear + 8.5, 14.0, (p, face, f) =>
            {
                if (p.DistanceTo(ringC) < ringR + W + 14.0)
                    return;
                double w = rng.RandfRange(10.0f, 13.0f);
                double h = rng.RandfRange(14.0f, 42.0f);
                double d = 10.0;
                if (!SpotOk(p, V(w, d).LengthGd() * 0.5) || ByArcade(p, V(w, d).LengthGd() * 0.5))
                    return;
                Claim(p, V(w, d).LengthGd() * 0.5);
                double yaw = GdMath.RadToDeg(Math.Atan2(face.X, face.Y));
                bool kit = BuildingLook(NightBuildings, V3(w, h, d), W3(p, h * 0.5), Tower.Lightened(rng.Randf() * 0.08), yaw);
                var front = p + face * (float)(d * 0.5 + 0.08);
                double fl = 3.0;
                while (fl < h - 2.0)
                {
                    if (rng.Randf() < 0.7f)
                    {
                        var wc = rng.Randf() < 0.7f ? Col(1.0, 0.9, 0.6) : Col(0.6, 0.8, 1.0);   // (drawn either way: peers keep the same draws)
                        if (!kit)   // (the kit building has its own lit windows)
                            Glow(V3(w - 2.0, 0.5, 0.06), W3(front, fl), wc, yaw, 0.8);
                    }
                    fl += 3.2;
                }
                StreetFront(k, front, face, w, h);   // (the sign kit: NeonView.Signs.cs)
                k += 1;
            });
            AlongRoad(W * 0.5 + 3.8, 24.0, (p, face, f) =>
            {
                if (p.DistanceTo(ringC) > ringR + W + 6.0 && !ByArcade(p, 0.5) && T.DipAt(p).Dip == null)
                    Lamp(p, face);
            });
            // the waterfront: dark water past the club, a railing of lights
            for (int x = -40; x < 120; x += 8)
                Glow(V3(0.2, 0.2, 0.2), V3(x, 1.2, 132), Col(1.0, 0.85, 0.5), 0.0, 3.0);
            Box(V3(400, 0.05, 120), V3(60, 0.03, 194), Col(0.04, 0.06, 0.12, 0.9), Vec3.Zero, false);
            PoleSigns();
            NeonDress();
        }

        /// <summary>neon.gd:92-107 _plaza: the plaza disc, the island (solid), the hologram fountain, the billboard.</summary>
        void Plaza()
        {
            var ringC = NeonTrack.RingC;
            double ringR = NeonTrack.RingR;
            var c = W3(ringC);
            var disc = Cyl(ringR + W * 0.5, 0.04, c + V3(0, 0.026, 0), Col(0.13, 0.13, 0.15), Vec3.Zero, false);
            if (RoadMaterial != null)
                Lay(disc, RoadMaterial, RoadTile);   // (ground pass: the plaza's wet asphalt)
            Cyl(FountainR, 0.5, c + V3(0, 0.25, 0), Col(0.3, 0.3, 0.34));
            // the hologram fountain: a ring of light and a spinning-looking stack of glowing rings
            Cyl(3.2, 0.9, c + V3(0, 0.95, 0), Col(0.25, 0.25, 0.3));
            for (int k = 0; k < 5; k++)
            {
                var col = Neons[k % Neons.Length];
                Cyl(2.6 - k * 0.4, 0.08, c + V3(0, 2.0 + k * 1.1, 0), col, Vec3.Zero, false);
                Glow(V3(0.15, 0.15, 0.15), c + V3(0, 2.0 + k * 1.1, 0), col, 0.0, 1.0);
            }
            Light(c + V3(0, 5.0, 0), Col(0.8, 0.4, 1.0), 22.0, 3.0);
            // a video tower behind the plaza
            var bb = ringC + V(0, -ringR - W * 0.5 - 12.0);
            if (Block(bb, V3(18, 22, 4), Tower, 0.0, true))
                PlazaTower(bb);
        }
    }
}
