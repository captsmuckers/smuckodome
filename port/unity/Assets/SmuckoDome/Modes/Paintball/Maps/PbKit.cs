using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball.Maps
{
    /// <summary>
    /// scripts/modes/paintball/maps/pb_kit.gd (1-414): building blocks the paintball maps share: walls with door / window
    /// holes, stairs, heckler decks, trees, simple colliders. Plus pb_map.gd:97-106 cage and build.gd:305 fence_line /
    /// :521 ramp (the shared Build ones are not ported yet). Physics stays on boxes; models are the look. The Kenney models are not in
    /// the Unity port: a name with a kit piece (<see cref="KitOf"/>, map pass 1) draws that piece fitted to the same collider;
    /// any other model call takes the path Godot takes when the model file is missing (Models.exists false,
    /// Build.model null, ModelHull.body null, ModelHull.shapes empty, ModelHull.trunk_top 0).
    /// </summary>
    public static class PbKit
    {
        public const double DOOR = 2.3;   // door holes: 0 .. 2.3 m (the capsule is 1.7 m)
        public const double SILL = 1.0;   // window holes: 1.0 .. 2.1 m (chest high: shoot through, can't walk through)
        public const double HEAD = 2.1;

        static readonly Rgba Grey = new Rgba(0.6f, 0.6f, 0.62f);

        public static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);
        public static Rgba Col(double r, double g, double b, double a = 1.0) => new Rgba((float)r, (float)g, (float)b, (float)a);
        /// <summary>Godot Color(c, a).</summary>
        public static Rgba WithAlpha(Rgba c, double a) => new Rgba(c.R, c.G, c.B, (float)a);
        static double Deg(double rad) => rad * 180.0 / Math.PI;

        /// <summary>Map pass 1 (2026-12-20): the Godot (Kenney) model names the maps ask for, drawn with our kit pieces
        /// (Assets/ThirdParty, Dress / ThirdPartySetup.MapsPb.cs) and fitted to the same colliders. Names with no row (trees, bushes,
        /// lilies, the neighbours) have no piece yet: they draw what they drew before.</summary>
        public static readonly Dictionary<string, string> KitOf = new Dictionary<string, string>
        {
            ["survival/bucket"] = "kit/drum",
            ["survival/barrel"] = "kit/barrel",
            ["survival/box-large"] = "kit/wood_crate_sq",
            ["furniture/trashcan"] = "lab/garbage_bin",
            ["car/cone"] = "kit/cone",
            ["car/debris-tire"] = "kit/tires",
            ["car/delivery"] = "kit/container",
            ["car/sedan"] = "kit/police_car",
            ["car/taxi"] = "kit/police_car",
            ["car/police"] = "kit/police_car",
            ["car/suv"] = "kit/police_interceptor",
            ["car/hatchback-sports"] = "kit/police_interceptor",
            ["car/van"] = "kit/police_command",
            ["car/truck"] = "kit/police_command",
            ["nature/rock_largeA"] = "kit/barrier_d",
            ["holiday/bench"] = "kit/jersey_barrier",
            ["furniture/loungeSofa"] = "kit/mil_crate",
            ["furniture/kitchenFridge"] = "kit/electric_box_b",
            ["furniture/bedDouble"] = "kit/pallets",
            ["furniture/bookcaseOpen"] = "lab/shelves_b",
            ["suburban/fence"] = "kit/police_fence_b",
        };

        /// <summary>The kit piece for a Godot model name, when it is installed (else null: the old look).</summary>
        public static string? Kit(string model) => KitOf.TryGetValue(model, out var k) && Dress.Has(k) ? k : null;

        /// <summary>Dress.Skin, and the box (for chaining).</summary>
        public static GameObject Skin(GameObject g, string surface, float tile = 2f, Rgba? tint = null)
        {
            Dress.Skin(g, surface, tile, tint is Rgba c ? new Color(c.R, c.G, c.B) : (Color?)null);
            return g;
        }

        /// <summary>Containers stacked along a box (heckler decks, sheds): about 6 m each, doors to +Z.</summary>
        public static void Containers(GameObject box, float seg = 6.5f) => Dress.Tile(box, "kit/container", seg);

        /// <summary>pb_map.gd ground.physics_material_override = PhysicsMaterial.new() (friction 1; Godot takes the lower
        /// friction of two surfaces). The storm changes it.</summary>
        public static void FreshFriction(GameObject ground)
        {
            var c = ground.GetComponent<Collider>();
            if (c == null)
                return;
            c.sharedMaterial = new PhysicsMaterial("ground")
            {
                dynamicFriction = 1f,
                staticFriction = 1f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
        }

        /// <summary>pb_map.gd:97-106 cage: invisible player-only walls (barrier layer, friction 0: running into one in the
        /// air doesn't hold you up there, you slide down) cageH tall round the fight.</summary>
        public static void Cage(Transform root, double xHalf, double zHalf, double cageH)
        {
            const double t = 0.3;
            var slick = new PhysicsMaterial("cage")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Build.Barrier(root, V(xHalf * 2.0 + t * 2.0, cageH, t), V(0, cageH * 0.5 - 1.0, s * (zHalf + t * 0.5)))
                    .GetComponent<Collider>().sharedMaterial = slick;
                Build.Barrier(root, V(t, cageH, zHalf * 2.0 + t * 2.0), V(s * (xHalf + t * 0.5), cageH * 0.5 - 1.0, 0))
                    .GetComponent<Collider>().sharedMaterial = slick;
            }
        }

        /// <summary>build.gd:521 ramp: a slab that rises toward local -Z (rotate with yawDeg). center is the middle of the slope.</summary>
        public static GameObject Ramp(Transform parent, double width, double length, double rise, Vec3 center, double yawDeg, Rgba color)
        {
            double slope = Math.Sqrt(length * length + rise * rise);
            double ang = Deg(Math.Atan2(rise, length));
            return Build.Box(parent, V(width, 0.2, slope), center, color, V(ang, yawDeg, 0));
        }

        /// <summary>build.gd:305 fence_line: a run of fence models from a to b, each segment `seg` m long. The models are
        /// missing, so it draws nothing (kept for the call sites).</summary>
        public static void FenceLine(Transform parent, Vec3 a, Vec3 b, string kind = "suburban/fence", double seg = 1.75, double h = 1.0)
        {
            if (!Build.Draws)
                return;
            var d = b - a;
            double len = d.Length();
            int n = Math.Max(1, (int)Math.Round(len / seg, MidpointRounding.AwayFromZero));
            double yaw = Deg(Math.Atan2(-d.Z, d.X));   // turns the model's +X along a->b
            for (int i = 0; i < n; i++)
            {
                var p = a + d * (float)((i + 0.5) / n);
                if (Kit(kind) is string k)
                    Build.Model(parent, k, p, V(len / n, h, 0.43), yaw, true);
                else
                    Build.Model(parent, kind, p, V(len / n, h, 0), yaw, true);
            }
        }

        /// <summary>A wall along x at z = z, from x0 to x1, standing on y0, h tall. holes: [[a, b, bottom, top], ...] in
        /// world x (a, b any order), bottom / top over y0. Built as solid spans plus the bits above / below holes.</summary>
        public static void WallX(Transform m, double z, double x0, double x1, double y0, double h, Rgba color, double[][]? holes = null, double thick = 0.25, string? surface = null)
            => Wall(m, true, z, Math.Min(x0, x1), Math.Max(x0, x1), y0, h, color, holes, thick, surface);

        /// <summary>The same along z at x = x.</summary>
        public static void WallZ(Transform m, double x, double z0, double z1, double y0, double h, Rgba color, double[][]? holes = null, double thick = 0.25, string? surface = null)
            => Wall(m, false, x, Math.Min(z0, z1), Math.Max(z0, z1), y0, h, color, holes, thick, surface);

        static void Wall(Transform m, bool alongX, double at, double lo, double hi, double y0, double h, Rgba color, double[][]? holes, double thick, string? surface)
        {
            var hs = new List<double[]>();
            if (holes != null)
                foreach (var hh in holes)
                    hs.Add(new[] { Math.Min(hh[0], hh[1]), Math.Max(hh[0], hh[1]), hh[2], hh[3] });
            hs.Sort((a, b) => a[0].CompareTo(b[0]));
            double cur = lo;
            foreach (var hh in hs)
            {
                double a = Math.Clamp(hh[0], lo, hi);
                double b = Math.Clamp(hh[1], lo, hi);
                if (a > cur + 0.01)
                    Seg(m, alongX, at, cur, a, y0, 0.0, h, color, thick, surface);
                if (hh[2] > 0.01)
                    Seg(m, alongX, at, a, b, y0, 0.0, hh[2], color, thick, surface);
                if (hh[3] < h - 0.01)
                    Seg(m, alongX, at, a, b, y0, hh[3], h, color, thick, surface);
                cur = Math.Max(cur, b);
            }
            if (hi > cur + 0.01)
                Seg(m, alongX, at, cur, hi, y0, 0.0, h, color, thick, surface);
        }

        static void Seg(Transform m, bool alongX, double at, double a, double b, double y0, double bot, double top, Rgba color, double thick, string? surface)
        {
            double ln = b - a;
            double hh = top - bot;
            double mid = (a + b) * 0.5;
            double y = y0 + (bot + top) * 0.5;
            var g = alongX ? Build.Box(m, V(ln, hh, thick), V(mid, y, at), color) : Build.Box(m, V(thick, hh, ln), V(at, y, mid), color);
            if (surface != null)
                Skin(g, surface, 2.5f, color.Lightened(0.35));
        }

        /// <summary>A straight flight of stairs: a ramp collider (smooth to walk) with step treads drawn on it.
        /// Rises from `from` (bottom, on its floor) to `to` (top landing edge). Axis-aligned runs only.</summary>
        public static void Stairs(Transform m, Vec3 from, Vec3 to, double width, Rgba color)
        {
            var d = to - from;
            double ln = new Vec2(d.X, d.Z).Length();
            double rise = d.Y;
            double yaw = Deg(Math.Atan2(-d.X, -d.Z));   // Ramp rises toward local -Z
            var mid = (from + to) * 0.5f;
            Ramp(m, width, ln, rise, mid + V(0, -0.1, 0), yaw, color);
            if (!Build.Draws)
                return;
            int n = (int)Math.Ceiling(rise / 0.25);
            var dir = Vec3.Normalize(new Vec3(d.X, 0, d.Z));
            for (int i = 0; i < n; i++)
            {
                double f = (i + 0.5) / n;
                var p = from + dir * (float)(ln * f) + Vec3.UnitY * (float)(rise * f);
                Build.Box(m, Math.Abs(dir.Z) > 0.5 ? V(width, 0.06, ln / n * 0.55) : V(ln / n * 0.55, 0.06, width),
                    p + V(0, 0.02, 0), color.Darkened(0.25), default, false);
            }
        }

        /// <summary>A heckler deck along z = side * deckZ: a raised walkway the eliminated stand on, a rail, invisible walls
        /// so they stay up there. xHalf wide, floor at y.</summary>
        public static void Deck(Transform m, double side, double deckZ, double xHalf, double y, Rgba color, Rgba top, string rail = "suburban/fence", string deckSurface = "")
        {
            double dz = side * deckZ;
            var deck = Build.Box(m, V(xHalf * 2, y, 3.2), V(0, y * 0.5, dz + side * 0.6), color);
            var lid = Build.Box(m, V(xHalf * 2 + 0.4, 0.12, 3.4), V(0, y + 0.06, dz + side * 0.6), top, default, false);
            if (deckSurface == "")
            {
                Containers(deck);   // (the heckler deck: a row of shipping containers: their roofs are the deck)
                if (Dress.Has("kit/container"))
                    lid.SetActive(false);
            }
            else
            {
                Skin(deck, deckSurface, 2.5f);
                Skin(lid, deckSurface, 2.5f, top);
            }
            if (rail != "")
            {
                var rh = new GameObject("deck_rail");   // (the hecklers' rail: out of play, players only; hitbox audit skips it)
                rh.transform.SetParent(m, false);
                FenceLine(rh.transform, V(-xHalf, y + 0.1, dz - side * 0.9), V(xHalf, y + 0.1, dz - side * 0.9), rail, 1.75, 0.9);
            }
            Build.Barrier(m, V(xHalf * 2 + 2, 3.0, 0.3), V(0, y + 1.4, dz - side * 1.0));
            Build.Barrier(m, V(0.3, 3.0, 4), V(-xHalf - 0.2, y + 1.4, dz + side * 0.6));
            Build.Barrier(m, V(0.3, 3.0, 4), V(xHalf + 0.2, y + 1.4, dz + side * 0.6));
            Build.Barrier(m, V(xHalf * 2 + 2, 3.0, 0.3), V(0, y + 1.4, dz + side * 2.3));
        }

        /// <summary>Team base marks: a tarp, the paint bucket, the name painted on the ground. tarp defaults to (4, 7).</summary>
        public static void Base(Transform m, PbMapData map, int t, Vec2? tarp = null)
        {
            var tp = tarp ?? new Vec2(4f, 7f);
            var cols = new[] { Col(0.95, 0.25, 0.2), Col(0.25, 0.5, 1.0) };
            var names = new[] { "RED", "BLUE" };
            var b = map.Bases[t];
            Build.Box(m, V(tp.X, 0.02, tp.Y), b + V(0, 0.012, 0), WithAlpha(cols[t], 0.8), default, false);
            var bucket = map.Buckets[t];
            BucketBody(m, bucket);
            if (PaintDrum(m, bucket) == null && Build.Model(m, "survival/bucket", bucket, V(0, 0.7, 0)) == null)
                Build.Cyl(m, 0.35, 0.6, bucket + V(0, 0.3, 0), cols[t], default, false);
            Build.Cyl(m, 0.3, 0.05, bucket + V(0, 0.62, 0), cols[t], default, false);
            Build.Paint(m, names[t] + "\nBASE", b + V(0, 0.014, 0), 110, cols[t].Lightened(0.55), t == 0 ? 90.0 : -90.0);
        }

        /// <summary>The base's paint bucket: solid up to just under the lid (the lid is a world button, and a press must not
        /// hit the bucket first). No model: the fallback box.</summary>
        public static void BucketBody(Transform m, Vec3 at)
            => Build.Collider(m, V(0.48, 0.6, 0.48), at + V(0, 0.3, 0));

        /// <summary>The base's paint drum (kit): the bucket's collider size, its team-coloured lid stays the game's. Null without it.</summary>
        public static GameObject? PaintDrum(Transform m, Vec3 at)
            => Kit("survival/bucket") is string k ? Build.Model(m, k, at, V(0.56, 0.6, 0.56), 0.0, true) : null;

        /// <summary>A tree: a trunk collider (shots and people stop on it; the canopy is foliage, paint goes through it), a
        /// players-only block over it, and the model, batched by mm if given. No model: trunk_top 0, so the box trunk.</summary>
        public static void Tree(Transform m, Vec3 pos, string model = "nature/tree_oak", double h = 6.0, double trunk = 0.7, Batch? mm = null)
        {
            var fit = V(0, h, 0);
            Build.Collider(m, V(trunk, 4.0, trunk), pos + V(0, 2.0, 0));
            Build.Barrier(m, V(trunk, 6.0, trunk), pos + V(0, 7.0, 0));   // (players only: nobody lands on top of the trunk)
            if (mm != null)
                mm.Add(model, pos, fit, TreeYaw(pos), true);
            else if (Build.Model(m, model, pos, fit, TreeYaw(pos)) == null)
                Build.Cyl(m, trunk * 0.5, 4.0, pos + V(0, 2, 0), Col(0.32, 0.2, 0.12), default, false);
        }

        static double TreeYaw(Vec3 pos) => Math.Abs(pos.X * 37.0 + pos.Z * 91.0) % 360.0;

        /// <summary>A fence: concrete panels fitted to its box (map pass 1), or the plain box without the kit.</summary>
        public static void FenceWall(Transform m, Vec3 size, Vec3 pos, Rgba? color = null)
        {
            var g = Build.Box(m, size, pos, color ?? Col(0.95, 0.95, 0.9));
            Dress.Tile(g, "kit/concrete_fence", 2.6f, 90f);   // (map pass 1: concrete fence panels in the box; the box without them)
        }

        /// <summary>A model that is solid where it looks solid. No model: ModelHull.body is null, so the fallback box
        /// (size, centre) collides (turned by yaw) and, when not batched, a grey box is drawn. Always returns null (the
        /// Godot body is null when it fell back).</summary>
        public static GameObject? Solid(Transform m, string model, Vec3 pos, Vec3 fit, double yaw = 0.0, bool stretch = false, Batch? mm = null,
            (Vec3 Size, Vec3 Centre)? fallback = null)
        {
            if (fallback is { } fb)
            {
                var col = Build.Collider(m, fb.Size, fb.Centre, yaw);
                if (Kit(model) is string k && Dress.FitAligned(col, k) != null)   // (map pass 1: the kit piece fills the collider)
                    return null;
            }
            else if (Kit(model) is string k2)
            {
                Build.Model(m, k2, pos, fit, yaw, stretch);
                return null;
            }
            if (mm != null && !stretch)
                mm.Add(model, pos, fit, yaw);
            else if (Build.Model(m, model, pos, fit, yaw, stretch) == null && fallback is { } fb2 && Build.Draws)
                Build.Box(m, fb2.Size, fb2.Centre, Grey, V(0, yaw, 0), false);
            return null;
        }

        /// <summary>A parked car. No model (ModelHull.shapes empty): two boxes (body + cabin). body: a GameObject to add the
        /// shapes to (a whole row of cars as one body), or null for their own colliders.</summary>
        public static void Car(Transform m, Vec3 pos, double yaw, string model = "car/sedan", Batch? mm = null, double length = 4.2, double width = 1.9,
            Transform? body = null)
        {
            var fit = V(width, 0, length);   // Kenney cars point along their own z
            bool alongZ = Math.Abs(Math.Sin(yaw * Math.PI / 180.0)) < 0.5;
            var sz = alongZ ? V(width, 1.0, length) : V(length, 1.0, width);
            var cab = alongZ ? V(width * 0.9, 0.6, length * 0.5) : V(length * 0.5, 0.6, width * 0.9);
            if (body != null)
            {
                var bp = body.localPosition.ToGd();
                Shape(body, sz, pos + V(0, 0.55, 0) - bp);
                Shape(body, cab, pos + V(0, 1.35, 0) - bp);
            }
            else
            {
                Build.Collider(m, sz, pos + V(0, 0.55, 0));
                Build.Collider(m, cab, pos + V(0, 1.35, 0));
            }
            if (Kit(model) is string k)   // (map pass 1: the kit car over the two boxes: their width, the cab's top, their length)
                Build.Model(m, k, pos, V(width, 1.65, length), yaw, true);
            else if (mm != null)
                mm.Add(model, pos, fit, yaw);
            else
                Build.Model(m, model, pos, fit, yaw);
        }

        /// <summary>pb_kit.gd Batch: add(model, pos, fit, yaw) many times, then flush(m): one MultiMesh per mesh. The models
        /// are missing (Models.place null), so it draws nothing; kept for the call sites.</summary>
        public sealed class Batch
        {
            public int Count;
            readonly List<(string Model, Vec3 Pos, Vec3 Fit, double Yaw)> _kit = new List<(string, Vec3, Vec3, double)>();

            /// <summary>Kenney models are missing (nothing drawn); one with a kit piece (<see cref="KitOf"/>) is placed at Flush.</summary>
            public void Add(string model, Vec3 pos, Vec3 fit, double yaw = 0.0, bool isFoliage = false)
            {
                Count++;
                if (Kit(model) is string k)
                    _kit.Add((k, pos, fit, yaw));
            }

            public void Flush(Transform m)
            {
                foreach (var e in _kit)
                    Build.Model(m, e.Model, e.Pos, e.Fit, e.Yaw);
                _kit.Clear();
                Count = 0;
            }
        }

        /// <summary>A framed (unfinished) wall: studs every `gap` m with top and bottom plates, from lo to hi along x (at
        /// z = at) or along z (at x = at). You can shoot between the studs but not walk through. holes: [[a, b]] door gaps
        /// (no studs, no bottom plate). All studs are one body with many box shapes.</summary>
        public static void FrameWall(Transform m, bool alongX, double at, double lo, double hi, double y0, double h, Rgba color, double[][]? holes = null,
            double gap = 0.62)
        {
            var sb = new GameObject("frame_wall").transform;
            sb.SetParent(m, false);
            var xfs = new List<Vec3>();
            int n = (int)Math.Floor((hi - lo) / gap);
            var spans = new List<(double A, double B)> { (lo, hi) };
            if (holes != null)
                foreach (var hh in holes)
                {
                    double a = Math.Min(hh[0], hh[1]);
                    double b = Math.Max(hh[0], hh[1]);
                    var nxt = new List<(double A, double B)>();
                    foreach (var sp in spans)
                    {
                        if (b <= sp.A || a >= sp.B)
                            nxt.Add(sp);
                        else
                        {
                            if (a > sp.A)
                                nxt.Add((sp.A, a));
                            if (b < sp.B)
                                nxt.Add((b, sp.B));
                        }
                    }
                    spans = nxt;
                }
            var stud = alongX ? V(0.1, h, 0.14) : V(0.14, h, 0.1);
            for (int i = 0; i < n + 1; i++)
            {
                double t = lo + (hi - lo) * i / n;
                bool inside = false;
                foreach (var sp in spans)
                    if (t >= sp.A - 0.01 && t <= sp.B + 0.01)
                        inside = true;
                if (!inside)
                    continue;
                var p = alongX ? V(t, y0 + h * 0.5, at) : V(at, y0 + h * 0.5, t);
                Shape(sb, stud, p);
                xfs.Add(p);
            }
            // plates: top over the whole run (headers over the doors too), bottom under the solid spans
            var top = alongX ? V(hi - lo, 0.12, 0.16) : V(0.16, 0.12, hi - lo);
            var tp = alongX ? V((lo + hi) * 0.5, y0 + h + 0.06, at) : V(at, y0 + h + 0.06, (lo + hi) * 0.5);
            Shape(sb, top, tp);
            if (!Build.Draws)
                return;
            Build.Box(m, top, tp, color.Darkened(0.1), default, false);
            foreach (var sp in spans)
            {
                double ln = sp.B - sp.A;
                var bp = alongX ? V((sp.A + sp.B) * 0.5, y0 + 0.04, at) : V(at, y0 + 0.04, (sp.A + sp.B) * 0.5);
                Build.Box(m, alongX ? V(ln, 0.08, 0.16) : V(0.16, 0.08, ln), bp, color.Darkened(0.1), default, false);
            }
            foreach (var p in xfs)   // (Godot: one MultiMesh)
                Build.Box(m, stud, p, color, default, false);
        }

        /// <summary>pb_kit.gd _shape: a box collision shape on a shared static body (Godot-space position in the body).</summary>
        static void Shape(Transform sb, Vec3 size, Vec3 pos)
        {
            var g = new GameObject("shape");
            g.transform.SetParent(sb, false);
            g.transform.localPosition = pos.ToUnity();
            g.AddComponent<BoxCollider>().size = new Vector3(size.X, size.Y, size.Z);
        }

        /// <summary>A round mound (a dirt pile, a hill): profile [[radius, height], ...] from the rim (height 0) to the top;
        /// a convex collider you can walk up and a smooth lathed mesh (drawn only when something draws).</summary>
        public static GameObject Mound(Transform m, Vec3 c, double[][] profile, Rgba color, int segs = 20)
        {
            var go = new GameObject("mound");
            go.transform.SetParent(m, false);
            go.transform.localPosition = c.ToUnity();
            var verts = new List<Vector3>();
            foreach (var pr in profile)
                for (int k = 0; k < segs; k++)
                {
                    double a = Math.PI * 2.0 * k / segs;
                    verts.Add(V(Math.Cos(a) * pr[0], pr[1], Math.Sin(a) * pr[0]).ToUnity());
                }
            var tris = new List<int>();
            for (int i = 0; i < profile.Length - 1; i++)
                for (int k = 0; k < segs; k++)
                {
                    int k1 = (k + 1) % segs;
                    int p00 = i * segs + k, p01 = i * segs + k1, p10 = (i + 1) * segs + k, p11 = (i + 1) * segs + k1;
                    Tri(verts, tris, p00, p01, p10);
                    Tri(verts, tris, p01, p11, p10);
                }
            var mesh = new Mesh { name = "mound" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
            if (!Build.Draws)
                return go;
            var look = Build.Box(go.transform, Vec3.One, Vec3.Zero, color, default, false);
            look.name = "mound_look";
            look.GetComponent<MeshFilter>().sharedMesh = mesh;
            return go;
        }

        /// <summary>A mound triangle wound to face up and out in Unity (z is mirrored from Godot, so the winding is
        /// chosen from the face normal rather than copied).</summary>
        static void Tri(List<Vector3> v, List<int> tris, int a, int b, int c)
        {
            var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (n.y < 0f)
                (b, c) = (c, b);
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
        }

        /// <summary>Many thin boxes of one size and colour (painted lines, posts): no collision, nothing headless.</summary>
        public static void Many(Transform m, Vec3 size, IList<Vec3> positions, Rgba color, bool ink = false)
        {
            if (!Build.Draws || positions.Count == 0)
                return;
            var g = new GameObject("many").transform;   // (Godot: one MultiMesh)
            g.SetParent(m, false);
            foreach (var p in positions)
                Build.Box(g, size, p, color, default, false);
        }
    }
}
