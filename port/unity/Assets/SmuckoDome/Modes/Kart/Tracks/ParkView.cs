using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-18: scripts/modes/kart/park.gd:213-516, PINECONE PARK's build over S-BLD-MESH: the heightmap ground (a static
    /// mesh collider over Core's <see cref="ParkTrack.H"/>, Godot's HeightMapShape3D) with its vertex-coloured lawn, the
    /// road and the BMX trail draped over it (ribbons, mitred at the corners), the duck pond jump, the pines and the park
    /// furniture; on the server the mower crossing Sledding Hill and the footballs.
    /// </summary>
    public sealed class ParkView : TrackView
    {
        ParkTrack P => (ParkTrack)T;
        IEntity? _mower;
        readonly List<IEntity?> _balls = new List<IEntity?>();
        double _mowT;

        static int Idx(int ix, int iz) => iz * ParkTrack.NX + ix;

        protected override void BuildScene()
        {
            BuildGround();
            BuildRoad();
            BuildTrail();
            BuildJump();
            BuildScenery();
            if (Draws)
                EdgeScatter(7301, GreenScatter, 1.9, 4.5, 0.6);   // (ground pass: tufts and flowers along the road; visual only)
        }

        /// <summary>Ground pass: the lawn mesh takes the grass surface, laid every 5 m (its vertex colours drop: the texture
        /// carries the variation). Nothing without the surface.</summary>
        void GrassLawn(UnityEngine.GameObject? g)
        {
            var mat = Dress.Surface("kart_grass");
            if (g == null || mat == null || g.GetComponent<UnityEngine.MeshFilter>() is not UnityEngine.MeshFilter mf || mf.sharedMesh == null)
                return;
            var m = mf.sharedMesh;
            var v = m.vertices;
            var uv = new UnityEngine.Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
                uv[i] = new UnityEngine.Vector2(v[i].x / 5f, v[i].z / 5f);
            m.uv = uv;
            m.RecalculateTangents();
            g.GetComponent<UnityEngine.MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>park.gd:221-276 _build_ground: the heightmap collider, a skirt far below, the lawn mesh, the pond.</summary>
        void BuildGround()
        {
            var h = P.H;
            MeshBuild.HeightField(Root, h, ParkTrack.NX, ParkTrack.NZ, ParkTrack.Cell, ParkTrack.Origin);
            // a big flat skirt far below, so nothing falls forever off the edge
            Box(V3(600, 1, 600), V3(0, -6.0, -50), Grass.Darkened(0.3f));
            if (!Draws)
                return;
            var mb = new MeshBuilder();
            int nx = ParkTrack.NX, nz = ParkTrack.NZ;
            double cell = ParkTrack.Cell;
            for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    var q = new int[4];
                    int[][] cs = { new[] { 0, 0 }, new[] { 1, 0 }, new[] { 1, 1 }, new[] { 0, 1 } };
                    for (int c = 0; c < 4; c++)
                    {
                        int jx = ix + cs[c][0], jz = iz + cs[c][1];
                        double y = h[Idx(jx, jz)];
                        double px = ParkTrack.Origin.X + jx * cell;
                        double pz = ParkTrack.Origin.Y + jz * cell;
                        double shade = 0.93 + 0.07 * Math.Sin(px * 0.37 + pz * 0.21) * Math.Sin(pz * 0.29 - px * 0.13);
                        var col = Grass.Lerp(Col(0.45, 0.68, 0.3), GdMath.Clamp(y / 10.0, 0.0, 1.0));
                        col = new Rgba((float)(col.R * shade), (float)(col.G * shade), (float)(col.B * shade), (float)(col.A * shade));
                        if (y < -0.3)
                            col = Col(0.45, 0.38, 0.25);   // muddy pond bed
                        // smooth normals from the heightmap, tipped up a little: soft rolling lawns, no black banks
                        double hl = h[Idx(Math.Max(jx - 1, 0), jz)];
                        double hr = h[Idx(Math.Min(jx + 1, nx - 1), jz)];
                        double hd = h[Idx(jx, Math.Max(jz - 1, 0))];
                        double hu = h[Idx(jx, Math.Min(jz + 1, nz - 1))];
                        var nrm = (V3(hl - hr, 2.0 * cell, hd - hu).Normalized() + GdVec.Up * 0.5f).Normalized();
                        q[c] = mb.Vertex(V3(px, y, pz), col, nrm);
                    }
                    mb.Tri(q[0], q[2], q[1]);
                    mb.Tri(q[0], q[3], q[2]);
                }
            GrassLawn(mb.Commit(Root, "park_ground"));   // (ground pass: the lawn takes the grass surface)
            // the pond's water
            Cyl(ParkTrack.PondR + 1.5, 0.05, V3(ParkTrack.Pond.X, ParkTrack.WaterY, ParkTrack.Pond.Y), Col(0.3, 0.55, 0.85, 0.8), Vec3.Zero, false);
        }

        /// <summary>park.gd:299-311 _drape_disc.</summary>
        void DrapeDisc(MeshBuilder st, Vec2 c, double rad, double lift, Rgba col)
        {
            int segN = 14;
            for (int k = 0; k < segN; k++)
            {
                double a0 = GdMath.TAU * k / segN;
                double a1 = GdMath.TAU * (k + 1) / segN;
                var p0 = c + V(Math.Cos(a0), Math.Sin(a0)) * (float)rad;
                var p1 = c + V(Math.Cos(a1), Math.Sin(a1)) * (float)rad;
                var pm = c + V(Math.Cos(a0), Math.Sin(a0)) * (float)(rad * 0.5);
                var pn = c + V(Math.Cos(a1), Math.Sin(a1)) * (float)(rad * 0.5);
                st.TriUp(col, G3(c, lift), G3(pn, lift), G3(pm, lift));
                st.TriUp(col, G3(pm, lift), G3(pn, lift), G3(p1, lift));
                st.TriUp(col, G3(pm, lift), G3(p1, lift), G3(p0, lift));
            }
        }

        /// <summary>park.gd:339-353 _miters: left/right edge points of a polyline, mitred at the corners.</summary>
        static List<(Vec2 L, Vec2 R)> Miters(List<Vec2> pts, double off, bool closed = true)
        {
            var o = new List<(Vec2, Vec2)>();
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                var a = (closed || i > 0) ? pts[(i - 1 + n) % n] : pts[0] * 2.0f - pts[1];
                var b = pts[i];
                var c = (closed || i < n - 1) ? pts[(i + 1) % n] : pts[n - 1] * 2.0f - pts[n - 2];
                var f0 = (b - a).Normalized();
                var f1 = (c - b).Normalized();
                var n0 = new Vec2(-f0.Y, f0.X);
                var mi = (n0 + new Vec2(-f1.Y, f1.X)).Normalized();
                double k = off / Math.Max(mi.Dot(n0), 0.45);
                o.Add((b - mi * (float)k, b + mi * (float)k));
            }
            return o;
        }

        /// <summary>park.gd:356-374 _drape_ribbon: a quad strip between two edge lines, subdivided to follow the ground.</summary>
        void DrapeRibbon(MeshBuilder st, List<(Vec2 L, Vec2 R)> edges, double lift, Rgba col, bool closed = true)
        {
            int n = edges.Count;
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                var l0 = edges[i].L;
                var r0 = edges[i].R;
                var l1 = edges[(i + 1) % n].L;
                var r1 = edges[(i + 1) % n].R;
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(l0.DistanceTo(l1), r0.DistanceTo(r1)) / 2.0));
                int cols = 4;
                for (int u = 0; u < steps; u++)
                    for (int v = 0; v < cols; v++)
                    {
                        var qd = new Vec3[4];
                        int[][] cs = { new[] { u, v }, new[] { u + 1, v }, new[] { u + 1, v + 1 }, new[] { u, v + 1 } };
                        for (int c = 0; c < 4; c++)
                        {
                            double tu = (double)cs[c][0] / steps;
                            double tv = (double)cs[c][1] / cols;
                            var p = l0.Lerp(l1, tu).Lerp(r0.Lerp(r1, tu), tv);
                            qd[c] = G3(p, lift);
                        }
                        st.TriUp(col, qd[0], qd[1], qd[2]);
                        st.TriUp(col, qd[0], qd[2], qd[3]);
                    }
            }
        }

        /// <summary>park.gd:377-394 _build_road: the road draped over the ground, white edge lines (visual: the ground
        /// collider is pressed to the road's own height in Core's heightmap).</summary>
        void BuildRoad()
        {
            if (!Draws)
                return;
            var st = new MeshBuilder();
            int n = Wp.Count;
            DrapeRibbon(st, Miters(Wp, W * 0.5), 0.12, Asphalt);
            for (int i = 0; i < n; i++)
                DrapeDisc(st, Wp[i], W * 0.5, 0.115, Asphalt);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var inner = Miters(Wp, W * 0.5 - 0.3);
                var outer = Miters(Wp, W * 0.5 - 0.5);
                var edges = new List<(Vec2, Vec2)>();
                for (int i = 0; i < n; i++)
                    edges.Add((side < 0 ? inner[i].L : inner[i].R, side < 0 ? outer[i].L : outer[i].R));
                DrapeRibbon(st, edges, 0.16, Col(0.92, 0.92, 0.9));
            }
            st.Commit(Root, "park_road");
        }

        /// <summary>park.gd:397-405 _build_trail.</summary>
        void BuildTrail()
        {
            var sc = T.Shortcuts[0];
            var pts = sc.Pts;
            if (Draws)
            {
                var st = new MeshBuilder();
                DrapeRibbon(st, Miters(pts, sc.W * 0.5, false), 0.1, Dirt, false);
                st.Commit(Root, "park_trail");
            }
            Hint("BMX TRAIL\n(bikes only)", G3(pts[0] + V(-5, 2), 2.6), 44, Col(1, 0.8, 0.5), 35.0);
        }

        /// <summary>park.gd:408-425 _build_jump: the duck pond ramp and the block under its lip; lily pads and ducks.</summary>
        void BuildJump()
        {
            double y = GroundH(ParkTrack.RampTop - ParkTrack.JumpDir * 2.0f);
            double topY = Math.Max(y, ParkTrack.WaterY + 0.4) + 1.6;
            double yaw = YawDeg(ParkTrack.JumpDir);
            var bse = ParkTrack.RampTop - ParkTrack.JumpDir * 6.0f;
            double baseY = GroundH(bse) - 0.08;
            Ramp(6.0, 6.0, topY - baseY, V3((bse.X + ParkTrack.RampTop.X) * 0.5, (baseY + topY) * 0.5 - 0.1, (bse.Y + ParkTrack.RampTop.Y) * 0.5), yaw, Col(0.78, 0.62, 0.4));
            // a solid block under the lip (kept below the ramp surface) so you can't drive under it
            Box(V3(6.0, topY - y + 0.2, 0.6), V3(ParkTrack.RampTop.X, (topY + y) * 0.5 - 0.5, ParkTrack.RampTop.Y) - W3(ParkTrack.JumpDir * 0.6f), DarkWood, Yaw(yaw));
            Hint("DUCK POND JUMP", V3(bse.X + 5.0, y + 3.2, bse.Y), 48, Col(0.6, 0.9, 1), 35.0);
            if (!Draws)
                return;
            for (int k = 0; k < 5; k++)
            {
                double a = k * 1.3;
                Model("nature/lily_large", V3(ParkTrack.Pond.X + Math.Cos(a) * 4.5, ParkTrack.WaterY + 0.03, ParkTrack.Pond.Y + Math.Sin(a) * 4.0), V3(1.4, 0, 1.4), k * 70.0);
            }
            for (int k = 0; k < 3; k++)
            {
                var p = ParkTrack.Pond + V(Math.Cos(k * 2.1 + 0.4), Math.Sin(k * 2.1 + 0.4)) * 3.0f;
                Box(V3(0.35, 0.25, 0.5), V3(p.X, ParkTrack.WaterY + 0.12, p.Y), Col(1, 0.95, 0.6), Yaw(k * 50.0), false);
                Box(V3(0.2, 0.2, 0.2), V3(p.X, ParkTrack.WaterY + 0.35, p.Y - 0.2), Col(0.2, 0.55, 0.3), Vec3.Zero, false);
            }
        }

        /// <summary>park.gd:428-433 _ok_spot.</summary>
        bool OkSpot(Vec2 p, double clear)
        {
            if (RoadDist(p) < W * 0.5 + clear || ShortcutDist(p) < 4.0 + clear)
                return false;
            if (p.DistanceTo(ParkTrack.Pond) < ParkTrack.PondR + 3.0 || p.DistanceTo(V(0, 12)) < 14.0)
                return false;
            return true;
        }

        /// <summary>park.gd:436-482 _build_scenery: pine woods on the hill, oaks on the lawns (seed 777), the lookout, the
        /// playground (solid), the bandstand.</summary>
        void BuildScenery()
        {
            var rng = new GodotRng(777);
            int placed = 0;
            int tries = 0;
            while (placed < 150 && tries < 1200)
            {
                tries += 1;
                var p = new Vec2(rng.RandfRange(-105f, 130f), rng.RandfRange(-180f, 85f));
                double tall = rng.RandfRange(5.0f, 9.0f);
                double yaw = rng.Randf() * 360.0;
                bool pine = GroundH(p) > 3.0 || rng.Randf() < 0.35;
                if (!OkSpot(p, 3.0))
                    continue;
                placed += 1;
                string tn = pine ? "nature/tree_pineRoundA" : Trees[rng.Randi() % (uint)Trees.Length];
                Model(tn, G3(p), V3(0, tall, 0), yaw);
                Trunk(G3(p), 0.7, 4.0);
            }
            // Lookout point: benches and a telescope on the ridge
            var lk = V(22, -150);
            for (int k = 0; k < 3; k++)
                Model("holiday/bench", G3(lk + V(k * 3.0 - 3.0, -2.0)), V3(2.0, 0, 0), 180.0);
            Cyl(0.08, 1.3, G3(lk + V(5, 0), 0.65), Col(0.3, 0.3, 0.32), Vec3.Zero, false);
            Hint("LOOKOUT POINT", G3(lk, 3.5), 56, Col(1, 1, 0.7), 35.0);
            Hint("SLEDDING HILL\n(no sleds in summer)", G3(V(88, -118), 3.0), 48, Col(0.8, 0.95, 1), 35.0);
            // Playground by the pond: swings and a slide (solid)
            var pg = V(50, 52);
            foreach (double x in new[] { -2.0, 2.0 })
            {
                Box(V3(0.15, 2.6, 0.15), G3(pg + V(x, -1), 1.3), Col(0.9, 0.3, 0.2));
                Box(V3(0.15, 2.6, 0.15), G3(pg + V(x, 1), 1.3), Col(0.9, 0.3, 0.2));
            }
            Box(V3(4.3, 0.15, 0.15), G3(pg, 2.6), Col(0.9, 0.3, 0.2), Vec3.Zero, false);
            Box(V3(1.2, 2.0, 1.2), G3(pg + V(7, 0), 1.0), Col(0.3, 0.6, 0.95));
            Ramp(1.0, 3.0, 2.0, G3(pg + V(7, 2.6), 1.0), 180.0, Col(0.95, 0.8, 0.2));
            Hint("PLAYGROUND", G3(pg, 3.6), 48, Col(1, 0.9, 0.5), 35.0);
            // The bandstand inside the last hairpin
            var bs = V(16, 46);
            Cyl(3.2, 0.6, G3(bs, 0.3), Col(0.92, 0.9, 0.85));
            for (int k = 0; k < 6; k++)
            {
                double a = k * GdMath.TAU / 6.0;
                Cyl(0.12, 2.6, G3(bs + V(Math.Cos(a), Math.Sin(a)) * 2.8f, 1.9), White, Vec3.Zero, false);
            }
            Cyl(3.5, 0.3, G3(bs, 3.3), Col(0.75, 0.25, 0.2), Vec3.Zero, false);
            Hint("BANDSTAND", G3(bs, 4.6), 48, Col(1, 0.9, 0.9), 35.0);
            Hint("PINECONE PARK\nest. 1962", G3(V(-10, -20), 3.0), 56, Col(0.8, 1, 0.7), 35.0);
            Hint("SWITCHBACKS", G3(V(-84, -90), 3.0), 48, Col(1, 0.85, 0.5), 35.0);
        }

        /// <summary>park.gd:485-495 server_props: the park mower, footballs by the playground, the trash cans.</summary>
        public override void ServerProps()
        {
            _mower = M.SpawnProp(G3(ParkTrack.MowerA, 0.8), 0.0, new GdDict<string, object?>
            {
                ["size"] = KartRaceMode.VecData(V3(1.4, 1.3, 2.2)), ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 300.0,
                ["model"] = "car/tractor", ["model_yaw"] = 180.0, ["name"] = "",
            });
            for (int k = 0; k < 4; k++)
            {
                var p = V(40 + k * 4.0, 28 + (k % 2) * 3.0);
                _balls.Add(M.SpawnProp(G3(p, 0.6), 0.0, new GdDict<string, object?>
                {
                    ["shape"] = "sphere", ["radius"] = 0.35, ["mass"] = 1.5, ["fragility"] = 0.0, ["bounce"] = 0.6,
                    ["color"] = KartRaceMode.ColorData(Col(0.95, 0.95, 0.95)), ["name"] = "",
                }));
            }
            SpawnCurbProps();   // (trash cans by the road: curb_props in define())
        }

        /// <summary>park.gd:502-505 obstacles: the mower.</summary>
        public override List<(Vec2 C, double R)>? LiveObstacles()
        {
            var o = new List<(Vec2, double)>();
            if (_mower != null && _mower.Valid)
                o.Add((new Vec2(_mower.Position.X, _mower.Position.Z), 1.8));
            return o;
        }

        public override bool HasLiveObstacles => true;

        /// <summary>park.gd:508-516 tick: the mower crosses Sledding Hill's S-bend and back on a loop.</summary>
        public override void Tick(double dt)
        {
            if (_mower == null || !_mower.Valid)
                return;
            _mowT += dt;
            double cyc = GdMath.FMod(_mowT, 16.0);
            double s = cyc < 8.0 ? GdMath.SmoothStep(0.0, 7.0, cyc) : 1.0 - GdMath.SmoothStep(8.0, 15.0, cyc);
            var p = ParkTrack.MowerA.Lerp(ParkTrack.MowerB, s);
            var dir = (ParkTrack.MowerB - ParkTrack.MowerA).Normalized() * (cyc < 8.0 ? 1.0f : -1.0f);
            _mower.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)YawOf(dir));
            _mower.Position = G3(p, 0.75);
        }
    }
}
