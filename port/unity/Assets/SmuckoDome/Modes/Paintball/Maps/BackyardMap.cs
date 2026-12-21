using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using B = SmuckoDome.Game.World.Build;
using K = SmuckoDome.Modes.Paintball.Maps.PbKit;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball.Maps
{
    /// <summary>
    /// scripts/modes/paintball/maps/backyard.gd build (59-118) and props (122-145): THE BACKYARD, the original fenced
    /// lawn. Bases east and west, a kiddie pool in the middle, a shed to the north, two trampolines, heckler decks north
    /// and south. (Gary and Linda, the neighbour models, are missing.)
    /// </summary>
    public sealed class BackyardMap : PbMapBuild
    {
        static readonly Rgba GRASS = K.Col(0.36, 0.62, 0.28);
        static readonly Rgba WOOD = K.Col(0.55, 0.38, 0.22);
        static readonly Rgba DARK_WOOD = K.Col(0.32, 0.2, 0.12);
        static readonly Rgba WHITE = K.Col(0.95, 0.95, 0.95);
        static readonly Rgba BLACK = K.Col(0.08, 0.08, 0.08);
        static readonly Rgba[] TEAM_COLORS = { K.Col(0.95, 0.25, 0.2), K.Col(0.25, 0.5, 1.0) };
        static readonly string[] TEAM_NAMES = { "RED", "BLUE" };
        static readonly Vec3 SHED_POS = V(0, 0, -8.8), SHED_SIZE = V(4.0, 2.4, 2.6);
        static readonly Vec3 TABLE_POS = V(0, 0, 9.0), TABLE_SIZE = V(2.4, 0.8, 1.0);

        static Vec3 V(double x, double y, double z) => K.V(x, y, z);

        public override void Build(IPbMapHost m)
        {
            var r = m.Root;
            double HALF_X = Data.Half.X;
            double HALF_Z = Data.Half.Y;
            double deckZ = Data.DeckZ;
            m.WallIn(V(-HALF_X - 3, -3, -HALF_Z - 5), V(HALF_X + 3, 0, HALF_Z + 5));   // hard walls: nobody leaves the map (playtest 2026-11-28)
            Cage(m, HALF_X + 1.3, HALF_Z + 1.4);   // the fences (x) and the low wall under the deck rail (z): no bounce clears them
            Ground = B.Box(r, V(HALF_X * 2 + 6, 1, HALF_Z * 2 + 10), V(0, -0.5, 0), GRASS);
            K.FreshFriction(Ground);
            bool field = Dress.Skin(Ground, "grass", 3f);   // (map pass 1: a real turf field, no painted stripes)
            // Mowed stripes (visual)
            for (int i = 0; i < 9 && !field; i++)
                B.Box(r, V(HALF_X * 2, 0.01, 1.6), V(0, 0.006, -HALF_Z + 1.5 + i * 3.0), GRASS.Lightened(0.08), default, false);
            // Fences (left/right behind the bases), decks north and south for the eliminated
            K.FenceWall(r, V(0.2, 1.4, HALF_Z * 2), V(-HALF_X - 1.2, 0.7, 0));
            K.FenceWall(r, V(0.2, 1.4, HALF_Z * 2), V(HALF_X + 1.2, 0.7, 0));
            foreach (double s in new[] { -1.0, 1.0 })
            {
                double dz = s * deckZ;
                K.Containers(B.Box(r, V(28, 2.2, 3.2), V(0, 1.1, dz + s * 0.6), WOOD));   // (map pass 1: the deck is a row of containers)
                B.Box(r, V(28.4, 0.12, 3.4), V(0, 2.26, dz + s * 0.6), DARK_WOOD, default, false).SetActive(!Dress.Has("kit/container"));
                Dress.Tile(B.Box(r, V(HALF_X * 2 + 2.6, 1.2, 0.2), V(0, 0.6, s * (HALF_Z + 1.2)), WHITE), "kit/concrete_low", 2.4f, 90f);   // low wall under the deck rail
                var rail = new GameObject("deck_rail");   // (the hecklers' rail: out of play; the hitbox audit skips it)
                rail.transform.SetParent(r, false);
                K.FenceLine(rail.transform, V(-14, 2.3, dz - s * 0.9), V(14, 2.3, dz - s * 0.9), "suburban/fence", 1.75, 0.9);
                B.Barrier(r, V(30, 3.0, 0.3), V(0, 3.6, dz - s * 1.0));     // hecklers stay on the deck
                B.Barrier(r, V(0.3, 3.0, 4), V(-14.2, 3.6, dz + s * 0.6));
                B.Barrier(r, V(0.3, 3.0, 4), V(14.2, 3.6, dz + s * 0.6));
                B.Barrier(r, V(30, 3.0, 0.3), V(0, 3.6, dz + s * 2.3));
            }
            // Bases: tarp, paint bucket
            for (int t = 0; t < 2; t++)
            {
                var b = Data.Bases[t];
                B.Box(r, V(4.0, 0.02, 7.0), b + V(0, 0.012, 0), K.WithAlpha(TEAM_COLORS[t], 0.8), default, false);
                var bucket = Data.Buckets[t];
                K.BucketBody(r, bucket);
                if (K.PaintDrum(r, bucket) == null && B.Model(r, "survival/bucket", bucket, V(0, 0.7, 0)) == null)
                    B.Cyl(r, 0.35, 0.6, bucket + V(0, 0.3, 0), TEAM_COLORS[t], default, false);
                B.Cyl(r, 0.3, 0.05, bucket + V(0, 0.62, 0), TEAM_COLORS[t], default, false);
                B.Paint(r, TEAM_NAMES[t] + "\nBASE", b + V(0, 0.012, 0), 110, TEAM_COLORS[t].Lightened(0.55), t == 0 ? 90.0 : -90.0);
            }
            // Kiddie pool in the middle: slippery, but it washes paint off you
            var pool = Data.Pool ?? Vec3.Zero;
            double poolR = Data.PoolR;
            var poolFloor = B.Box(r, V(poolR * 2, 0.06, poolR * 2), pool + V(0, 0.03, 0), K.Col(0.3, 0.6, 0.95));
            poolFloor.AddComponent<SlipperyGround>();
            B.Cyl(r, poolR - 0.05, 0.3, pool + V(0, 0.15, 0), K.Col(0.45, 0.75, 1.0, 0.6), default, false);
            for (int i = 0; i < 10; i++)
            {
                double a = Math.PI * 2.0 * i / 10.0;
                B.Box(r, V(1.4, 0.45, 0.22), pool + V(Math.Cos(a) * poolR, 0.22, Math.Sin(a) * poolR), K.Col(0.95, 0.5, 0.75),
                    V(0, (-a + Math.PI * 0.5) * 180.0 / Math.PI, 0));
            }
            // Garden shed, north middle
            var shed = B.Box(r, SHED_SIZE, SHED_POS + V(0, 1.2, 0), K.Col(0.62, 0.45, 0.3));
            K.Skin(B.Box(r, V(4.6, 0.25, 3.2), V(0, 2.5, -8.8), K.Col(0.35, 0.22, 0.15), V(0, 0, 0), true), "concrete_c", 1.5f);
            var door = B.Box(r, V(1.0, 1.8, 0.05), V(0, 0.9, -7.47), DARK_WOOD, default, false);
            if (Dress.Fit(shed, "kit/container", 0f) != null)   // (map pass 1: the shed is a cut-down container, its doors to the field)
                door.SetActive(false);
            // Trampolines
            double trampR = Data.TrampR, trampTop = Data.TrampTop;
            foreach (var tp in Data.Tramps)
            {
                B.Cyl(r, trampR, trampTop, tp + V(0, trampTop * 0.5, 0), K.Col(0.15, 0.15, 0.18));
                B.Cyl(r, trampR + 0.12, 0.06, tp + V(0, trampTop + 0.02, 0), K.Col(0.2, 0.55, 0.95), default, false);
                B.Paint(r, "BOING", tp + V(0, trampTop + 0.06, 0), 46, K.Col(1, 1, 1, 0.8));
            }
            // Sprinkler heads (flush with the lawn until they come on)
            foreach (var s in Data.Sprinklers)
                B.Cyl(r, 0.12, 0.1, s + V(0, 0.05, 0), K.Col(0.3, 0.3, 0.3), default, false);
            // Trees in the corners (a trunk collider, model on top)
            foreach (var c in new[] { V(-14.5, 0, -10.5), V(14.5, 0, 10.5) })
                K.Tree(r, c, "nature/tree_oak", 6.5, 0.7);
            // Gary and Linda, the neighbours (blower round): models only (missing in the port)
            B.Model(r, "characters/character-male-d", V(12.5, 2.3, -deckZ - 1.6), V(0, 1.7, 0), 0.0);
            B.Model(r, "characters/character-female-c", V(-12.5, 2.3, deckZ + 1.6), V(0, 1.7, 0), 180.0);
            B.Surround(r, Vec3.Zero, new Vec2((float)(HALF_X + 2), (float)(deckZ + 3)), 27, "nswe");
        }

        public override void Props(IPbMapHost m)
        {
            var white = K.Col(0.95, 0.95, 0.95);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                // (boxes that follow the models, hitbox audit 2026-12-04: one 0.7 x 0.8 x 1.6 box stopped paint over the seat)
                m.Furniture("", new GdDict<string, object?>
                {
                    ["color"] = C(white), ["model"] = "furniture/loungeChair", ["model_yaw"] = 90.0, ["mass"] = 18.0, ["fragility"] = 0.0,
                    ["parts"] = new List<object?>
                    {
                        Part(L(0.7, 0.4, 1.6), L(0, -0.2, 0), white),            // seat
                        Part(L(0.15, 0.8, 1.0), L(-0.275, 0, 0), white),         // back
                        Part(L(0.7, 0.65, 0.3), L(0, -0.075, 0.65), white),      // arms
                        Part(L(0.7, 0.65, 0.3), L(0, -0.075, -0.65), white),
                    },
                }, V(s * 4.5, 0.5, -0.8));
                m.Furniture("", new GdDict<string, object?>
                {
                    ["shape"] = "cyl", ["radius"] = 0.35, ["height"] = 0.9, ["color"] = C(K.Col(0.35, 0.4, 0.38)), ["model"] = "lab/garbage_bin",   // (map pass 1: kit pieces; Godot: furniture/trashcan)
                    ["mass"] = 12.0, ["fragility"] = 0.0,
                }, V(s * 12.5, 0.5, 9.5));
                m.Furniture("", new GdDict<string, object?>
                {
                    ["size"] = L(0.8, 1.0, 0.8), ["color"] = C(BLACK), ["mass"] = 30.0, ["fragility"] = 0.0,
                    ["parts"] = new List<object?>
                    {
                        Part(L(0.9, 0.5, 0.6), L(0, 0.35, 0), K.Col(0.15, 0.15, 0.15)),
                        Part(L(0.1, 0.6, 0.1), L(-0.35, -0.2, 0), K.Col(0.3, 0.3, 0.3)),
                        Part(L(0.1, 0.6, 0.1), L(0.35, -0.2, 0), K.Col(0.3, 0.3, 0.3)),
                    },
                }, V(s * 12.0, 0.6, -10.0));
                m.Furniture("", new GdDict<string, object?>
                {
                    ["size"] = L(1.0, 1.0, 1.0), ["color"] = C(K.Col(0.7, 0.55, 0.35)), ["model"] = "kit/wood_crate_sq", ["mass"] = 15.0, ["fragility"] = 0.0,
                }, V(s * 6.0, 0.6, 10.5));
            }
            double tw = TABLE_SIZE.X, td = TABLE_SIZE.Z;
            double tx = tw * 0.5;
            m.Furniture("", new GdDict<string, object?>
            {
                ["color"] = C(WOOD), ["model"] = "furniture/table", ["mass"] = 45.0, ["fragility"] = 0.0,
                ["parts"] = new List<object?>
                {
                    Part(L(tw, 0.2, td), L(0, 0.3, 0), WOOD),                         // top
                    Part(L(0.15, 0.6, 0.1), L(-tx + 0.075, -0.1, -0.45), WOOD),       // legs
                    Part(L(0.15, 0.6, 0.1), L(tx - 0.075, -0.1, -0.45), WOOD),
                    Part(L(0.15, 0.6, 0.1), L(-tx + 0.075, -0.1, 0.45), WOOD),
                    Part(L(0.15, 0.6, 0.1), L(tx - 0.075, -0.1, 0.45), WOOD),
                    Part(L(tw - 0.2, 0.1, 0.1), L(0, -0.25, 0), WOOD),                // stretchers
                    Part(L(0.1, 0.1, 0.8), L(-tx + 0.075, -0.25, 0), WOOD),
                    Part(L(0.1, 0.1, 0.8), L(tx - 0.075, -0.25, 0), WOOD),
                },
            }, TABLE_POS + V(0, 0.5, 0));
        }

        /// <summary>Spawn data encoding (PropBody / other modes): vectors and colours as lists of numbers.</summary>
        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B);
        static GdDict<string, object?> Part(List<object?> size, List<object?> offset, Rgba color)
            => new GdDict<string, object?> { ["size"] = size, ["offset"] = offset, ["color"] = C(color) };
    }
}
