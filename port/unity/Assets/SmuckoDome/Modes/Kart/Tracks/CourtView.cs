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
    /// P4-KART-12: scripts/modes/kart/court.gd, MAPLE COURT (the scene, Dad's minivan, the trampoline). The data and
    /// queries (waypoints, creek, keep_away) are Core's <see cref="CourtTrack"/>; court.gd has no look (the usual afternoon).
    /// </summary>
    public sealed class CourtView : TrackView
    {
        /// <summary>court.gd:13 BUSHES_RING.</summary>
        static readonly string[] BushesRing = { "nature/flower_redA", "nature/plant_bush", "nature/flower_yellowA", "nature/plant_bushLarge" };

        /// <summary>court.gd:15 van: Dad's minivan (server).</summary>
        IEntity? _van;
        /// <summary>court.gd:16 _van_t.</summary>
        double _vanT;

        /// <summary>court.gd:58-59 _is_ring.</summary>
        static bool IsRing(int i) => i >= 3 && i < 11;

        /// <summary>court.gd:62-78 build_scene.</summary>
        protected override void BuildScene()
        {
            var cz = CourtTrack.CreekZ;
            // Lawns, with the creek cut between them
            SkinBox(Box(V3(300, 1, 200), V3(70, -0.5, cz.X - 100.0), Grass), "kart_grass", 5f);   // (ground pass: the lawn's look)
            SkinBox(Box(V3(300, 1, 80), V3(70, -0.5, cz.Y + 40.0), Grass), "kart_grass", 5f);
            Box(V3(300, 1, 10), V3(70, -4.5, (cz.X + cz.Y) * 0.5), Col(0.35, 0.3, 0.22));
            Box(V3(300, 0.05, cz.Y - cz.X), V3(70, -2.4, (cz.X + cz.Y) * 0.5), Col(0.3, 0.55, 0.85, 0.8), Vec3.Zero, false);
            BuildFlatRoad(Asphalt, true, IsRing);
            BuildFlatPath(T.Shortcuts[0], Col(0.55, 0.5, 0.36), T.IsWater);
            BuildBridges();
            BuildRing();
            BuildHedgeJump();
            BuildBackyard();
            BuildHouses();
            // Bleachers for the neighbours
            foreach (double side in new[] { -1.0, 1.0 })
                for (int k = 0; k < 3; k++)
                    Box(V3(1.2, 0.5 + k * 0.5, 12), V3(side * (W * 0.5 + 3.5 + k * 1.2), 0.25 + k * 0.25, 10), Col(0.7, 0.72, 0.78));
            GreenDress(7001, 4.5, 0.6, DressOk);   // (ground pass: visual only, last)
        }

        /// <summary>Ground pass: where the lawn's dressing may go: off the bleachers, the gate, the ring's island, the hedge jump
        /// and the trampoline.</summary>
        bool DressOk(Vec2 p)
        {
            double ax = Math.Abs(p.X);
            if (ax > W * 0.5 + 2.5 && ax < W * 0.5 + 7.5 && p.Y > 2.0f && p.Y < 18.0f)
                return false;
            if (ax < W * 0.5 + 4.0 && Math.Abs(p.Y) < 3.0f)
                return false;
            if (Vec2.Distance(p, CourtTrack.RingC) < CourtTrack.RingR - W * 0.5 + 0.5)
                return false;
            if (Math.Abs(p.Y + 100.0f) < W * 0.5 + 4.0 && p.X > CourtTrack.RampX.X - 5.0f && p.X < CourtTrack.HedgeX + 4.0)
                return false;
            return Vec2.Distance(p, CourtTrack.Trampoline) > 3.5f;
        }

        /// <summary>court.gd:81-94 _build_bridges: two road bridges over the creek and the footbridge on the shortcut.</summary>
        void BuildBridges()
        {
            var ck = CourtTrack.CreekZ;
            double cz = (ck.X + ck.Y) * 0.5;
            double span = ck.Y - ck.X + 3.0;
            foreach (double x in new[] { 0.0, 132.0 })
            {
                Box(V3(W, 0.5, span), V3(x, -0.25, cz), Concrete);
                Box(V3(W - 0.4, 0.03, span), V3(x, 0.02, cz), Asphalt, Vec3.Zero, false);
                foreach (double side in new[] { -1.0, 1.0 })
                    Box(V3(0.4, 0.7, span), V3(x + side * (W * 0.5 + 0.2), 0.35, cz), Col(0.85, 0.85, 0.82));
                Box(V3(3, 4, 0.8), V3(x, -2.0, cz), Concrete.Darkened(0.2));
            }
            // The footbridge on the shortcut: a few planks and no railings
            Box(V3(3.2, 0.3, span), V3(96, -0.15, cz), Wood);
            for (int k = 0; k < 8; k++)
                Box(V3(3.2, 0.03, 0.12), V3(96, 0.02, ck.X - 1.2 + k * 1.4), DarkWood, Vec3.Zero, false);
            Hint("FOOTBRIDGE\nno karts (please)", V3(99.5, 2.2, ck.X - 3.0), 36, Col(0.9, 0.9, 1), 35.0);
        }

        /// <summary>court.gd:97-109 _build_ring: the cul-de-sac island (kerb solid, fountain solid).</summary>
        void BuildRing()
        {
            var c = W3(CourtTrack.RingC);
            double rr = CourtTrack.RingR;
            Cyl(rr + W * 0.5, 0.04, c + V3(0, 0.026, 0), Asphalt, Vec3.Zero, false);
            Cyl(rr - W * 0.5 - 0.6, 0.6, c + V3(0, 0.3, 0), Col(0.85, 0.82, 0.75));
            Cyl(rr - W * 0.5 - 1.0, 0.1, c + V3(0, 0.62, 0), Grass.Lightened(0.1), Vec3.Zero, false);
            Cyl(1.6, 1.2, c + V3(0, 1.2, 0), Col(0.8, 0.8, 0.82));
            Cyl(1.3, 0.05, c + V3(0, 1.82, 0), Col(0.4, 0.7, 1.0, 0.85), Vec3.Zero, false);
            Model("nature/tree_oak", c + V3(5, 0.6, 3), V3(0, 7, 0), 20.0);
            Model("nature/tree_fat", c + V3(-5, 0.6, -2), V3(0, 6, 0), 70.0);
            for (int k = 0; k < 6; k++)
            {
                double a = k * GdMath.TAU / 6.0;
                Model(BushesRing[k % BushesRing.Length], c + V3(Math.Cos(a) * 7.5, 0.6, Math.Sin(a) * 7.5), V3(0, 1.0, 0), k * 50.0);
            }
            Hint("MAPLE COURT\n(cul-de-sac)", c + V3(0, 4.0, 0), 64, Col(1, 1, 0.7), 35.0);
        }

        /// <summary>court.gd:112-126 _build_hedge_jump: the ramp, its lip and the Hendersons' hedge (knee-high collider).</summary>
        void BuildHedgeJump()
        {
            double z = -100.0;
            var rx = CourtTrack.RampX;
            double hx = CourtTrack.HedgeX;
            double len = rx.Y - rx.X;
            Ramp(W, len, 1.5, V3((rx.X + rx.Y) * 0.5, 0.7, z), -90.0, Col(0.72, 0.5, 0.3));
            Box(V3(0.2, 1.5, W), V3(rx.Y, 0.75, z), DarkWood);
            // The hedge: knee-high to hit, bigger to look at
            Collider(V3(2.0, 0.9, W + 6), V3(hx, 0.45, z));
            if (Draws)
            {
                int placed = 0;
                for (int k = 0; k < 7; k++)
                    if (Model("platformer/hedge", V3(hx, 0, z - (W + 4) * 0.5 + 1.0 + k * (W + 4) / 7.0), V3(2.2, 1.6, 2.4), 0.0, true) != null)
                        placed += 1;
                if (placed == 0)
                    Box(V3(2.0, 1.6, W + 6), V3(hx, 0.8, z), Col(0.2, 0.45, 0.2), Vec3.Zero, false);
            }
            Hint("THE HENDERSONS' HEDGE\nPLEASE DO NOT JUMP", V3(hx + 1.0, 3.6, z), 56, Col(0.7, 1, 0.6), 35.0);
        }

        /// <summary>court.gd:129-145 _build_backyard: the trampoline, the fences along the shortcut, the kiddie pool.</summary>
        void BuildBackyard()
        {
            var t = W3(CourtTrack.Trampoline);
            Cyl(2.0, 0.3, t + V3(0, 0.15, 0), Col(0.2, 0.4, 0.9));
            Cyl(1.75, 0.05, t + V3(0, 0.32, 0), Col(0.08, 0.08, 0.1), Vec3.Zero, false);
            Hint("BOING", t + V3(0, 2.0, 0), 48, Col(0.6, 0.8, 1), 35.0);
            Hint("PRIVATE PROPERTY", V3(127, 2.6, -9), 44, Col(1, 0.7, 0.5), 35.0);
            var sc = T.Shortcuts[0];
            var pts = sc.Pts;
            foreach (int i in new[] { 1, 2 })
            {
                var a = pts[i];
                var b = pts[i + 1];
                var d = (b - a).Normalized();
                var r = new Vec2(-d.Y, d.X);
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var o = r * (float)side * (float)(sc.W * 0.5 + 0.6);
                    FenceLine(W3(a + o + d * 2.0f), W3(b + o - d * 2.0f));
                }
            }
            Box(V3(1.6, 0.05, 1.6), V3(108, 0.03, 4), Col(0.4, 0.7, 1.0), Vec3.Zero, false);  // kiddie pool
            Cyl(1.0, 0.3, V3(117, 0.15, 13), Col(0.3, 0.65, 0.95));
        }

        /// <summary>build.gd:305-313 fence_line: fence models along a -&gt; b (visual only; no model library yet, so nothing
        /// shows: Game.World.Build.FenceLine is not implemented, hence this private copy).</summary>
        void FenceLine(Vec3 a, Vec3 b, string kind = "suburban/fence", double seg = 1.75, double h = 1.0)
        {
            if (!Draws)
                return;
            var d = b - a;
            int n = (int)Math.Max(1L, GdMath.RoundI(d.LengthGd() / seg));
            double yaw = GdMath.RadToDeg(Math.Atan2(-d.Z, d.X));   // turns the model's +X along a->b
            for (int i = 0; i < n; i++)
            {
                var p = a + d * (float)((i + 0.5) / n);
                Model(kind, p, V3(d.LengthGd() / n, h, 0), yaw, true);
            }
        }

        /// <summary>court.gd:148-180 _build_houses: houses along both sides of every street, facing the road, and round the
        /// cul-de-sac. Deterministic (seeded) so every peer builds the same colliders.</summary>
        void BuildHouses()
        {
            var rng = new GodotRng(4242);
            var placed = new List<Vec2>();
            var ringC = CourtTrack.RingC;
            double ringR = CourtTrack.RingR;
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                var d = b - a;
                double L = d.LengthGd();
                var f = d / (float)L;
                var r = new Vec2(-f.Y, f.X);
                double k = 7.0;
                while (k < L - 4.0)
                {
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        var outv = r * (float)side;
                        if (IsRing(i) && outv.Dot(a + f * (float)k - ringC) < 0.0f)
                            continue;   // don't build inside the island
                        var pos = a + f * (float)k + outv * (float)(W * 0.5 + 11.0);
                        if (!HouseOk(pos, placed))
                            continue;
                        placed.Add(pos);
                        House(pos, -outv, a + f * (float)k + outv * (float)(W * 0.5), f, rng);
                    }
                    k += 17.0;
                }
            }
            foreach (double ang in new[] { 205.0, 160.0, 115.0, 70.0, 30.0, 300.0 })
            {
                var o = V(Math.Cos(GdMath.DegToRad(ang)), -Math.Sin(GdMath.DegToRad(ang)));
                var pos = ringC + o * (float)(ringR + W * 0.5 + 11.0);
                if (HouseOk(pos, placed))
                {
                    placed.Add(pos);
                    House(pos, -o, ringC + o * (float)(ringR + W * 0.5), new Vec2(-o.Y, o.X), rng);
                }
            }
            // Dad's driveway (the minivan backs out of it)
            Box(V3(14.0, 0.03, 3.4), V3(12.5, 0.02, -44), Col(0.7, 0.7, 0.68), Vec3.Zero, false);
        }

        /// <summary>court.gd:183-193 _house_ok.</summary>
        bool HouseOk(Vec2 pos, List<Vec2> placed)
        {
            if (RoadDist(pos) < W * 0.5 + 9.0 || ShortcutDist(pos) < 9.5)
                return false;
            var cz = CourtTrack.CreekZ;
            if (pos.Y > cz.X - 7.0 && pos.Y < cz.Y + 7.0)
                return false;
            if (pos.DistanceTo(CourtTrack.Trampoline) < 8.0 || pos.DistanceTo(V(0, 10)) < 16.0 || pos.DistanceTo(V(16, -44)) < 10.0)
                return false;
            foreach (var q in placed)
                if (pos.DistanceTo(q) < 14.0)
                    return false;
            return true;
        }

        // ------------------------------------------------------------------ server

        /// <summary>court.gd:198-207 server_props: the curb cans, cones round the cul-de-sac kerb, Dad's minivan.</summary>
        public override void ServerProps()
        {
            SpawnCurbProps();
            for (int k = 0; k < 6; k++)
            {
                double a = GdMath.DegToRad(250.0 - k * 40.0);
                var p = CourtTrack.RingC + V(Math.Cos(a), -Math.Sin(a)) * (float)(CourtTrack.RingR - W * 0.5 + 0.9);
                M.SpawnProp(W3(p, 0.4), 0.0, new GdDict<string, object?>
                {
                    ["shape"] = "cyl", ["radius"] = 0.2, ["height"] = 0.7, ["mass"] = 2.0, ["fragility"] = 0.0,
                    ["color"] = KartRaceMode.ColorData(Col(1, 0.45, 0.1)), ["model"] = "car/cone", ["name"] = "",
                });
            }
            _van = M.SpawnProp(V3(14, 0.8, -44), GdMath.PI * 0.5, new GdDict<string, object?>
            {
                ["size"] = KartRaceMode.VecData(V3(1.9, 1.5, 4.3)),
                ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 900.0, ["model"] = "car/van", ["model_yaw"] = 180.0, ["name"] = "",
                ["hull"] = true, ["hull_opts"] = new GdDict<string, object?> { ["slice"] = 1.0, ["band"] = 0.5, ["floor"] = 0.35 },
            });   // (its own shape: the old box ran up to the roof over the hood)
        }

        /// <summary>court.gd:210-227 tick: Dad backs out across Elm St (beep beep beep), waits, pulls back in. Repeat forever.</summary>
        public override void Tick(double dt)
        {
            if (_van == null || !_van.Valid)
                return;
            _vanT += dt;
            double cyc = GdMath.FMod(_vanT, 9.0);
            double s = 0.0;
            if (cyc < 3.0)
                s = 0.0;
            else if (cyc < 5.0)
                s = GdMath.SmoothStep(3.0, 5.0, cyc);
            else if (cyc < 6.5)
                s = 1.0;
            else
                s = 1.0 - GdMath.SmoothStep(6.5, 8.5, cyc);
            _van.Position = V3(GdMath.Lerp(14.0, 3.2, s), 0.8, -44);
            _van.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)(GdMath.PI * 0.5));
            if (cyc > 3.0 && cyc < 3.0 + dt)
                M.Snd("kart_beepback", _van.Position, 1.0);
        }

        /// <summary>court.gd:230-233 obstacles: the van, where it is now.</summary>
        public override List<(Vec2 C, double R)>? LiveObstacles()
        {
            var o = new List<(Vec2 C, double R)>();
            if (_van == null || !_van.Valid)
                return o;
            o.Add((new Vec2(_van.Position.X, _van.Position.Z), 2.6));
            return o;
        }

        public override bool HasLiveObstacles => true;

        /// <summary>court.gd:236-241 on_kart: the backyard trampoline bounces a kart.</summary>
        public override void OnKart(KartRaceMode.Racer r, Vec2 pos)
        {
            var v = r.Kart;
            if (pos.DistanceTo(CourtTrack.Trampoline) < 2.0 && v.Position.Y < 1.2 && v.Velocity.Y < 1.0)
            {
                v.Velocity = new Vec3(v.Velocity.X, 9.0f, v.Velocity.Z);
                M.Game.Fx("poof", v.Position, 0.8);
                M.Snd("jump", v.Position, 1.4, 0.6);
            }
        }
    }
}
