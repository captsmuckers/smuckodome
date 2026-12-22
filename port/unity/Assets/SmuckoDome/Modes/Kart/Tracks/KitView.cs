using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-12: scripts/modes/kart/kit.gd:48-436, the shared builders of the nine hand-made cup tracks (Sunny Boardwalk ..
    /// the Storm Drain). Every one is flat (ground 0), so CPU karts only follow the waypoints; the scenery keeps CLEAR
    /// metres off the road edge so a kart running wide meets grass before a wall. Water: Rect2 holes in the ground with a
    /// pool bed under them; bridge() spans the road over one. Crossers: a frozen prop sliding part-way across the road and
    /// back (data in Core <see cref="KitTrack.Crossers"/>; the props and their motion are the server's, here).
    /// </summary>
    public abstract partial class KitView : TrackView
    {
        public const double Clear = 3.0;          // m from the road edge to anything solid
        public static readonly Rgba Stone = new Rgba(0.62f, 0.6f, 0.57f);
        public static readonly Rgba Brick = new Rgba(0.62f, 0.3f, 0.24f);
        public static readonly Rgba Sand = new Rgba(0.86f, 0.78f, 0.55f);
        public static readonly Rgba Leaf = new Rgba(0.24f, 0.5f, 0.22f);
        public const int MaxLights = 48;   // (night tracks: omni lights, no shadows)

        protected KitTrack K => (KitTrack)T;
        protected Rgba GroundC = Grass;
        protected Rgba LampColor = new Rgba(1.0f, 0.85f, 0.6f);
        /// <summary>kit.gd:21 _solid: [centre, radius] of placed solid scenery (nothing on top of anything else).</summary>
        readonly List<(Vec2 P, double R)> _solid = new List<(Vec2, double)>();
        int _lights;
        /// <summary>The crossers' props (kit.gd crossers[i].prop), in Core's Crossers order.</summary>
        readonly List<IEntity?> _crossProps = new List<IEntity?>();

        /// <summary>The lava's surface in each of K.Water's holes, in order (null where nothing draws).</summary>
        protected readonly List<GameObject?> LavaTops = new List<GameObject?>();

        protected List<Rect2> Water => K.Water;
        protected List<Rect2> NoScenery => K.NoScenery;
        protected bool Night => T.Night;

        /// <summary>kit.gd:48-73 build_ground: one box per cell of a grid cut by the water holes (top at y = 0), a bed and a
        /// surface in each hole.</summary>
        protected void BuildGround()
        {
            var e = K.Extent().Grow((float)K.Margin);
            var xs = new List<float> { e.Position.X, e.End.X };
            var zs = new List<float> { e.Position.Y, e.End.Y };
            foreach (var r in Water)
            {
                xs.Add(r.Position.X); xs.Add(r.End.X);
                zs.Add(r.Position.Y); zs.Add(r.End.Y);
            }
            foreach (var r in GroundCuts)
            {
                xs.Add(r.Position.X); xs.Add(r.End.X);
                zs.Add(r.Position.Y); zs.Add(r.End.Y);
            }
            xs.Sort();
            zs.Sort();
            for (int i = 0; i < xs.Count - 1; i++)
                for (int j = 0; j < zs.Count - 1; j++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                    if (x1 - x0 < 0.01f || z1 - z0 < 0.01f || K.IsWater(new Vec2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f)))
                        continue;
                    if (GroundCuts.Exists(q => q.HasPoint(new Vec2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f))))
                        continue;
                    var g = Box(new Vec3(x1 - x0, 1, z1 - z0), new Vec3((x0 + x1) * 0.5f, -0.5f, (z0 + z1) * 0.5f), GroundC);
                    if (GroundSurface != "")
                        SkinBox(g, GroundSurface, GroundTile, GroundTint);   // (ground pass: the box stays, its look changes)
                    else if (GroundMaterial != null)
                        Lay(g, GroundMaterial, GroundTile);
                }
            foreach (var r in Water)
            {
                var c = r.GetCenter();
                Box(new Vec3(r.Size.X, 1, r.Size.Y), new Vec3(c.X, -4.5f, c.Y), Col(0.35, 0.3, 0.22));
                if (K.Lava)
                {
                    var top = Glow(new Vec3(r.Size.X, 0.05f, r.Size.Y), new Vec3(c.X, -1.2f, c.Y), Col(1.0, 0.35, 0.05), 0.0, 3.0);
                    SkinBox(top, "kart_lava", 4f);
                    LavaTops.Add(top);
                }
                else
                    Box(new Vec3(r.Size.X, 0.05f, r.Size.Y), new Vec3(c.X, -2.4f, c.Y), Col(0.3, 0.55, 0.85, 0.8), Vec3.Zero, false);
            }
        }

        /// <summary>kit.gd:76-86 bridge: a concrete bridge carrying the road (segment a -&gt; b over water) with knee-high rails.</summary>
        protected void Bridge(Vec2 a, Vec2 b, double width = -1.0)
        {
            double w = width < 0.0 ? W : width;
            var d = b - a;
            double yaw = YawDeg(d);
            var mid = (a + b) * 0.5f;
            Box(V3(w, 0.5, d.LengthGd()), W3(mid, -0.25), Concrete, Yaw(yaw));
            var r = new Vec2(-d.Y, d.X).Normalized();
            foreach (double side in new[] { -1.0, 1.0 })
                Box(V3(0.4, 0.7, d.LengthGd()), W3(mid + r * (float)(side * (w * 0.5 + 0.2)), 0.35), Col(0.85, 0.85, 0.82), Yaw(yaw));
        }

        /// <summary>kit.gd:89-108 spot_ok: is p free for solid scenery of radius rad? (off the road by CLEAR, off the
        /// shortcuts, out of the water, clear of the start area and of everything placed so far)</summary>
        protected bool SpotOk(Vec2 p, double rad)
        {
            if (RoadDist(p) < W * 0.5 + Clear + rad)
                return false;
            foreach (var sc in T.Shortcuts)
            {
                var pts = sc.Pts;
                for (int i = 0; i < pts.Count - 1; i++)
                    if (Seg(p, pts[i], pts[i + 1]).D < sc.W * 0.5 + Clear + rad)
                        return false;
            }
            foreach (var r in Water)
                if (r.Grow((float)(rad + 1.0)).HasPoint(p))
                    return false;
            foreach (var r in NoScenery)
                if (r.Grow((float)rad).HasPoint(p))
                    return false;
            if (Math.Abs(p.X) < W * 0.5 + 9.0 + rad && p.Y > -6.0f && p.Y < 50.0f)
                return false;   // (the gate, the grid and the bleachers)
            foreach (var q in _solid)
                if (p.DistanceTo(q.P) < rad + q.R)
                    return false;
            return true;
        }

        protected void Claim(Vec2 p, double rad) => _solid.Add((p, rad));
        /// <summary>Everything claimed so far (centre, radius).</summary>
        protected IReadOnlyList<(Vec2 P, double R)> Solids => _solid;

        /// <summary>kit.gd:116-123 block: a solid box standing on the ground if spot_ok; whether it was built.</summary>
        protected bool Block(Vec2 p, Vec3 size, Rgba color, double yaw = 0.0, bool force = false)
        {
            double rad = new Vec2(size.X, size.Z).LengthGd() * 0.5;
            if (!force && !SpotOk(p, rad))
                return false;
            Claim(p, rad);
            Box(size, W3(p, size.Y * 0.5), color, Yaw(yaw));
            return true;
        }

        /// <summary>kit.gd:126-134 solid_model: a model with a box collider (the model is the look).</summary>
        protected bool SolidModel(string name, Vec2 p, Vec3 fit, Vec3 col, double yaw = 0.0, bool force = false)
        {
            double rad = new Vec2(col.X, col.Z).LengthGd() * 0.5;
            if (!force && !SpotOk(p, rad))
                return false;
            Claim(p, rad);
            if (Model(name, W3(p), fit, yaw) == null)
                Box(col, W3(p, col.Y * 0.5), Col(0.6, 0.6, 0.62), Yaw(yaw), false);
            Collider(col, W3(p, col.Y * 0.5), yaw);
            return true;
        }

        /// <summary>kit.gd:137-147 tree (the random draws come before the spot check, as in the GDScript).</summary>
        protected bool Tree(Vec2 p, GodotRng rng, bool force = false)
        {
            string n = Trees[rng.Randi() % (uint)Trees.Length];
            double h = rng.RandfRange(5.0f, 8.0f);
            double yaw = rng.Randf() * 360.0;
            if (!force && !SpotOk(p, 1.0))
                return false;
            Claim(p, 1.0);
            Model(n, W3(p), V3(0, h, 0), yaw);
            Trunk(W3(p), 0.6, 3.0);
            return true;
        }

        /// <summary>kit.gd:150-157 shrub: a bush or flowers (no collider).</summary>
        protected void Shrub(Vec2 p, GodotRng rng)
        {
            string n = Bushes[rng.Randi() % (uint)Bushes.Length];
            double s = rng.RandfRange(0.8f, 1.4f);
            double yaw = rng.Randf() * 360.0;
            if (RoadDist(p) < W * 0.5 + 1.0 || K.IsWater(p))
                return;
            Model(n, W3(p), V3(0, s, 0), yaw);
        }

        /// <summary>kit.gd:160-174 lamp: a thin pole (solid) with a lamp head over the road side (lit at night).</summary>
        protected bool Lamp(Vec2 p, Vec2 toward)
        {
            if (!SpotOk(p, 0.3))
                return false;
            Claim(p, 0.3);
            var pole = Cyl(0.12, 5.0, W3(p, 2.5), Col(0.25, 0.27, 0.3));
            var arm = Box(V3(0.3, 0.12, 1.4), W3(p + toward.Normalized() * 0.6f, 5.0), Col(0.25, 0.27, 0.3), Yaw(YawDeg(toward)), false);
            var head = W3(p + toward.Normalized() * 1.1f, 4.92);
            // ground pass: a themed lamp post over the pole where the kit has one (the pole stays solid)
            bool kit = LampKit != "" && Model(LampKit, W3(p), V3(0, 5.2, 0), YawDeg(toward) + 180.0) != null;
            if (kit)
            {
                Hide(pole);
                Hide(arm);
            }
            if (Night)
            {
                if (!kit)
                    Glow(V3(0.4, 0.1, 0.6), head, LampColor, YawDeg(toward));
                Light(head - V3(0, 0.6, 0), LampColor);
            }
            else if (!kit)
                Box(V3(0.4, 0.1, 0.6), head, Col(1.0, 0.95, 0.7), Yaw(YawDeg(toward)), false);
            return true;
        }

        /// <summary>kit.gd:181-193 light: a point light (night tracks), skipped where nothing draws and past MAX_LIGHTS.</summary>
        protected void Light(Vec3 pos, Rgba c, double rngM = 16.0, double energy = 2.2)
        {
            if (!Draws || _lights >= MaxLights)
                return;
            _lights += 1;
            Lights.Omni(Root, pos, c, rngM, energy);
        }

        /// <summary>kit.gd:196-213 glow: a glowing box (neon, lamp heads, lava), no collider.</summary>
        protected GameObject? Glow(Vec3 size, Vec3 pos, Rgba c, double yaw = 0.0, double energy = 2.5) => Lights.Glow(Root, size, pos, c, yaw, energy);

        /// <summary>kit.gd:216-229 cone: mountains, volcanoes (visual only; pair it with a collider if karts can reach it).</summary>
        protected void Cone(double rBottom, double rTop, double h, Vec3 pos, Rgba c) => MeshBuild.Cone(Root, rBottom, rTop, h, pos, c);

        /// <summary>kit.gd:232-239 neon: glowing letters (outline 8 in the colour darkened 0.6, unshaded; a glow round them).</summary>
        protected void Neon(string txt, Vec3 pos, double yaw, Rgba c, int size = 64, double px = 0.02)
            => Text(txt, pos, size, c, px, 8, yaw, new Rgba(c.R * 0.4f, c.G * 0.4f, c.B * 0.4f), true, 1);

        static readonly string[] CarKinds = { "car/sedan", "car/suv", "car/hatchback-sports", "car/van", "car/taxi", "car/truck" };

        /// <summary>kit.gd:242-247 parked: a parked car (model + collider), facing yaw.</summary>
        protected bool Parked(Vec2 p, double yaw, GodotRng rng, bool force = false)
        {
            string k = CarKinds[rng.Randi() % (uint)CarKinds.Length];
            return SolidModel(k, p, V3(0, 0, 4.4), V3(2.0, 1.5, 4.4), yaw, force);
        }

        /// <summary>kit.gd:250-265 along_road: walk both sides of every segment at `off` from the centre line, every `step`
        /// metres: fn(p, face, along) where face points back toward the road (skips segments shorter than step).</summary>
        protected void AlongRoad(double off, double step, Action<Vec2, Vec2, Vec2> fn, double start = 0.5)
        {
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                double L = a.DistanceTo(b);
                if (L < step)
                    continue;
                var f = (b - a) / (float)L;
                var r = new Vec2(-f.Y, f.X);
                double k = step * start;
                while (k < L - 2.0)
                {
                    foreach (double side in new[] { -1.0, 1.0 })
                        fn(a + f * (float)k + r * (float)(side * off), -r * (float)side, f);
                    k += step;
                }
            }
        }

        /// <summary>kit.gd:268-277 houses_along: houses along the streets.</summary>
        protected void HousesAlong(GodotRng rng, double step = 17.0, Func<Vec2, bool>? skip = null)
        {
            AlongRoad(W * 0.5 + 11.0, step, (p, face, f) =>
            {
                if (skip != null && skip(p))
                    return;
                if (!SpotOk(p, 7.5))
                    return;
                Claim(p, 7.5);
                House(p, face, p + face * 11.0f, f, rng);
            }, 0.45);
        }

        /// <summary>Map pass: ANIMA's grandstand facing the grid on each side, past the start area SpotOk keeps clear
        /// (visual only, no collider, never claimed: the solid scenery is as before). Nothing without the kit.</summary>
        protected override void Stands()
        {
            if (!Draws)
                return;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var p = V(side * (W * 0.5 + 9.0 + 6.0), 24.0);
                if (SpotOk(p, 5.0))
                    Model("bld/grandstand", W3(p), V3(22.0, 0, 0), side < 0 ? 90.0 : -90.0);
            }
        }

        /// <summary>The kit's low buildings for <see cref="Shop"/> (map pass).</summary>
        public static readonly string[] ShopBuildings = { "kart/bld/shop_mint", "kart/bld/hotel_pink", "kart/bld/hotel_cream", "kart/bld/eco_terrace" };

        /// <summary>kit.gd:116-123 block, drawn as a kit building (<see cref="TrackView.BuildingLook"/>): same spot rules,
        /// same collider.</summary>
        protected bool BuildingBlock(string[] pool, Vec2 p, Vec3 size, Rgba color, double yaw = 0.0, bool force = false)
        {
            double rad = new Vec2(size.X, size.Z).LengthGd() * 0.5;
            if (!force && !SpotOk(p, rad))
                return false;
            Claim(p, rad);
            BuildingLook(pool, size, W3(p, size.Y * 0.5), color, yaw);
            return true;
        }

        /// <summary>kit.gd:287-310 shop: a low building block with a flat roof and a front sign board: solid.</summary>
        protected bool Shop(Vec2 p, Vec2 face, Vec3 size, Rgba wall, Rgba roof, string signTxt = "", Rgba? signC = null)
        {
            double yaw = GdMath.RadToDeg(Math.Atan2(face.X, face.Y));
            double rad = new Vec2(size.X, size.Z).LengthGd() * 0.5;
            if (!SpotOk(p, rad))
                return false;
            Claim(p, rad);
            bool kit = BuildingLook(ShopBuildings, size, W3(p, size.Y * 0.5), wall, yaw);   // (the kit's low building, else the box)
            if (!Draws)
                return true;
            if (!kit)
                Box(new Vec3(size.X + 0.4f, 0.3f, size.Z + 0.4f), W3(p, size.Y + 0.15), roof, Yaw(yaw), false);
            var front = p + face * (size.Z * 0.5f + 0.06f);
            var rt = new Vec2(face.Y, -face.X);
            int nw = kit ? 0 : (int)(size.X / 3.5);
            for (int k = 0; k < nw; k++)
            {
                double wx = (k - (nw - 1) * 0.5) * 3.2;
                Box(V3(1.8, 1.4, 0.08), W3(front + rt * (float)wx, 1.7), Col(0.55, 0.75, 0.9), Yaw(yaw), false);
            }
            if (signTxt != "")
            {
                var sp = front + face * 0.1f;
                Box(V3(Math.Min(size.X - 1.0, 9.0), 1.1, 0.12), W3(sp, size.Y - 0.8), signC ?? Col(0.95, 0.9, 0.7), Yaw(yaw), false);
                Text(signTxt, W3(sp + face * 0.08f, size.Y - 0.8), 44, Col(0.15, 0.1, 0.1), 0.012, 0, yaw);
            }
            return true;
        }

        /// <summary>kit.gd:313-327 board_sign: a painted sign on two posts, facing the road (posts solid).</summary>
        protected void BoardSign(Vec2 p, Vec2 face, string txt, Rgba? col = null, Rgba? ink = null)
        {
            if (!SpotOk(p, 1.2))
                return;
            Claim(p, 1.2);
            double yaw = GdMath.RadToDeg(Math.Atan2(face.X, face.Y));
            var rt = new Vec2(face.Y, -face.X);
            foreach (double s in new[] { -1.0, 1.0 })
                Box(V3(0.12, 2.0, 0.12), W3(p + rt * (float)(s * 1.1), 1.0), DarkWood, Yaw(yaw));
            Box(V3(2.8, 1.1, 0.08), W3(p, 2.1), col ?? Col(0.95, 0.92, 0.7), Yaw(yaw), false);
            foreach (bool back in new[] { false, true })
                Text(txt, W3(p + face * (back ? -0.05f : 0.05f), 2.1), 40, ink ?? Col(0.15, 0.12, 0.1), 0.008, 0, yaw + (back ? 180.0 : 0.0));
        }

        /// <summary>A picture sign (2026-12-21: no more words): <see cref="BoardSign"/>'s two posts, same spot rules and colliders,
        /// with a painted board on them (Resources/Signs/pb_*, both faces).</summary>
        protected void PictureSign(Vec2 p, Vec2 face, string art, bool force = false)
        {
            if (!force && !SpotOk(p, 1.2))
                return;
            Claim(p, 1.2);
            double yaw = GdMath.RadToDeg(Math.Atan2(face.X, face.Y));
            var rt = new Vec2(face.Y, -face.X);
            foreach (double s in new[] { -1.0, 1.0 })
                Box(V3(0.12, 2.0, 0.12), W3(p + rt * (float)(s * 1.1), 1.0), DarkWood, Yaw(yaw));
            Box(V3(2.96, 1.86, 0.08), W3(p, 2.35), DarkWood, Yaw(yaw), false);
            WallPicture(art, W3(p + face * 0.075f, 2.35), face, 2.88, 1.8);
            WallPicture(art, W3(p - face * 0.075f, 2.35), -face, 2.88, 1.8);
        }

        /// <summary>A painted picture (Resources/Signs) centred at pos, facing `face`, w x h metres; lit like the world round it.</summary>
        protected void WallPicture(string art, Vec3 pos, Vec2 face, double w, double h)
        {
            if (Draws)
                SmuckoDome.Game.World.Signs.SignKit.Board(Root, art, pos.ToUnity(), new UnityEngine.Vector3(face.X, 0f, -face.Y), (float)w, (float)h);
        }

        /// <summary>kit.gd:330-346 multi_box: many copies of one small visual box (paint lines, corn stalks...): xfs =
        /// (pos, yaw deg). Visual only.</summary>
        protected void MultiBox(List<(Vec3 Pos, double Yaw)> xfs, Vec3 size, Rgba color)
        {
            if (!Draws || xfs.Count == 0)
                return;
            foreach (var x in xfs)
                Box(size, x.Pos, color, Yaw(x.Yaw), false);
        }

        /// <summary>kit.gd:349-363 scatter: trees and shrubs over the empty ground (deterministic).</summary>
        protected void Scatter(GodotRng rng, int nTrees, int nShrubs, Rect2 area = default)
        {
            var e = area.Size == Vec2.Zero ? K.Extent().Grow((float)(K.Margin * 0.8)) : area;
            int tries = 0;
            int got = 0;
            while (got < nTrees && tries < nTrees * 6)
            {
                tries += 1;
                var p = new Vec2(rng.RandfRange(e.Position.X, e.End.X), rng.RandfRange(e.Position.Y, e.End.Y));
                if (Tree(p, rng))
                    got += 1;
            }
            for (int k = 0; k < nShrubs; k++)
            {
                var p = new Vec2(rng.RandfRange(e.Position.X, e.End.X), rng.RandfRange(e.Position.Y, e.End.Y));
                if (RoadDist(p) > W * 0.5 + 2.0 && SpotOk(p, 0.0))
                    Shrub(p, rng);
            }
        }

        // ------------------------------------------------------------------ crossers (server)

        /// <summary>kit.gd:373-378 spawn_crossers.</summary>
        protected void SpawnCrossers()
        {
            _crossProps.Clear();
            foreach (var c in K.Crossers)
            {
                var d = new GdDict<string, object?>
                {
                    ["size"] = KartRaceMode.VecData(c.Size), ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 900.0,
                    ["name"] = "", ["color"] = KartRaceMode.ColorData(c.Color),
                };
                if (c.Model != "")
                    d["model"] = c.Model;
                _crossProps.Add(M.SpawnProp(W3(c.A, c.Size.Y * 0.5 + 0.05), GdMath.DegToRad(c.Yaw), d));
            }
        }

        /// <summary>kit.gd:381-403 tick_crossers: wait `wait` at each end, `move` each way; the sound when it sets off.</summary>
        protected void TickCrossers(double dt)
        {
            for (int i = 0; i < K.Crossers.Count && i < _crossProps.Count; i++)
            {
                var c = K.Crossers[i];
                var prop = _crossProps[i];
                if (prop == null || !prop.Valid)
                    continue;
                double before = c.T;
                c.T = c.T + dt;
                double cyc = 2.0 * (c.Wait + c.Move);
                double t = GdMath.FMod(c.T, cyc);
                double w = c.Wait;
                double mv = c.Move;
                double s;
                if (t < w)
                    s = 0.0;
                else if (t < w + mv)
                    s = GdMath.SmoothStep(w, w + mv, t);
                else if (t < 2.0 * w + mv)
                    s = 1.0;
                else
                    s = 1.0 - GdMath.SmoothStep(2.0 * w + mv, cyc, t);
                var p = c.A.Lerp(c.B, s);
                prop.Position = W3(p, c.Size.Y * 0.5 + 0.05);
                prop.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)GdMath.DegToRad(c.Yaw));
                if (c.Snd != "" && GdMath.FMod(before, cyc) < w && t >= w)
                    M.Snd(c.Snd, prop.Position, 1.0);
            }
        }

        /// <summary>kit.gd:406-411 crosser_obstacles.</summary>
        protected List<(Vec2 C, double R)> CrosserObstacles()
        {
            var o = new List<(Vec2, double)>();
            for (int i = 0; i < K.Crossers.Count && i < _crossProps.Count; i++)
            {
                var prop = _crossProps[i];
                if (prop != null && prop.Valid)
                    o.Add((new Vec2(prop.Position.X, prop.Position.Z), Math.Max(K.Crossers[i].Size.X, K.Crossers[i].Size.Z) * 0.6));
            }
            return o;
        }

        /// <summary>kit.gd:422-424 server_props.</summary>
        public override void ServerProps()
        {
            SpawnCurbProps();
            SpawnCrossers();
        }

        /// <summary>kit.gd:427-428 tick.</summary>
        public override void Tick(double dt) => TickCrossers(dt);

        /// <summary>kit.gd:431-432 obstacles.</summary>
        public override List<(Vec2 C, double R)>? LiveObstacles() => CrosserObstacles();
        public override bool HasLiveObstacles => true;
    }
}
