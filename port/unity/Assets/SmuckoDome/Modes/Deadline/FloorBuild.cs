using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Cards P4-DL-33/34 (placeholder look): games/deadline/floor.gd:433-860 build() on every peer: the room slabs, the
    /// walls with their door / window / stairs gaps, the invisible lids over the inside walls, the doors (one collider
    /// each, hidden when bought), the elevator door, windows (sill, player-only barrier, 5 planks), the stairwell and the
    /// shaft, the furniture colliders (cubicle islands, tall rows, the copier, racks, desks, counters, perk machines),
    /// the balcony and the security office. Colliders are the Godot ones; looks are plain coloured boxes (art is tabled).
    /// </summary>
    public sealed partial class FloorBuild
    {
        static readonly Rgba Carpet = new Rgba(0.32f, 0.34f, 0.38f);
        static readonly Rgba OfficeWall = new Rgba(0.82f, 0.82f, 0.78f);
        static readonly Rgba DoorCol = new Rgba(0.55f, 0.42f, 0.28f);
        static readonly Rgba Steel = new Rgba(0.6f, 0.62f, 0.66f);
        public readonly List<GameObject> Doors = new List<GameObject>();
        public GameObject? Elevator;
        public readonly List<List<GameObject>> Boards = new List<List<GameObject>>();
        public readonly List<GameObject> PerkMachines = new List<GameObject>();
        public GameObject? Shaft;
        /// <summary>floor.gd:436-442 out["floors"]: one slab per room (game.gd _set_wet makes them slippery).</summary>
        public readonly List<GameObject> Floors = new List<GameObject>();
        PhysicsMaterial? _wetMat;
        bool _wet;

        /// <summary>game.gd:2818-2830 _set_wet on the slabs.</summary>
        public void SetWet(bool on)
        {
            if (on == _wet)
                return;
            _wet = on;
            _wetMat ??= new PhysicsMaterial("wet carpet") { dynamicFriction = 0.15f, staticFriction = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach (var f in Floors)
            {
                if (f == null)
                    continue;
                var mark = f.GetComponent<SmuckoDome.Game.World.SlipperyGround>();
                if (on && mark == null)
                    f.AddComponent<SmuckoDome.Game.World.SlipperyGround>();
                else if (!on && mark != null)
                    UnityEngine.Object.DestroyImmediate(mark);
                foreach (var c in f.GetComponentsInChildren<Collider>())
                    c.sharedMaterial = on ? _wetMat : null;
            }
        }

        public static FloorBuild Build(Transform m)
        {
            var o = new FloorBuild();
            for (int r = 0; r < Floor.Rooms.Length; r++)
            {
                if (r == (int)Room.Cab)
                    continue;
                var R = Floor.Rooms[r];
                var slab = Box(m, new Vec3(R.X1 - R.X0, 0.4f, R.Z1 - R.Z0), new Vec3((R.X0 + R.X1) * 0.5f, -0.2f, (R.Z0 + R.Z1) * 0.5f), Carpet);
                o.Floors.Add(slab);
                if (LabRoom(r))   // (map pass 1: lab tiles in the lab rooms, worn concrete in the offices)
                    Dress.Skin(slab, "floor_tile", 2f);
                else
                    Dress.Skin(slab, "concrete_c", 3f, new Color(0.62f, 0.62f, 0.64f));
            }
            Dress.Skin(Box(m, new Vec3(4, 0.4f, 4), new Vec3(0, -0.2f, 19), Steel), "grating", 1f);          // elevator cab floor
            Dress.Skin(Box(m, new Vec3(14, 0.4f, 8), new Vec3(0, -0.2f, 26), Carpet), "concrete_c", 3f, new Color(0.62f, 0.62f, 0.64f));        // security office floor
            var sc = Floor.Security;
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(14, 3, 0.3f), sc + new Vec3(0, 1.5f, 4));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(0.3f, 3, 8), sc + new Vec3(-7, 1.5f, 0));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(0.3f, 3, 8), sc + new Vec3(7, 1.5f, 0));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(14, 3, 0.3f), sc + new Vec3(0, 1.5f, -4));
            foreach (var wl in Floor.Walls)
                WallLine(m, wl, OfficeWall, Floor.WallH, "concrete_b");
            foreach (var wl in Floor.Outer)
                WallLine(m, wl, new Rgba(0.7f, 0.74f, 0.8f), Floor.WallH + 0.6, "concrete");
            // the invisible player-only lid over every inside wall up to 4.9 m (floor.gd:463-475)
            foreach (var wl in Floor.Walls)
            {
                float a = wl.From, b = wl.To, c = wl.Coord;
                float hgt = 4.9f - (float)(Floor.WallH - 0.2);
                float y = (float)(Floor.WallH - 0.2) + hgt * 0.5f;
                if (wl.Axis == "z")
                    SmuckoDome.Game.World.Build.Barrier(m, new Vec3(b - a + 0.3f, hgt, 0.3f), new Vec3((a + b) * 0.5f, y, c));
                else
                    SmuckoDome.Game.World.Build.Barrier(m, new Vec3(0.3f, hgt, b - a + 0.3f), new Vec3(c, y, (a + b) * 0.5f));
            }
            foreach (var d in Floor.Doors)
                o.Doors.Add(Door(m, d, DoorCol));
            o.Elevator = Door(m, Floor.ElevatorDoor, Steel);
            for (int w = 0; w < Floor.Windows.Length; w++)
                o.Boards.Add(Window(m, w));
            var st = new Vec3((float)Floor.Stairs.X, 0, 17.0f);
            Box(m, new Vec3(2.0f, (float)Floor.WallH, 0.12f), st + new Vec3(0, (float)Floor.WallH * 0.5f, 0.12f), new Rgba(0.55f, 0.15f, 0.12f));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(2.2f, 3.0f, 0.4f), st + new Vec3(0, 1.5f, -0.1f));
            o.Shaft = Box(m, new Vec3(2.6f, (float)Floor.WallH, 0.1f), new Vec3(-7.0f, (float)Floor.WallH * 0.5f, 16.88f), Steel, false);
            o.Furniture(m);
            Balcony(m);
            if (SmuckoDome.Game.World.Build.Draws)
            {
                WallProps(m);
                Street(m);
            }
            return o;
        }

        /// <summary>The rooms that are labs (lab floor tiles): the prototype lab, pharmacy, quarantine, specimen vault, server
        /// room and IT closet.</summary>
        static bool LabRoom(int r) => r == (int)Room.Copy || r == (int)Room.Accounting || r == (int)Room.Hr || r == (int)Room.Archives
            || r == (int)Room.Server || r == (int)Room.It;

        static GameObject Box(Transform m, Vec3 size, Vec3 pos, Rgba col, bool collide = true, Vec3 rot = default) =>
            SmuckoDome.Game.World.Build.Box(m, size, pos, col, rot, collide);

        /// <summary>floor.gd:582-618 _wall_line: pieces between the gaps, a header over each gap.</summary>
        static void WallLine(Transform m, WallLine wl, Rgba col, double h, string surface)
        {
            double a = wl.From, b = wl.To;
            var gaps = Floor.GapsFor(wl);
            gaps.Sort((p, q) => p[0].CompareTo(q[0]));
            double cur = a;
            var pieces = new List<(double Lo, double Hi, bool Header)>();
            foreach (var g in gaps)
            {
                if (g[0] > cur)
                    pieces.Add((cur, g[0], false));
                cur = Math.Max(cur, g[1]);
                pieces.Add((g[0], g[1], true));
            }
            if (cur < b)
                pieces.Add((cur, b, false));
            double c = wl.Coord;
            foreach (var (lo0, hi0, header) in pieces)
            {
                double lo = lo0, hi = hi0;
                double y0 = header ? 2.2 : 0.0;
                double hh = h - y0;
                if (hh <= 0.05 || hi - lo < 0.01)
                    continue;
                if (!header)
                {
                    lo -= Math.Abs(lo - a) < 1e-6 ? 0.15 : 0.0;
                    hi += Math.Abs(hi - b) < 1e-6 ? 0.15 : 0.0;
                }
                double mid = (lo + hi) * 0.5;
                var size = wl.Axis == "z" ? new Vec3((float)(hi - lo), (float)hh, 0.3f) : new Vec3(0.3f, (float)hh, (float)(hi - lo));
                var pos = wl.Axis == "z" ? new Vec3((float)mid, (float)(y0 + hh * 0.5), (float)c) : new Vec3((float)c, (float)(y0 + hh * 0.5), (float)mid);
                Dress.Skin(Box(m, size, pos, col), surface, 2.5f, new Color(col.R, col.G, col.B) * 1.25f);
            }
        }

        /// <summary>floor.gd:620-665 _door: one collider (a debris heap is thicker).</summary>
        static GameObject Door(Transform m, DoorRow d, Rgba col)
        {
            var c = Floor.DoorCenter(d);
            float along = d.To - d.From;
            bool debris = d.Debris;
            float th = debris ? (float)Floor.DebrisD : 0.12f;
            var size = d.Axis == "z" ? new Vec3(along, 2.2f, th) : new Vec3(th, 2.2f, along);
            return Box(m, size, new Vec3(c.X, 1.1f, c.Y), debris ? new Rgba(0.42f, 0.36f, 0.3f) : col);
        }

        /// <summary>floor.gd:667-692 _window: sill, a player-only barrier, the planks (looks).</summary>
        static List<GameObject> Window(Transform m, int w)
        {
            var g = Floor.WindowGeo(w);
            Vec2 p = g[0], nrm = g[1], al = g[2];
            var bas = new Vec3(p.X, 0, p.Y);
            Vec3 Along(float len, float hh, float th) => al.X != 0f ? new Vec3(len, hh, th) : new Vec3(th, hh, len);
            Dress.Skin(Box(m, Along(2.0f, 0.35f, 0.34f), bas + new Vec3(0, 0.175f, 0), new Rgba(0.55f, 0.57f, 0.6f)), "concrete", 1f);
            SmuckoDome.Game.World.Build.Barrier(m, Along(2.0f, 3.4f, 0.5f), bas + new Vec3(0, 1.7f, 0));
            var planks = new List<GameObject>();
            if (!SmuckoDome.Game.World.Build.Draws)
                return planks;
            for (int k = 0; k < Floor.BoardsPerWindow; k++)
            {
                float y = 0.55f + k * 0.33f;
                float tilt = (k * 37 % 11 - 5) * 2.0f;
                var rot = al.X != 0f ? new Vec3(0, 0, tilt) : new Vec3(tilt, 0, 0);
                planks.Add(Box(m, Along(2.15f, 0.2f, 0.06f), bas + new Vec3(-nrm.X, 0, -nrm.Y) * 0.2f + new Vec3(0, y, 0), new Rgba(0.62f, 0.45f, 0.28f), false, rot));
            }
            return planks;
        }

        /// <summary>floor.gd:695-783 _furniture's colliders (the dressing is left out: art is tabled).</summary>
        void Furniture(Transform m)
        {
            for (int i = 0; i < Floor.Blocks.Length; i++)
            {
                if (i >= 6)
                    break;
                AddCube(m, Floor.Blocks[i]);
            }
            foreach (var b in Floor.Cubes)
                AddCube(m, b);
            // (map pass 1: the Sickhead lab / Industrial Set pieces stretched into each collider; the boxes without them)
            foreach (var t in Floor.TallRows)
            {
                var row = Box(m, new Vec3(t.X1 - t.X0 - 0.1f, (float)t.Height, t.Z1 - t.Z0 - 0.1f), new Vec3((t.X0 + t.X1) * 0.5f, (float)t.Height * 0.5f, (t.Z0 + t.Z1) * 0.5f), t.Color);
                if (t.Height >= 2.0 && t.Color.R > 0.3f)
                    Dress.Tile(row, "lab/shelves", 2.7f);                // the vault's racks
                else if (t.Height >= 2.0)
                    Dress.Tile(row, "kit/electric_box_b", 1.0f);         // the server room's cabinets
                else
                    Dress.Tile(row, "lab/crate_long", 1.3f, 90f);        // low benches and counters
            }
            Dress.Tile(Box(m, new Vec3(5.8f, 0.8f, 1.8f), new Vec3(-6, 0.4f, -12), new Rgba(0.45f, 0.3f, 0.2f)), "lab/crate_long", 1.3f, 90f);            // conference table
            Dress.Fit(Box(m, new Vec3(2.8f, 1.5f, 1.8f), new Vec3(8.5f, 0.75f, -16.0f), new Rgba(0.24f, 0.26f, 0.28f)), "kit/generator");     // THE AUGMENTOR
            foreach (float zc in new[] { -10.5f, -14.5f })
                Dress.Tile(Box(m, new Vec3(3.8f, 2.1f, 0.9f), new Vec3(21, 1.05f, zc), new Rgba(0.15f, 0.16f, 0.2f)), "kit/electric_box_b", 1.0f);        // server racks
            Dress.Tile(Box(m, new Vec3(3.8f, 0.85f, 1.8f), new Vec3(-18, 0.425f, -12), new Rgba(0.35f, 0.22f, 0.14f)), "lab/crate_long", 1.3f, 90f);       // boss's desk
            Dress.Tile(Box(m, new Vec3(1.8f, 0.95f, 2.8f), new Vec3(-23.1f, 0.475f, 14.5f), new Rgba(0.75f, 0.72f, 0.66f)), "lab/crate_short", 0.95f);  // counter
            Dress.Tile(Box(m, new Vec3(5.8f, 1.05f, 0.9f), new Vec3(0, 0.525f, 9.5f), new Rgba(0.5f, 0.35f, 0.25f)), "kit/jersey_barrier", 2.0f);         // reception desk: a checkpoint
            Dress.Skin(Box(m, new Vec3(1.8f, 2.0f, 3.8f), new Vec3(23.1f, 1.0f, 11), new Rgba(0.75f, 0.8f, 0.85f)), "concrete", 1.5f);          // stalls
            foreach (var pk in Floor.Perks)
            {
                var pos = new Vec3((float)pk.X, 0, (float)pk.Z);
                var col = Floor.PerkCol.TryGetValue(pk.Name, out var pc) ? pc : new Rgba(0.6f, 0.6f, 0.6f);
                PerkMachines.Add(Box(m, new Vec3(0.9f, 1.9f, 0.7f), pos + new Vec3(0, 0.95f, 0), col, true, new Vec3(0, (float)pk.Yaw, 0)));
            }
            if (SmuckoDome.Game.World.Build.Draws)
                foreach (var t in Floor.Traps)
                    Box(m, new Vec3(0.4f, 0.5f, 0.4f), new Vec3((float)t.PanelX, 1.3f, (float)t.PanelZ), new Rgba(0.85f, 0.15f, 0.12f), false);
        }

        static void AddCube(Transform m, int[] b)
        {
            float cx = (b[0] + b[1]) * 0.5f, cz = (b[2] + b[3]) * 0.5f;
            Dress.Tile(Box(m, new Vec3(b[1] - b[0] - 0.2f, 1.25f, b[3] - b[2] - 0.2f), new Vec3(cx, 0.625f, cz), new Rgba(0.55f, 0.6f, 0.66f)), "lab/pallet_load", 1.6f);   // (map pass 1: loaded pallets)
        }

        /// <summary>floor.gd:809-830 _balcony: the glass deck over the Farm and its rails (player-only).</summary>
        static void Balcony(Transform m)
        {
            var lo = Floor.BalconyLo;
            var hi = Floor.BalconyHi;
            float y = (float)Floor.BalconyY;
            var c = new Vec3((lo.X + hi.X) * 0.5f, y, (lo.Y + hi.Y) * 0.5f);
            Box(m, new Vec3(hi.X - lo.X, 0.3f, hi.Y - lo.Y), c - new Vec3(0, 0.15f, 0), new Rgba(0.75f, 0.85f, 0.95f, 0.55f));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(hi.X - lo.X, 2.0f, 0.2f), new Vec3(c.X, y + 1.0f, hi.Y));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(hi.X - lo.X, 2.0f, 0.2f), new Vec3(c.X, y + 1.0f, lo.Y));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(0.2f, 2.0f, hi.Y - lo.Y), new Vec3(lo.X, y + 1.0f, c.Z));
            SmuckoDome.Game.World.Build.Barrier(m, new Vec3(0.2f, 2.0f, hi.Y - lo.Y), new Vec3(hi.X, y + 1.0f, c.Z));
        }

        /// <summary>game.gd:3648-3658 _door_node / 803-810 _elevator_node: a door shows and collides only when closed.</summary>
        public static void SetClosed(GameObject? n, bool closed)
        {
            if (n == null)
                return;
            foreach (var r in n.GetComponentsInChildren<Renderer>(true))
                r.enabled = closed;
            foreach (var c in n.GetComponentsInChildren<Collider>(true))
                c.enabled = closed;
        }
    }
}
