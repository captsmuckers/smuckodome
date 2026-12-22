using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-12: scripts/modes/kart/alley.gd, GRIDLOCK (Godot's Back Alley 500) (the fenced alleys, the Kowalskis' garage and its doors,
    /// the Nguyens' pool, the garbage truck). The data and queries (pool, bot_hold, keep_away, the static truck obstacle)
    /// are Core's <see cref="AlleyTrack"/>; this view writes the door clock into it every tick.
    /// </summary>
    public sealed class AlleyView : TrackView
    {
        /// <summary>alley.gd:7 WALL_H.</summary>
        const double WallH = 1.9;
        /// <summary>alley.gd:10 POOL_Y.</summary>
        const double PoolY = -0.6;

        /// <summary>alley.gd:15 doors: [prop, closed position (origin, yaw radians)].</summary>
        readonly List<(IEntity? Prop, Vec3 Pos, double Yaw)> _doors = new List<(IEntity?, Vec3, double)>();
        /// <summary>alley.gd:17 _door_open.</summary>
        bool _doorOpen = true;
        /// <summary>alley.gd:19 truck.</summary>
        public IEntity? Truck;

        AlleyTrack A => (AlleyTrack)T;

        // ------------------------------------------------------------------ building

        /// <summary>alley.gd:61-76 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildFloor();
            BuildFlatRoad(Col(0.42, 0.42, 0.43), false);
            // a drain line down the middle of every alley
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                Box(V3(0.5, 0.02, a.DistanceTo(b)), W3((a + b) * 0.5f, 0.06), Col(0.32, 0.32, 0.34), Yaw(GdMath.RadToDeg(YawOf(b - a))), false);
            }
            BuildFlatPath(T.Shortcuts[0], Col(0.62, 0.6, 0.56));
            BuildFlatPath(T.Shortcuts[1], Col(0.85, 0.8, 0.7), T.IsWater);
            BuildWalls();
            BuildGarage();
            BuildPool();
            BuildYards();
            Hint("GARBAGE DAY ALLEY", V3(96, 3.6, -100), 56, Col(0.8, 1, 0.6), 35.0);
        }

        /// <summary>alley.gd:79-87 _build_floor: lawns everywhere, with a hole for the pool.</summary>
        void BuildFloor()
        {
            var lo = V(-80, -170);
            var hi = V(180, 110);
            var g = Grass;
            var pl = AlleyTrack.PoolLo;
            var ph = AlleyTrack.PoolHi;
            Box(V3(pl.X - lo.X, 1, hi.Y - lo.Y), V3((lo.X + pl.X) * 0.5, -0.5, (lo.Y + hi.Y) * 0.5), g);
            Box(V3(hi.X - ph.X, 1, hi.Y - lo.Y), V3((ph.X + hi.X) * 0.5, -0.5, (lo.Y + hi.Y) * 0.5), g);
            Box(V3(ph.X - pl.X, 1, pl.Y - lo.Y), V3((pl.X + ph.X) * 0.5, -0.5, (lo.Y + pl.Y) * 0.5), g);
            Box(V3(ph.X - pl.X, 1, hi.Y - ph.Y), V3((pl.X + ph.X) * 0.5, -0.5, (ph.Y + hi.Y) * 0.5), g);
        }

        /// <summary>alley.gd:90-109 _build_walls: fences and walls along both sides of every alley (mitred at the corners),
        /// with gaps where the shortcuts leave.</summary>
        void BuildWalls()
        {
            int n = Wp.Count;
            double off = W * 0.5 + 0.3;
            (Rgba C, double H)[] looks = { (Col(0.6, 0.45, 0.3), 1.0), (Col(0.62, 0.32, 0.25), 1.15), (Col(0.85, 0.85, 0.82), 0.9), (Col(0.5, 0.36, 0.24), 1.0) };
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
                    var lk = looks[(i * 2 + (side > 0 ? 1 : 0)) % looks.Length];
                    WallRun(a, b, lk.C, WallH * lk.H);
                }
            }
        }

        /// <summary>alley.gd:112-132 _wall_run: one straight run of wall, in 2 m pieces, skipping pieces where a shortcut
        /// passes (consecutive kept pieces merged into one box).</summary>
        void WallRun(Vec2 a, Vec2 b, Rgba col, double hgt)
        {
            double L = a.DistanceTo(b);
            int k = Math.Max(1, (int)Math.Ceiling(L / 2.0));
            var d = (b - a) / (float)L;
            double yaw = GdMath.RadToDeg(YawOf(d));
            int i = 0;
            while (i < k)
            {
                // merge consecutive kept pieces into one box
                int j = i;
                while (j < k && KeepPiece(a.Lerp(b, (j + 0.5) / k)))
                    j += 1;
                if (j > i)
                {
                    var p0 = a.Lerp(b, (double)i / k);
                    var p1 = a.Lerp(b, (double)j / k);
                    Box(V3(0.3, hgt, p0.DistanceTo(p1) + 0.3), W3((p0 + p1) * 0.5f, hgt * 0.5), col, Yaw(yaw));
                    // a cap rail on top (fence look)
                    Box(V3(0.42, 0.08, p0.DistanceTo(p1) + 0.3), W3((p0 + p1) * 0.5f, hgt + 0.04), col.Darkened(0.25), Yaw(yaw), false);
                    i = j;
                }
                else
                    i += 1;
            }
        }

        /// <summary>alley.gd:135-141 _keep_piece.</summary>
        bool KeepPiece(Vec2 p)
        {
            foreach (var sc in T.Shortcuts)
            {
                var pts = sc.Pts;
                for (int q = 0; q < pts.Count - 1; q++)
                    if (Seg(p, pts[q], pts[q + 1]).D < sc.W * 0.5 + 0.9)
                        return false;
            }
            return true;
        }

        /// <summary>alley.gd:144-160 _build_garage: the Kowalskis' garage (solid side walls and roof; the doors are props).</summary>
        void BuildGarage()
        {
            var c = AlleyTrack.GarageC;
            var f = AlleyTrack.GarageDir;
            var r = new Vec2(-f.Y, f.X);
            double yaw = GdMath.RadToDeg(YawOf(f));
            double L = 9.0;
            foreach (double side in new[] { -1.0, 1.0 })
                Box(V3(0.35, 3.0, L), W3(c + r * (float)side * 2.9f, 1.5), Col(0.8, 0.78, 0.72), Yaw(yaw));
            Box(V3(6.4, 0.3, L + 0.6), W3(c, 3.15), Col(0.45, 0.3, 0.25), Yaw(yaw));
            // door frames
            foreach (double end in new[] { -1.0, 1.0 })
                Box(V3(6.2, 0.4, 0.4), W3(c + f * (float)end * (float)L * 0.5f, 2.8), Col(0.9, 0.9, 0.88), Yaw(yaw), false);
            Box(V3(5.4, 0.03, L), W3(c, 0.04), Col(0.55, 0.55, 0.56), Yaw(yaw), false);
            Hint("THE KOWALSKIS' GARAGE", W3(c - f * 7.0f + r * 5.0f, 3.8), 44, Col(1, 0.8, 0.5), 35.0);
            // junk along the inside walls (visual)
            Model("furniture/washer", W3(c + r * 2.2f + f * 2.0f), V3(0.9, 0, 0), yaw + 90.0);
            Model("survival/barrel", W3(c - r * 2.2f - f * 1.5f), V3(0, 1.0, 0), 0.0);
        }

        /// <summary>alley.gd:163-189 _build_pool: the pool (solid floor), the hedge along the deck, the yard's far fence.</summary>
        void BuildPool()
        {
            var pl = AlleyTrack.PoolLo;
            var ph = AlleyTrack.PoolHi;
            double cx = (pl.X + ph.X) * 0.5;
            double cz = (pl.Y + ph.Y) * 0.5;
            double sx = ph.X - pl.X;
            double sz = ph.Y - pl.Y;
            Box(V3(sx, 0.4, sz), V3(cx, -2.6, cz), Col(0.55, 0.75, 0.85));
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Box(V3(0.2, 2.6, sz), V3(cx + side * sx * 0.5, -1.3, cz), Col(0.5, 0.75, 0.9), Vec3.Zero, false);
                Box(V3(sx, 2.6, 0.2), V3(cx, -1.3, cz + side * sz * 0.5), Col(0.5, 0.75, 0.9), Vec3.Zero, false);
            }
            Box(V3(sx, 0.05, sz), V3(cx, PoolY, cz), Col(0.25, 0.6, 0.95, 0.75), Vec3.Zero, false);
            // white coping round the edge
            Box(V3(0.4, 0.06, sz + 0.8), V3(pl.X - 0.2, 0.03, cz), White, Vec3.Zero, false);
            Box(V3(0.4, 0.06, sz + 0.8), V3(ph.X + 0.2, 0.03, cz), White, Vec3.Zero, false);
            // a hedge keeps the deck narrow on the other side
            Collider(V3(1.0, 1.2, 26.0), V3(89.8, 0.6, -26.0));
            if (Draws)
            {
                int placed = 0;
                for (int k = 0; k < 6; k++)
                    if (Model("platformer/hedge", V3(89.8, 0, -37.0 + k * 4.4), V3(1.2, 1.3, 4.6), 0.0, true) != null)
                        placed += 1;
                if (placed == 0)
                    Box(V3(1.0, 1.2, 26.0), V3(89.8, 0.6, -26.0), Col(0.2, 0.45, 0.2), Vec3.Zero, false);
            }
            // the far fence of the yard
            Box(V3(0.3, WallH, 48.0), V3(105.5, WallH * 0.5, -26.0), Col(0.6, 0.45, 0.3));
            Model("furniture/loungeChair", V3(103.5, 0, -30), V3(0.8, 0, 0), 90.0);
            Model("furniture/loungeChair", V3(103.5, 0, -22), V3(0.8, 0, 0), 90.0);
            Hint("THE NGUYENS' POOL\nNO RUNNING (OR KARTS)", V3(99, 2.8, -44), 44, Col(0.6, 0.9, 1), 35.0);
        }

        /// <summary>alley.gd:192-228 _build_yards: houses backing onto the alleys, sheds, clotheslines (seeded; every draw
        /// kept, visual or not, so the sheds land the same everywhere).</summary>
        void BuildYards()
        {
            var rng = new GodotRng(5150);
            var placed = new List<Vec2>();
            int n = Wp.Count;
            Rgba[] shedCols = { Col(0.75, 0.3, 0.25), Col(0.4, 0.55, 0.7), Col(0.85, 0.8, 0.6) };
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                var d = b - a;
                double L = d.LengthGd();
                var f = d / (float)L;
                var r = new Vec2(-f.Y, f.X);
                double k = 8.0;
                while (k < L - 6.0)
                {
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        var outv = r * (float)side;
                        var pos = a + f * (float)k + outv * (float)(W * 0.5 + 12.0);
                        if (!YardOk(pos, placed))
                            continue;
                        placed.Add(pos);
                        // the house faces away from the alley; its back yard (and shed) is on our side
                        House(pos, outv, pos, f, rng, false);
                        var shed = pos - outv * 6.5f + f * rng.RandfRange(-3.0f, 3.0f);
                        if (rng.Randf() < 0.5 && RoadDist(shed) > W * 0.5 + 2.5 && ShortcutDist(shed) > 4.0)
                            Box(V3(2.4, 2.2, 2.0), W3(shed, 1.1), shedCols[rng.Randi() % 3u], Yaw(GdMath.RadToDeg(YawOf(f))));
                        else if (RoadDist(shed) > W * 0.5 + 1.5)
                        {
                            // a clothesline with the washing out
                            var p0 = shed - f * 2.5f;
                            var p1 = shed + f * 2.5f;
                            Box(V3(0.08, 2.0, 0.08), W3(p0, 1.0), DarkWood, Vec3.Zero, false);
                            Box(V3(0.08, 2.0, 0.08), W3(p1, 1.0), DarkWood, Vec3.Zero, false);
                            Box(V3(0.02, 0.02, 5.0), W3(shed, 1.9), White, Yaw(GdMath.RadToDeg(YawOf(f))), false);
                            for (int q = 0; q < 4; q++)
                            {
                                var cp = p0.Lerp(p1, (q + 0.6) / 4.6);
                                // (the hue is drawn even where nothing draws: it keeps the generator in step)
                                Box(V3(0.05, 0.7, 0.8), W3(cp, 1.5), Rgba.FromHsv(rng.Randf(), 0.5, 0.95), Yaw(GdMath.RadToDeg(YawOf(f))), false);
                            }
                        }
                    }
                    k += 16.0;
                }
            }
        }

        /// <summary>alley.gd:231-241 _yard_ok.</summary>
        bool YardOk(Vec2 pos, List<Vec2> placed)
        {
            if (RoadDist(pos) < W * 0.5 + 10.0 || ShortcutDist(pos) < 9.0)
                return false;
            var pl = AlleyTrack.PoolLo;
            var ph = AlleyTrack.PoolHi;
            if (pos.X > pl.X - 12.0 && pos.X < ph.X + 8.0 && pos.Y > pl.Y - 8.0 && pos.Y < ph.Y + 8.0)
                return false;
            if (pos.DistanceTo(AlleyTrack.GarageC) < 12.0 || pos.DistanceTo(V(0, 14)) < 12.0)
                return false;
            foreach (var q in placed)
                if (pos.DistanceTo(q) < 14.0)
                    return false;
            return true;
        }

        // ------------------------------------------------------------------ server

        /// <summary>alley.gd:246-265 server_props: curb cans, the garage doors, the garbage truck, the bins.</summary>
        public override void ServerProps()
        {
            SpawnCurbProps();
            // The garage doors (closed position: across each end)
            _doors.Clear();
            foreach (double end in new[] { -1.0, 1.0 })
            {
                var p = AlleyTrack.GarageC + AlleyTrack.GarageDir * (float)end * 4.3f;
                double yaw = YawOf(AlleyTrack.GarageDir);
                var origin = W3(p, 1.3);
                var dr = M.SpawnProp(origin, yaw, new GdDict<string, object?>
                {
                    ["size"] = KartRaceMode.VecData(V3(5.4, 2.6, 0.2)), ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
                    ["mass"] = 200.0, ["color"] = KartRaceMode.ColorData(Col(0.92, 0.92, 0.9)), ["name"] = "",
                });
                _doors.Add((dr, origin, yaw));
            }
            // Garbage day: the truck parked half across the long alley
            Truck = M.SpawnProp(W3(AlleyTrack.Truck, 1.4), 0.0, new GdDict<string, object?>
            {
                ["size"] = KartRaceMode.VecData(V3(2.4, 2.8, 6.4)), ["frozen"] = true,
                ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 2000.0, ["model"] = "car/garbage-truck", ["model_yaw"] = 0.0, ["name"] = "",
                ["hull"] = true, ["hull_opts"] = new GdDict<string, object?> { ["slice"] = 1.0, ["band"] = 0.5, ["floor"] = 0.35 },
            });   // (its own shape: the box ran a metre over the cab)
            // Bins out for collection all along the alleys
            for (int k = 0; k < 6; k++)
            {
                var a = Wp[5];
                var b = Wp[6];
                var p = a.Lerp(b, 0.5 + k * 0.06) + new Vec2(1.0f, 0) * (float)(W * 0.5 - 0.7);
                M.SpawnProp(W3(p, 0.5), 0.0, new GdDict<string, object?>
                {
                    ["shape"] = "cyl", ["radius"] = 0.35, ["height"] = 0.95, ["mass"] = 8.0, ["fragility"] = 0.0,
                    ["color"] = KartRaceMode.ColorData(Col(0.25, 0.35, 0.6)), ["model"] = "furniture/trashcan", ["name"] = "",
                });
            }
        }

        /// <summary>alley.gd:268-285 tick: garage doors open 4 s, shut 2.5 s, on a loop (they rise and fall over half a
        /// second). The clock and openness go to Core's track (bot_hold reads them).</summary>
        public override void Tick(double dt)
        {
            var at = A;
            at.DoorT += dt;
            double cyc = GdMath.FMod(at.DoorT, 6.5);
            double up = 1.0;
            if (cyc > 4.0)
            {
                up = 1.0 - GdMath.SmoothStep(4.0, 4.5, cyc);
                if (cyc > 6.0)
                    up = GdMath.SmoothStep(6.0, 6.5, cyc);
            }
            at.DoorUp = up;
            bool open = cyc < 4.25 || cyc > 6.25;
            if (open != _doorOpen)
            {
                _doorOpen = open;
                M.Snd("kart_door", W3(AlleyTrack.GarageC, 1.5), 1.0, open ? 0.9 : 0.7);
            }
            foreach (var d in _doors)
            {
                if (d.Prop != null && d.Prop.Valid)
                {
                    d.Prop.Position = d.Pos + GdVec.Up * (float)(up * 2.7);
                    d.Prop.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)d.Yaw);
                }
            }
        }
    }
}
