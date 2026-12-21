using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using B = SmuckoDome.Game.World.Build;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Map pass 1 (2026-12-20): Deadline's dressing, visual only (no colliders: everything here is out of reach or flat on a
    /// wall). The lab's wall fittings (extinguishers, fuse boxes, lights, exit signs, cameras from the Sci-Fi Construction Kit)
    /// along the inside walls, clear of every button, wall-buy, perk, trap panel, window and door; and the street round the
    /// building (Industrial Set containers, concrete fences and junk; a police cordon from the Low Poly Police pack on the east
    /// road). Without the packs only the ground and the road lines are drawn.
    /// </summary>
    public sealed partial class FloorBuild
    {
        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);

        /// <summary>A kit piece standing at pos (Godot space), height h (uniform), turned yaw; nothing without it.</summary>
        static GameObject? Put(Transform m, string model, Vec3 pos, double h, double yaw) => B.Model(m, model, pos, V(0, h, 0), yaw);

        /// <summary>A kit piece stretched to size (x along its own long side, Godot yaw).</summary>
        static GameObject? PutBox(Transform m, string model, Vec3 pos, Vec3 size, double yaw) => B.Model(m, model, pos, size, yaw, true);

        /// <summary>Wall fittings: (model, height, bottom y, wall clearance).</summary>
        static readonly (string Model, double H, double Y)[] Fittings =
        {
            ("lab/extinguisher", 0.9, 0.25), ("lab/fusebox", 1.7, 0.35), ("lab/wall_light", 0.6, 1.75), ("lab/exit_sign", 0.24, 2.2),
            ("lab/fusebox_b", 1.5, 0.5), ("lab/security_cam", 0.25, 2.25),
        };

        static void WallProps(Transform m)
        {
            var avoid = new List<Vec2>();
            foreach (var b in Floor.WallBuys) avoid.Add(new Vec2((float)b.X, (float)b.Z));
            foreach (var b in Floor.Perks) avoid.Add(new Vec2((float)b.X, (float)b.Z));
            foreach (var b in Floor.BoxSpots) avoid.Add(new Vec2((float)b.X, (float)b.Z));
            foreach (var t in Floor.Traps) avoid.Add(new Vec2((float)t.PanelX, (float)t.PanelZ));
            for (int w = 0; w < Floor.Windows.Length; w++) avoid.Add(Floor.WindowGeo(w)[0]);
            avoid.Add(Floor.Copier);
            avoid.Add(Floor.PaMic);
            avoid.Add(new Vec2((float)Floor.Stairs.X, (float)Floor.Stairs.Z));
            avoid.Add(new Vec2((float)DeadlineTables.Safe.X, -10.3f));
            int k = 0;
            foreach (var wl in Floor.Walls)
            {
                // the solid spans (the gaps are doors and openings)
                var gaps = Floor.GapsFor(wl);
                gaps.Sort((p, q) => p[0].CompareTo(q[0]));
                var spans = new List<(double Lo, double Hi)>();
                double cur = wl.From;
                foreach (var g in gaps)
                {
                    if (g[0] > cur) spans.Add((cur, g[0]));
                    cur = Math.Max(cur, g[1]);
                }
                if (cur < wl.To) spans.Add((cur, wl.To));
                foreach (var (lo, hi) in spans)
                {
                    if (hi - lo < 3.0)
                        continue;
                    for (double a = lo + 1.5; a <= hi - 1.5; a += 8.0)
                    {
                        k++;
                        double side = k % 2 == 0 ? 1.0 : -1.0;
                        var f = Fittings[k % Fittings.Length];
                        var ms = Models.SizeOf(f.Model);
                        if (ms == Vector3.zero)
                            continue;
                        double depth = ms.x * f.H / Math.Max(0.01, ms.y);
                        double off = 0.15 + depth * 0.5 + 0.01;
                        var at = wl.Axis == "z" ? new Vec2((float)a, (float)(wl.Coord + side * off)) : new Vec2((float)(wl.Coord + side * off), (float)a);
                        bool clear = true;
                        foreach (var p in avoid)
                            if (Vec2.Distance(p, at) < 2.2f)
                                clear = false;
                        if (!clear || !Inside(at))
                            continue;
                        // the piece's front is its +X: turned to the wall's normal on this side
                        var n = wl.Axis == "z" ? new Vec2(0, (float)side) : new Vec2((float)side, 0);
                        double yaw = Math.Atan2(-n.Y, n.X) * 180.0 / Math.PI;
                        Put(m, f.Model, V(at.X, f.Y, at.Y), f.H, yaw);
                    }
                }
            }
        }

        /// <summary>Inside a room (not the cab / shaft / outside).</summary>
        static bool Inside(Vec2 p)
        {
            for (int r = 0; r < Floor.Rooms.Length; r++)
            {
                if (r == (int)Room.Cab)
                    continue;
                var R = Floor.Rooms[r];
                if (p.X > R.X0 + 0.1 && p.X < R.X1 - 0.1 && p.Y > R.Z0 + 0.1 && p.Y < R.Z1 - 0.1)
                    return true;
            }
            return false;
        }

        static void Street(Transform m)
        {
            var street = new GameObject("street").transform;
            street.SetParent(m, false);
            var asphalt = new Rgba(0.2f, 0.2f, 0.22f);
            var kerb = new Rgba(0.55f, 0.55f, 0.53f);
            // the lot, the pavement round the building (and in its light wells), the roads' lines
            Dress.Skin(B.Box(street, V(260, 0.1, 220), V(0, -0.09, -7), asphalt, default, false), "asphalt", 6f);
            Dress.Skin(B.Box(street, V(92, 0.1, 74), V(0, -0.065, -3), kerb, default, false), "concrete", 3f);
            var line = new Rgba(0.85f, 0.7f, 0.2f);
            for (double z = -90; z <= 70; z += 6)
                foreach (double x in new[] { -58.0, 58.0 })
                    B.Box(street, V(0.15, 0.02, 3.0), V(x, -0.03, z), line, default, false);
            for (double x = -110; x <= 110; x += 6)
                foreach (double z in new[] { -50.0, 48.0 })
                    B.Box(street, V(3.0, 0.02, 0.15), V(x, -0.03, z), line, default, false);
            if (!Dress.Has("kit/container"))
                return;
            // east road: the police cordon (the street shot looks up it)
            PutBox(street, "kit/police_car", V(51, 0, -20), V(2.0, 1.7, 5.2), 25);
            PutBox(street, "kit/police_interceptor", V(54, 0, -9), V(2.0, 1.7, 5.0), -35);
            PutBox(street, "kit/police_command", V(61, 0, 3), V(2.4, 2.7, 6.0), 0);
            PutBox(street, "kit/police_car", V(56, 0, 16), V(2.0, 1.7, 5.2), 160);
            Put(street, "kit/police_bike", V(48.5, 0, -3), 1.5, 70);
            for (int i = 0; i < 8; i++)
                Put(street, "kit/police_barricade", V(46.5, 0, -30 + i * 6.2), 1.0, 90);
            foreach (var c in new[] { V(49, 0, -26), V(49.6, 0, -25), V(50, 0, -12), V(47.5, 0, 6), V(52, 0, 9), V(50.8, 0, 10) })
                Put(street, "kit/cone", c, 0.75, c.X * 40);
            foreach (double z in new[] { -40.0, -36.0, 28.0, 32.0 })
                PutBox(street, "kit/jersey_barrier", V(50, 0, z), V(2.4, 1.1, 0.9), 90);
            // north: a row of containers across the road, a dumpster and drums by the vault
            for (int i = 0; i < 7; i++)
            {
                if (i == 3)
                    continue;
                PutBox(street, i % 3 == 1 ? "kit/container_open" : "kit/container", V(-36 + i * 12, 0, -60), V(9, 2.9, 3), i % 2 == 0 ? 0 : 180);
            }
            PutBox(street, "kit/container", V(-36, 2.9, -60), V(9, 2.9, 3), 0);
            PutBox(street, "kit/container", V(36, 2.9, -60), V(9, 2.9, 3), 180);
            PutBox(street, "kit/dumpster", V(-12, 0, -38), V(3.6, 1.6, 1.8), 0);
            PutBox(street, "kit/dumpster", V(20, 0, -38.2), V(3.6, 1.6, 1.8), 5);
            Put(street, "kit/drums", V(-16, 0, -38), 1.0, 30);
            Put(street, "kit/barrel", V(-17.6, 0, -37), 1.0, 0);
            Put(street, "kit/pallets", V(26, 0, -38), 1.0, 10);
            // west: a yard with a hangar, a generator, junk
            PutBox(street, "kit/hangar", V(-90, 0, -10), V(23, 11, 14), 90);
            PutBox(street, "kit/generator", V(-48, 0, -20), V(3.6, 1.75, 1.3), 90);
            Put(street, "kit/electric_box_b", V(-46.5, 0, 8), 2.0, 90);
            Put(street, "kit/ac_unit", V(-46.5, 0, 11), 1.5, 90);
            PutBox(street, "kit/dumpster", V(-48, 0, -40), V(3.6, 1.6, 1.8), 90);
            Put(street, "kit/bags_pallet", V(-47, 0, 26), 1.6, 15);
            // south: the security office's yard, an oil tank, a generator
            PutBox(street, "kit/oil_tank", V(-34, 0, 64), V(10, 6.4, 10), 0);
            PutBox(street, "kit/generator", V(18, 0, 34), V(3.6, 1.75, 1.3), 0);
            Put(street, "kit/wood_crate_sq", V(-14, 0, 34), 0.8, 20);
            Put(street, "kit/wood_crate", V(-15.5, 0, 35), 0.7, 70);
            // the perimeter: concrete fence panels round the lot (out of reach)
            Fence(street, -70, -70, -70, 66);
            Fence(street, 70, -70, 70, 66);
            Fence(street, -70, -70, 70, -70);
            Fence(street, -70, 66, -8, 66);
            Fence(street, 8, 66, 70, 66);
        }

        /// <summary>A line of concrete fence panels from (x0, z0) to (x1, z1).</summary>
        static void Fence(Transform m, double x0, double z0, double x1, double z1)
        {
            var a = V(x0, 0, z0);
            var d = V(x1 - x0, 0, z1 - z0);
            double len = d.Length();
            int n = Math.Max(1, (int)Math.Round(len / 5.6));
            double yaw = Math.Atan2(-d.Z, d.X) * 180.0 / Math.PI;   // (the panel's long side, its own Z, along a -> b)
            for (int i = 0; i < n; i++)
                PutBox(m, "kit/concrete_fence", a + d * (float)((i + 0.5) / n), V(0.5, 2.6, len / n), yaw + 90);
        }
    }
}
