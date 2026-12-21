using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-12: the engine half of one Cul-de-sac Cup track (scripts/modes/kart/track.gd:281-430: build, the flat road and
    /// paths, the start gate and grid, the YARD SALE signs, the boost pads, the trash cans, a suburban house). The data and
    /// queries are Core's <see cref="KartTrack"/> (<see cref="T"/>); a subclass per track id builds its scenery
    /// (<see cref="BuildScene"/>), its server props and hazards (<see cref="ServerProps"/>, <see cref="Tick"/>,
    /// <see cref="OnKart"/>) and its sky (<see cref="Look"/>). Everything is built under the mode's transform, Godot space.
    /// Visual-only pieces are skipped where nothing draws (they never collide); every collider is built everywhere.
    /// </summary>
    public abstract partial class TrackView
    {
        public static readonly Rgba Grass = new Rgba(0.36f, 0.62f, 0.28f);
        public static readonly Rgba Asphalt = new Rgba(0.24f, 0.24f, 0.26f);
        public static readonly Rgba Concrete = new Rgba(0.78f, 0.77f, 0.74f);
        public static readonly Rgba Wood = new Rgba(0.55f, 0.38f, 0.22f);
        public static readonly Rgba DarkWood = new Rgba(0.32f, 0.2f, 0.12f);
        public static readonly Rgba White = new Rgba(0.95f, 0.95f, 0.95f);
        public static readonly Rgba Black = new Rgba(0.08f, 0.08f, 0.08f);
        public static readonly Rgba Dirt = new Rgba(0.55f, 0.42f, 0.28f);
        public const double ChevronArm = KartTrack.ChevronArmLen;

        /// <summary>build.gd:316-320 HOUSES / TREES / BUSHES (only their counts matter here: the random draws).</summary>
        public static readonly string[] Houses = { "building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e",
            "building-type-f", "building-type-h", "building-type-j", "building-type-k", "building-type-n", "building-type-o",
            "building-type-s", "building-type-t", "building-type-u" };
        public static readonly string[] Trees = { "nature/tree_oak", "nature/tree_default", "nature/tree_detailed", "nature/tree_fat", "nature/tree_simple", "suburban/tree-large" };
        public static readonly string[] Bushes = { "nature/plant_bush", "nature/plant_bushLarge", "nature/plant_bushDetailed", "nature/flower_redA", "nature/flower_yellowA", "nature/flower_purpleA" };

        /// <summary>track.gd `m`: the kart mode (everything built goes under it).</summary>
        public KartRaceMode M = null!;
        public KartTrack T = null!;
        public Transform Root = null!;
        /// <summary>track.gd:40-44 look: the track's sky and light (Game.World.SceneLook keys). Empty = the usual afternoon.</summary>
        public readonly GdDict<string, object?> Look = new GdDict<string, object?>();

        // ------------------------------------------------------------------ the factory

        /// <summary>The view for a track id (null: unknown).</summary>
        public static TrackView? Make(string id)
        {
            switch (id)
            {
                case "court": return new CourtView();
                case "park": return new ParkView();
                case "alley": return new AlleyView();
                case "beach": return new BeachView();
                case "jungle": return new JungleView();
                case "factory": return new FactoryView();
                case "harbour": return new HarbourView();
                case "snow": return new SnowView();
                case "neon": return new NeonView();
                case "haunted": return new HauntedView();
                case "volcano": return new VolcanoView();
                case "space": return new SpaceView();
            }
            return null;
        }

        /// <summary>Bind to the track and the mode (before Build). Subclasses also set their look here
        /// (<see cref="Define"/>: the visual half of the GDScript define()).</summary>
        public void Attach(KartRaceMode m, KartTrack t)
        {
            M = m;
            T = t;
            Root = m.transform;
            Define();
        }

        /// <summary>The visual half of define() (look, colours, lamp colour); the data half is Core's.</summary>
        protected virtual void Define() { }

        // ------------------------------------------------------------------ hooks (track.gd:159-200)

        protected virtual void BuildScene() { }
        /// <summary>Server: hazards and loose props.</summary>
        public virtual void ServerProps() { }
        /// <summary>Server, every race tick (kart_race.gd server_tick: T.tick(dt) every tick, any state).</summary>
        public virtual void Tick(double dt) { }
        /// <summary>Every drawn frame on a peer that draws: the track's timed hazards at race time t (0 before GO).</summary>
        public virtual void Frame(double t, double dt) { }
        /// <summary>How hard the ground shakes the chase camera at p now (metres; 0 = not at all).</summary>
        public virtual double ShakeAt(Vec3 p) => 0.0;
        /// <summary>The mode is going: put back anything of the scene's this track changed (its Look is put back anyway).</summary>
        public virtual void Gone() { }
        /// <summary>Server: track features that act on one kart (trampolines...). pos is the kart's XZ.</summary>
        public virtual void OnKart(KartRaceMode.Racer r, Vec2 pos) { }
        /// <summary>Server: what the CPU karts steer round now (null: Core's own <see cref="KartTrack.Obstacles"/>).</summary>
        public virtual List<(Vec2 C, double R)>? LiveObstacles() => null;
        /// <summary>The track's obstacles() reads its moving props (Core's static list doesn't apply).</summary>
        public virtual bool HasLiveObstacles => false;

        // ------------------------------------------------------------------ geometry helpers (track.gd:203-280, Core)

        public double W => T.W;
        public List<Vec2> Wp => T.Wp;
        public static Vec3 W3(Vec2 p, double y = 0.0) => KartTrack.W3(p, y);
        public Vec3 G3(Vec2 p, double dy = 0.0) => T.G3(p, dy);
        public double GroundH(Vec2 p) => T.GroundH(p);
        public static (double D, double T) Seg(Vec2 p, Vec2 a, Vec2 b) => KartTrack.Seg(p, a, b);
        public static double YawOf(Vec2 d) => KartTrack.YawOf(d);
        public static double YawDeg(Vec2 d) => GdMath.RadToDeg(KartTrack.YawOf(d));
        public double RoadDist(Vec2 p) => T.RoadDist(p).D;
        public double ShortcutDist(Vec2 p) => T.ShortcutDist(p).D;
        protected static Vec2 V(double x, double y) => new Vec2((float)x, (float)y);
        protected static Vec3 V3(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);
        protected static Rgba Col(double r, double g, double b, double a = 1.0) => new Rgba((float)r, (float)g, (float)b, (float)a);
        protected static Vec3 Yaw(double deg) => new Vec3(0, (float)deg, 0);
        public static bool Draws => Build.Draws;

        // ------------------------------------------------------------------ build shorthands (Build.* under the mode)

        /// <summary>Build.box(m, size, pos, color, rot, collide).</summary>
        protected GameObject? Box(Vec3 size, Vec3 pos, Rgba c, Vec3 rotDeg = default, bool collide = true)
        {
            if (!collide && !Draws)
                return null;   // (visual only: never made where nothing draws)
            return Build.Box(Root, size, pos, c, rotDeg, collide);
        }

        /// <summary>Build.cyl(m, radius, height, pos, color, rot, collide).</summary>
        protected GameObject? Cyl(double r, double h, Vec3 pos, Rgba c, Vec3 rotDeg = default, bool collide = true)
        {
            if (!collide && !Draws)
                return null;
            return Build.Cyl(Root, r, h, pos, c, rotDeg, collide);
        }

        protected GameObject Collider(Vec3 size, Vec3 pos, double yawDeg = 0.0) => Build.Collider(Root, size, pos, yawDeg);
        protected GameObject Ramp(double width, double length, double rise, Vec3 center, double yawDeg, Rgba c) => Build.Ramp(Root, width, length, rise, center, yawDeg, c);
        /// <summary>Build.model, the Kart kit first (map pass 2026-12-20; ThirdPartySetup.MapsKart.cs): the track's own
        /// <c>kart/&lt;Theme&gt;/&lt;name&gt;</c>, then <c>kart/&lt;name&gt;</c>, then the name itself (null when none is installed: the
        /// GDScript's fallback runs).</summary>
        protected GameObject? Model(string name, Vec3 pos, Vec3 fit = default, double yawDeg = 0.0, bool stretch = false)
        {
            if (Theme != "" && Build.Model(Root, "kart/" + Theme + "/" + name, pos, fit, yawDeg, stretch) is GameObject t)
                return t;
            return Build.Model(Root, "kart/" + name, pos, fit, yawDeg, stretch) ?? Build.Model(Root, name, pos, fit, yawDeg, stretch);
        }

        /// <summary>The track's own kit models (<c>Resources/Models/kart/&lt;Theme&gt;/</c>; "" = the shared kit only).</summary>
        protected virtual string Theme => "";

        /// <summary>Kart's buildings (ThirdPartySetup.MapsKart.cs): day, and the neon city's with lit windows.</summary>
        public static readonly string[] DayBuildings = { "kart/bld/shop_mint", "kart/bld/hotel_cream", "kart/bld/hotel_pink", "kart/bld/eco_grid",
            "kart/bld/eco_slope", "kart/bld/eco_terrace", "kart/bld/twisted_tower", "kart/bld/tower_deco", "kart/bld/tower_glass", "kart/bld/tower_round" };
        public static readonly string[] NightBuildings = { "kart/bld/night_grid", "kart/bld/night_terrace", "kart/bld/night_twisted" };

        /// <summary>A box building drawn as the kit building closest to its shape, stretched into the box (the box keeps its
        /// collider; without the kit it draws as before). Whether a model was placed.</summary>
        protected bool BuildingLook(string[] pool, Vec3 size, Vec3 pos, Rgba c, double yawDeg, bool collide = true)
        {
            if (!Draws)
            {
                if (collide)
                    Build.Box(Root, size, pos, c, Yaw(yawDeg), true);
                return false;
            }
            string? name = Models.BestFit(pool, size, pos.X * 0.37 + pos.Z * 0.61);
            if (name == null)
            {
                Box(size, pos, c, Yaw(yawDeg), collide);
                return false;
            }
            var g = Build.BoxOrModel(name, Root, size, pos, c, Yaw(yawDeg), collide, true);
            return g.GetComponentInChildren<Renderer>() is Renderer r && !r.enabled;
        }
        /// <summary>Build.hint / Build.label: 3D text (visual only; Build's text is a later step).</summary>
        protected void Hint(string text, Vec3 pos, int size = 30, Rgba? c = null, double near = 12.0) => Build.Hint(Root, text, pos, size, c, near);
        protected GameObject? Label(string text, Vec3 pos, int size = 64, Rgba? c = null, bool billboard = true) => Build.Label(Root, text, pos, size, c, billboard);
        /// <summary>Build.label then restyled (pixel_size, outline_size, rotation_degrees.y, double_sided): one WorldText.</summary>
        protected void Text(string text, Vec3 pos, int size, Rgba c, double px, int outline, double yawDeg, Rgba? outlineC = null, bool doubleSided = true, int glow = 0)
        {
            var l = Build.LabelText(Root, text, pos, size, c, false, px, outline, outlineC, yawDeg, doubleSided);
            if (l != null && glow > 0)
                l.Glow = glow;
        }

        /// <summary>model_hull.gd:157-164 trunk: a tree's trunk collider (no model library yet: the fallback, a `w` wide box
        /// `h` tall).</summary>
        protected void Trunk(Vec3 pos, double w = 0.6, double h = 3.0) => Build.Collider(Root, new Vec3((float)w, (float)h, (float)w), pos + new Vec3(0, (float)(h * 0.5), 0));

        /// <summary>model_hull.gd:148-152 solid with a fallback box [size, centre, yaw]: no model library yet, so the box.</summary>
        protected void SolidFallback(Vec3 size, Vec3 centre, double yawDeg) => Build.Collider(Root, size, centre, yawDeg);

        // ------------------------------------------------------------------ track.gd:281-330

        /// <summary>track.gd:281-285 build.</summary>
        public void Build_()
        {
            BuildScene();
            BuildStart();
            BuildSigns();
            BuildPads();
        }

        /// <summary>track.gd:289-308 build_flat_road: flat asphalt, a slab per segment plus a disc at each corner, centre
        /// dashes and edge lines on the straights.</summary>
        protected void BuildFlatRoad(Rgba? color = null, bool lines = true, Func<int, bool>? skipLines = null)
        {
            var col = color ?? Asphalt;
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                var d = b - a;
                var mid = (a + b) * 0.5f;
                double yaw = YawDeg(d);
                var slab = Box(new Vec3((float)W, 0.04f, d.LengthGd()), W3(mid, 0.03), col, Yaw(yaw), false);
                var disc = Cyl(W * 0.5, 0.04, W3(a, 0.028), col, Vec3.Zero, false);
                if (RoadMaterial != null)
                {
                    Lay(slab, RoadMaterial, RoadTile);   // (ground pass: a road surface made in code)
                    Lay(disc, RoadMaterial, RoadTile);
                }
                if (!lines || (skipLines != null && skipLines(i)))
                    continue;
                if (!Draws)
                    continue;
                if (d.LengthGd() > 18.0)
                {
                    double k = 3.0;
                    while (k < d.LengthGd() - 3.0)
                    {
                        Box(new Vec3(0.18f, 0.02f, 1.8f), W3(a + d.Normalized() * (float)k, 0.06), Col(0.95, 0.8, 0.2), Yaw(yaw), false);
                        k += 5.0;
                    }
                }
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var off = new Vec2(-d.Y, d.X).Normalized() * (float)(side * (W * 0.5 - 0.35));
                    Box(new Vec3(0.15f, 0.02f, d.LengthGd()), W3(mid + off, 0.06), Col(0.92, 0.92, 0.9), Yaw(yaw), false);
                }
            }
        }

        /// <summary>track.gd:312-321 build_flat_path: a flat path along a shortcut (stepping stones, gravel...).</summary>
        protected void BuildFlatPath(KartShortcut sc, Rgba color, Func<Vec2, bool>? skip = null)
        {
            var pts = sc.Pts;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var a = pts[i];
                var b = pts[i + 1];
                if (skip != null && skip((a + b) * 0.5f))
                    continue;
                var d = b - a;
                Box(new Vec3((float)(sc.W * 0.7), 0.03f, d.LengthGd()), W3((a + b) * 0.5f, 0.02), color, Yaw(YawDeg(d)), false);
                Cyl(sc.W * 0.35, 0.03, W3(a, 0.018), color, Vec3.Zero, false);
            }
        }

        /// <summary>track.gd:324-340 build_start: the chequered line, the gate (posts are solid), the title, the grid marks.</summary>
        void BuildStart()
        {
            double y = GroundH(Vec2.Zero);
            if (Draws)
            {
                int cells = (int)(W / 0.5);
                for (int k = 0; k < cells; k++)
                    for (int row = 0; row < 2; row++)
                        Box(new Vec3(0.5f, 0.02f, 0.5f), V3(-W * 0.5 + 0.25 + k * 0.5, y + 0.065, -0.25 + row * 0.5), (k + row) % 2 == 0 ? White : Black, Vec3.Zero, false);
            }
            if (Model("toycar/gate-finish", V3(0, y, 0), V3(W + 2.0, 0, 0), 0.0) == null)
            {
                foreach (double side in new[] { -1.0, 1.0 })
                    Box(V3(0.3, 4.5, 0.3), V3(side * (W * 0.5 + 0.8), y + 2.25, 0), White, Vec3.Zero, false);
                Box(V3(W + 2.0, 0.8, 0.3), V3(0, y + 4.5, 0), Col(0.9, 0.2, 0.3), Vec3.Zero, false);
            }
            foreach (double side in new[] { -1.0, 1.0 })
                Collider(V3(0.5, 5, 0.5), V3(side * (W * 0.5 + 0.8), y + 2.5, 0));
            Hint(T.Title, V3(0, y + 6.2, 0), 110, Col(1, 0.85, 0.3), 45.0);
            Stands();
            if (Draws)
                for (int i = 0; i < T.GridSlots(); i++)
                {
                    var g = T.GridPos(i);
                    Box(V3(1.8, 0.02, 0.12), new Vec3(g.X, g.Y - 0.685f, g.Z - 1.2f), White, Vec3.Zero, false);
                }
        }

        /// <summary>Map pass: set dressing by the start (visual only; nothing by default).</summary>
        protected virtual void Stands() { }

        /// <summary>track.gd:343-359 build_signs: a YARD SALE sign next to each item row (the words on the board itself).</summary>
        void BuildSigns()
        {
            if (!Draws)
                return;
            foreach (var row in T.BoxRows)
            {
                var c = T.RowCenter(row);
                var rt = T.RowRight(row);
                var sp = c + rt * (float)(W * 0.5 + 1.2);
                double y = GroundH(sp);
                Box(V3(0.1, 1.2, 0.1), W3(sp, y + 0.6), DarkWood, Vec3.Zero, false);
                double sy = YawDeg(rt) + 90.0;
                Box(V3(1.6, 0.8, 0.06), W3(sp, y + 1.4), Col(1.0, 0.95, 0.5), Yaw(sy), false);
                foreach (bool back in new[] { false, true })   // the words go on the board itself, both faces
                {
                    double r = sy * Math.PI / 180.0, o = back ? -0.035 : 0.035;
                    Text("YARD SALE\nEVERYTHING FREE", W3(sp, y + 1.4) + new Vec3((float)(Math.Sin(r) * o), 0, (float)(Math.Cos(r) * o)), 28, Col(0.75, 0.15, 0.1),
                        0.006, 0, sy + (back ? 180.0 : 0.0), null, false);
                }
            }
        }

        /// <summary>track.gd:94-104 build_pads: the boost pads' dark plates and orange chevrons (visual: the boost is the
        /// server's, kart_race.gd _pads).</summary>
        void BuildPads()
        {
            if (!Draws)
                return;
            foreach (var pd in T.Pads)
            {
                double y = GroundH(pd.C);
                double yaw = YawDeg(pd.D);
                Box(V3(KartTrack.PadW, 0.03, KartTrack.PadLen), W3(pd.C, y + 0.075), Col(0.12, 0.1, 0.1), Yaw(yaw), false);
                foreach (var arm in T.ChevronArms(pd))
                    Box(V3(0.32, 0.03, ChevronArm), W3(arm.C, y + 0.09), Col(1.0, 0.55 + arm.K * 0.12, 0.1), Yaw(arm.Yaw), false);
            }
        }

        /// <summary>track.gd:370-375 spawn_curb_props: knock-over trash cans by the curbs (a box seed may flip one).</summary>
        protected void SpawnCurbProps()
        {
            for (int k = 0; k < T.CurbProps.Count; k++)
            {
                var p = T.CanPos(k, k < T.CurbFlip.Count && T.CurbFlip[k]);
                M.SpawnProp(G3(p, 0.5), 0.0, new GdDict<string, object?>
                {
                    ["shape"] = "cyl", ["radius"] = 0.35, ["height"] = 0.95, ["mass"] = 8.0, ["fragility"] = 0.0,
                    ["color"] = KartRaceMode.ColorData(Col(0.3, 0.42, 0.32)), ["model"] = "furniture/trashcan", ["name"] = "",
                });
            }
        }

        /// <summary>track.gd:379-427 house: a suburban house facing `face`, with a driveway to the road edge at `edge`, a
        /// mailbox and maybe a tree. All random numbers are drawn up front so every peer stays in sync. The model's own
        /// triangles were its collider in Godot; here the fallback box (8.5 x 6 x 8.5).</summary>
        protected void House(Vec2 pos, Vec2 face, Vec2 edge, Vec2 along, GodotRng rng, bool drive = true)
        {
            double yaw = GdMath.RadToDeg(Math.Atan2(face.X, face.Y));
            string hn = "suburban/" + Houses[rng.Randi() % (uint)Houses.Length];
            double width = rng.RandfRange(10.5f, 12.0f);
            Rgba[] walls = { Col(0.93, 0.88, 0.78), Col(0.8, 0.85, 0.95), Col(0.95, 0.85, 0.75) };
            var wallC = walls[rng.Randi() % 3u];
            Rgba[] mails = { Col(0.2, 0.3, 0.7), Col(0.8, 0.2, 0.2), Black };
            var mailC = mails[rng.Randi() % 3u];
            bool hasTree = rng.Randf() < 0.6f;
            string treeN = Trees[rng.Randi() % (uint)Trees.Length];
            double treeH = rng.RandfRange(5.0f, 7.5f);
            double treeY = rng.Randf() * 360.0;
            double y = GroundH(pos);
            if (Model(hn, W3(pos, y), V3(width, 0, 9.0), yaw) == null)   // (depth capped: the kit's buildings are deeper than a house; within the 8.5 m collider)
                Box(V3(8, 4.5, 8), W3(pos, y + 2.25), wallC, Yaw(yaw), false);
            SolidFallback(V3(8.5, 6, 8.5), W3(pos, y + 3.0), yaw);
            if (drive)
            {
                var dwA = pos + face * 4.2f;
                var dd = edge - dwA;
                Box(V3(3.2, 0.03, dd.LengthGd()), W3((dwA + edge) * 0.5f, y + 0.02), Col(0.7, 0.7, 0.68), Yaw(YawDeg(dd)), false);
                var mb = edge + along * 2.8f - face * 1.0f;
                Box(V3(0.08, 1.0, 0.08), W3(mb, y + 0.5), DarkWood, Vec3.Zero, false);
                Box(V3(0.3, 0.3, 0.5), W3(mb, y + 1.1), mailC, Yaw(yaw), false);
            }
            if (hasTree)
            {
                var tp = pos + face * 2.0f + along * 6.5f;
                if (RoadDist(tp) > W * 0.5 + 3.0 && ShortcutDist(tp) > 5.0)
                {
                    Model(treeN, G3(tp), V3(0, treeH, 0), treeY);
                    Trunk(G3(tp), 0.6, 3.0);
                }
            }
        }
    }
}
