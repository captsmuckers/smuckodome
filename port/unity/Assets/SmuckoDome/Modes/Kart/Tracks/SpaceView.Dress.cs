using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Kart ground pass (2026-12-20): STAR STATION dressed (visual only, drawn last, never claimed, no game random draws; nothing
    /// without the packs): alien rocks, crystals and plants over the ground past the corridor walls (Draftpunk's Space Alien
    /// Worlds), station structures and a turret on the open deck (the RTS Sci-Fi kit), Star Sparrow ships parked on lit pads
    /// by the hangar and flying circuits overhead, the planet and far mountains on the horizon.
    /// </summary>
    public sealed partial class SpaceView
    {
        static readonly (string Name, float W)[] SpaceRocks =
        {
            ("kart/space/rock_a", 1f), ("kart/space/rock_b", 1f), ("kart/space/rock_c", 1f), ("kart/space/rock_d", 0.6f), ("kart/space/rock_e", 1f),
            ("kart/space/crystal_a", 0.8f), ("kart/space/crystal_b", 0.6f),
        };

        static readonly (string Name, float W)[] SpacePlants =
        {
            ("kart/space/plant_a", 1f), ("kart/space/plant_b", 0.6f), ("kart/space/plant_c", 0.8f), ("kart/space/tree_a", 0.5f), ("kart/space/tree_b", 0.5f),
        };

        static readonly string[] Structures = { "kart/space/structure_a", "kart/space/structure_b", "kart/space/structure_c", "kart/space/structure_d", "kart/space/turret" };
        static readonly string[] Ships = { "kart/space/ship_a", "kart/space/ship_b", "kart/space/ship_c", "kart/space/ship_d", "kart/space/ship_e", "kart/space/ship_f" };

        void Dress()
        {
            if (!Draws)
                return;
            // the ground past the walls: rocks and crystals, alien plants further out
            EdgeScatter(7911, SpaceRocks, WallOff + 1.6, 14.0, 2.2, DressOk, 0.6f, 1.6f, 1.0f);
            EdgeScatter(7912, SpacePlants, WallOff + 3.0, 16.0, 6.0, DressOk, 0.7f, 1.4f, 1.8f);
            // station structures and a turret on the open deck, off the track and everything solid
            var e = K.Extent().Grow(30f);
            int placed = 0;
            for (int i = 0; i < 9 && placed < 9; i++)
                for (int j = 0; j < 9 && placed < 9; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 9f, e.Position.Y + (j + 0.5f) * e.Size.Y / 9f);
                    if (((i * 5 + j * 3) % 4) != 0 || !DressOk(p, 7.0))
                        continue;
                    string n = Structures[(i + j * 2) % Structures.Length];
                    double yaw = YawDeg(Wp[T.RoadDist(p).I] - p);
                    if (Model(n, W3(p), V3(10, 0, 10), yaw) != null)
                        placed++;
                }
            // parked ships on lit pads by the hangar, off its door
            var hangar = V(82, -24);
            int parked = 0;
            foreach (var off in new[] { V(-22, 6), V(22, 6), V(-22, 26), V(22, 26), V(0, 34) })
            {
                var p = hangar + off;
                if (parked >= 3 || !DressOk(p, 7.5))
                    continue;
                Cyl(5.5, 0.06, W3(p, 0.04), Col(0.12, 0.13, 0.16), Vec3.Zero, false);
                Glow(V3(0.2, 0.03, 11.0), W3(p, 0.08), Col(0.2, 0.85, 1.0), 0.0, 1.5);
                Glow(V3(11.0, 0.03, 0.2), W3(p, 0.08), Col(0.2, 0.85, 1.0), 0.0, 1.5);
                Model(Ships[parked], W3(p, 0.8), V3(9.5, 0, 0), 30.0 + parked * 70.0);
                parked++;
            }
            // ships flying circuits overhead
            var c = K.Extent().GetCenter();
            for (int k = 0; k < 4; k++)
            {
                var g = Model(Ships[(k + 3) % Ships.Length], W3(c, 30.0 + k * 6.0), V3(10, 0, 0), 0.0);
                if (g == null)
                    continue;
                var fl = g.AddComponent<SpaceFlyer>();
                fl.Centre = U(c, 30.0 + k * 6.0);
                fl.Radius = 70f + k * 22f;
                fl.Speed = (k % 2 == 0 ? 1f : -1f) * (0.08f + k * 0.015f);
                fl.Phase = k * 1.7f;
            }
            // the planet and far mountains on the horizon
            var sky = W3(c);
            Model("kart/space/planet", sky + V3(-300, 200, -480), V3(170, 0, 0), 20.0);
            for (int k = 0; k < 7; k++)
            {
                double a = k * GdMath.TAU / 7.0 + 0.3;
                var at = sky + V3(Math.Cos(a) * 330.0, -2.0, Math.Sin(a) * 330.0);
                Model(k % 3 == 0 ? "kart/space/mountain_a" : k % 3 == 1 ? "kart/space/mountain_b" : "kart/space/mountain_c", at, V3(90 + (k % 3) * 25, 0, 0), k * 51.0);
            }
        }
    }

    /// <summary>Kart ground pass: a ship flying a slow circle round a point, banked into the turn (visual only).</summary>
    public sealed class SpaceFlyer : MonoBehaviour
    {
        public Vector3 Centre;
        public float Radius = 80f, Speed = 0.1f, Phase;

        void Update()
        {
            float a = Phase + Time.time * Speed;
            var pos = Centre + new Vector3(Mathf.Cos(a), 0.15f * Mathf.Sin(a * 2f), Mathf.Sin(a)) * Radius;
            var tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(Speed);
            transform.localPosition = pos;
            transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, -Mathf.Sign(Speed) * 18f);
        }
    }
}
