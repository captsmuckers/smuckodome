using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// One model part in Build.add_parts' format (ltw_races.gd:221-230), standing on the ground (y = 0), Godot space.
    /// Shape "" = a box (_b: size, offset, color, rot), "cyl" (_c: radius, height, offset, color, rot),
    /// "sphere" (_s: radius, offset, color). Nocol is always true. Fields a shape does not use stay at their default.
    /// </summary>
    public sealed record RacePart
    {
        /// <summary>"" (box, the GDScript dict has no "shape" key), "cyl" or "sphere".</summary>
        public string Shape { get; init; } = "";
        /// <summary>Box size (box only).</summary>
        public Vector3 Size { get; init; }
        public Vector3 Offset { get; init; }
        public Rgba Color { get; init; }
        /// <summary>Euler degrees (box and cyl; default zero).</summary>
        public Vector3 Rot { get; init; }
        /// <summary>cyl / sphere radius (GDScript float param = double).</summary>
        public double Radius { get; init; }
        /// <summary>cyl height.</summary>
        public double Height { get; init; }
        public bool Nocol { get; init; } = true;
    }

    public static partial class Races
    {
        /// <summary>ltw_races.gd:233 LEAF.</summary>
        public static readonly Rgba Leaf = new Rgba(0.22f, 0.55f, 0.22f);
        /// <summary>ltw_races.gd:234 DIRT.</summary>
        public static readonly Rgba Dirt = new Rgba(0.42f, 0.3f, 0.2f);
        /// <summary>ltw_races.gd:235 STEEL.</summary>
        public static readonly Rgba Steel = new Rgba(0.62f, 0.64f, 0.68f);
        /// <summary>ltw_races.gd:236 DARK.</summary>
        public static readonly Rgba Dark = new Rgba(0.16f, 0.16f, 0.18f);
        /// <summary>ltw_races.gd:237 CHROME.</summary>
        public static readonly Rgba Chrome = new Rgba(0.85f, 0.86f, 0.9f);
        /// <summary>ltw_races.gd:238 WHITE.</summary>
        public static readonly Rgba White = new Rgba(0.94f, 0.94f, 0.92f);

        /// <summary>ltw_races.gd:221-222 _b(s, o, c, rot := Vector3.ZERO): a box part.</summary>
        static RacePart B(Vector3 s, Vector3 o, Rgba c, Vector3 rot = default)
            => new RacePart { Size = s, Offset = o, Color = c, Rot = rot };

        /// <summary>ltw_races.gd:225-226 _c(r, h, o, c, rot := Vector3.ZERO): a cylinder part.</summary>
        static RacePart C(double r, double h, Vector3 o, Rgba c, Vector3 rot = default)
            => new RacePart { Shape = "cyl", Radius = r, Height = h, Offset = o, Color = c, Rot = rot };

        /// <summary>ltw_races.gd:229-230 _s(r, o, c): a sphere part.</summary>
        static RacePart S(double r, Vector3 o, Rgba c)
            => new RacePart { Shape = "sphere", Radius = r, Offset = o, Color = c };

        /// <summary>ltw_races.gd:241-329 parts(r, s): race r (1-4), slot s (0-4): the gadget's model. Anything else: one
        /// magenta box (ltw_races.gd:329, Color.MAGENTA = (1, 0, 1)).</summary>
        public static List<RacePart> Parts(int r, int s) => (r, s) switch
        {
            // thorn hedge: a dark hedge block with thorns
            (1, 0) => new List<RacePart>
            {
                B(new Vector3(1.05f, 0.55f, 1.05f), new Vector3(0, 0.3f, 0), new Rgba(0.17f, 0.4f, 0.17f)),
                S(0.08, new Vector3(0.3f, 0.62f, 0.2f), new Rgba(0.85f, 0.2f, 0.3f)),
                S(0.08, new Vector3(-0.25f, 0.62f, -0.3f), new Rgba(0.85f, 0.2f, 0.3f)),
                B(new Vector3(0.05f, 0.18f, 0.05f), new Vector3(0.5f, 0.45f, 0), new Rgba(0.75f, 0.7f, 0.45f), new Vector3(0, 0, -50)),
                B(new Vector3(0.05f, 0.18f, 0.05f), new Vector3(-0.5f, 0.45f, 0.2f), new Rgba(0.75f, 0.7f, 0.45f), new Vector3(0, 0, 50)),
            },
            // bee hive: a striped dome on a post
            (1, 1) => new List<RacePart>
            {
                C(0.06, 0.55, new Vector3(0, 0.28f, 0), Dirt),
                C(0.36, 0.22, new Vector3(0, 0.62f, 0), new Rgba(0.95f, 0.75f, 0.2f)),
                C(0.33, 0.2, new Vector3(0, 0.82f, 0), new Rgba(0.85f, 0.6f, 0.15f)),
                C(0.26, 0.18, new Vector3(0, 1.0f, 0), new Rgba(0.95f, 0.75f, 0.2f)),
                S(0.1, new Vector3(0, 0.62f, -0.34f), Dark),
                S(0.06, new Vector3(0.35f, 1.1f, 0.1f), new Rgba(1.0f, 0.85f, 0.1f)),
                S(0.06, new Vector3(-0.3f, 1.2f, -0.1f), new Rgba(1.0f, 0.85f, 0.1f)),
            },
            // compost heap: a brown mound in a slatted bin, green stink
            (1, 2) => new List<RacePart>
            {
                B(new Vector3(1.0f, 0.45f, 0.08f), new Vector3(0, 0.23f, 0.46f), new Rgba(0.55f, 0.4f, 0.25f)),
                B(new Vector3(1.0f, 0.45f, 0.08f), new Vector3(0, 0.23f, -0.46f), new Rgba(0.55f, 0.4f, 0.25f)),
                B(new Vector3(0.08f, 0.45f, 1.0f), new Vector3(0.46f, 0.23f, 0), new Rgba(0.55f, 0.4f, 0.25f)),
                B(new Vector3(0.08f, 0.45f, 1.0f), new Vector3(-0.46f, 0.23f, 0), new Rgba(0.55f, 0.4f, 0.25f)),
                S(0.42, new Vector3(0, 0.42f, 0), new Rgba(0.35f, 0.25f, 0.15f)),
                S(0.2, new Vector3(0.1f, 0.95f, 0), new Rgba(0.55f, 0.85f, 0.3f, 1.0f)),
            },
            // tangle vines: a low green tangle with curls
            (1, 3) => new List<RacePart>
            {
                C(0.55, 0.12, new Vector3(0, 0.06f, 0), new Rgba(0.2f, 0.45f, 0.18f)),
                C(0.06, 0.6, new Vector3(0.25f, 0.3f, 0.2f), Leaf, new Vector3(25, 0, 15)),
                C(0.06, 0.6, new Vector3(-0.25f, 0.3f, -0.1f), Leaf, new Vector3(-20, 0, -25)),
                C(0.06, 0.55, new Vector3(0.0f, 0.3f, -0.3f), Leaf, new Vector3(30, 0, 0)),
                S(0.12, new Vector3(0.35f, 0.58f, 0.3f), new Rgba(0.3f, 0.7f, 0.25f)),
                S(0.12, new Vector3(-0.35f, 0.55f, -0.2f), new Rgba(0.3f, 0.7f, 0.25f)),
            },
            // sunflower: a tall stalk, a yellow face with a brown middle
            (1, 4) => new List<RacePart>
            {
                C(0.25, 0.25, new Vector3(0, 0.13f, 0), new Rgba(0.75f, 0.4f, 0.25f)),
                C(0.05, 1.0, new Vector3(0, 0.75f, 0), Leaf),
                B(new Vector3(0.25f, 0.04f, 0.12f), new Vector3(0.14f, 0.7f, 0), Leaf, new Vector3(0, 0, 25)),
                C(0.34, 0.06, new Vector3(0, 1.3f, -0.05f), new Rgba(1.0f, 0.82f, 0.1f), new Vector3(70, 0, 0)),
                C(0.16, 0.08, new Vector3(0, 1.3f, -0.09f), new Rgba(0.4f, 0.25f, 0.1f), new Vector3(70, 0, 0)),
            },
            // nail gun: a red tool box with a nail gun on it
            (2, 0) => new List<RacePart>
            {
                B(new Vector3(1.0f, 0.45f, 0.8f), new Vector3(0, 0.23f, 0), new Rgba(0.8f, 0.15f, 0.12f)),
                B(new Vector3(1.0f, 0.05f, 0.8f), new Vector3(0, 0.47f, 0), Steel),
                B(new Vector3(0.18f, 0.2f, 0.5f), new Vector3(0, 0.62f, -0.05f), new Rgba(0.95f, 0.6f, 0.1f)),
                B(new Vector3(0.12f, 0.28f, 0.12f), new Vector3(0, 0.55f, 0.2f), Dark),
                C(0.04, 0.2, new Vector3(0, 0.62f, -0.38f), Steel, new Vector3(90, 0, 0)),
            },
            // jumper cables: a car battery with red / black clamps up on posts
            (2, 1) => new List<RacePart>
            {
                B(new Vector3(0.7f, 0.5f, 0.5f), new Vector3(0, 0.25f, 0), new Rgba(0.15f, 0.15f, 0.17f)),
                B(new Vector3(0.7f, 0.06f, 0.5f), new Vector3(0, 0.53f, 0), new Rgba(0.95f, 0.6f, 0.15f)),
                C(0.04, 0.6, new Vector3(0.2f, 0.85f, 0), new Rgba(0.85f, 0.15f, 0.1f)),
                C(0.04, 0.6, new Vector3(-0.2f, 0.85f, 0), Dark),
                B(new Vector3(0.14f, 0.12f, 0.2f), new Vector3(0.2f, 1.2f, 0), new Rgba(0.9f, 0.2f, 0.15f)),
                B(new Vector3(0.14f, 0.12f, 0.2f), new Vector3(-0.2f, 1.2f, 0), new Rgba(0.25f, 0.25f, 0.27f)),
                S(0.07, new Vector3(0, 1.3f, 0), new Rgba(0.6f, 0.85f, 1.0f)),
            },
            // paint sprayer: a paint can with a spray gun, splats
            (2, 2) => new List<RacePart>
            {
                C(0.3, 0.55, new Vector3(0, 0.28f, 0), new Rgba(0.85f, 0.85f, 0.9f)),
                C(0.31, 0.12, new Vector3(0, 0.36f, 0), new Rgba(0.3f, 0.55f, 1.0f)),
                B(new Vector3(0.12f, 0.3f, 0.12f), new Vector3(0, 0.7f, 0), Dark),
                B(new Vector3(0.12f, 0.1f, 0.45f), new Vector3(0, 0.85f, -0.15f), new Rgba(0.95f, 0.6f, 0.1f)),
                C(0.35, 0.02, new Vector3(0.25f, 0.01f, 0.3f), new Rgba(1.0f, 0.3f, 0.6f)),
                C(0.25, 0.02, new Vector3(-0.3f, 0.01f, -0.25f), new Rgba(0.3f, 0.9f, 0.4f)),
            },
            // oil slick: a black puddle and a tipped oil drum
            (2, 3) => new List<RacePart>
            {
                C(0.56, 0.03, new Vector3(0, 0.02f, 0), new Rgba(0.08f, 0.08f, 0.1f)),
                C(0.25, 0.6, new Vector3(0.2f, 0.25f, 0.1f), new Rgba(0.2f, 0.35f, 0.6f), new Vector3(0, 0, 80)),
                C(0.26, 0.04, new Vector3(0.2f, 0.25f, 0.1f), new Rgba(0.75f, 0.75f, 0.8f), new Vector3(0, 0, 80)),
                S(0.1, new Vector3(-0.3f, 0.06f, -0.2f), new Rgba(0.2f, 0.15f, 0.3f)),
            },
            // workbench: a wooden bench with a vise and tools hanging
            (2, 4) => new List<RacePart>
            {
                B(new Vector3(1.0f, 0.08f, 0.6f), new Vector3(0, 0.6f, 0), new Rgba(0.7f, 0.5f, 0.3f)),
                B(new Vector3(0.08f, 0.6f, 0.08f), new Vector3(0.42f, 0.3f, 0.24f), new Rgba(0.5f, 0.35f, 0.2f)),
                B(new Vector3(0.08f, 0.6f, 0.08f), new Vector3(-0.42f, 0.3f, 0.24f), new Rgba(0.5f, 0.35f, 0.2f)),
                B(new Vector3(0.08f, 0.6f, 0.08f), new Vector3(0.42f, 0.3f, -0.24f), new Rgba(0.5f, 0.35f, 0.2f)),
                B(new Vector3(0.08f, 0.6f, 0.08f), new Vector3(-0.42f, 0.3f, -0.24f), new Rgba(0.5f, 0.35f, 0.2f)),
                B(new Vector3(0.2f, 0.18f, 0.18f), new Vector3(0.3f, 0.73f, 0.1f), Steel),
                B(new Vector3(1.0f, 0.6f, 0.05f), new Vector3(0, 0.95f, -0.3f), new Rgba(0.55f, 0.45f, 0.35f)),
                B(new Vector3(0.06f, 0.3f, 0.04f), new Vector3(-0.25f, 1.0f, -0.26f), new Rgba(0.9f, 0.2f, 0.15f)),
                B(new Vector3(0.06f, 0.3f, 0.04f), new Vector3(0.0f, 1.0f, -0.26f), new Rgba(0.95f, 0.75f, 0.15f)),
            },
            // toaster: a chrome box with two slices poking up
            (3, 0) => new List<RacePart>
            {
                B(new Vector3(0.7f, 0.5f, 0.45f), new Vector3(0, 0.25f, 0), Chrome),
                B(new Vector3(0.72f, 0.08f, 0.47f), new Vector3(0, 0.04f, 0), Dark),
                B(new Vector3(0.22f, 0.25f, 0.06f), new Vector3(0.14f, 0.58f, 0), new Rgba(0.85f, 0.6f, 0.3f)),
                B(new Vector3(0.22f, 0.25f, 0.06f), new Vector3(-0.14f, 0.58f, 0), new Rgba(0.85f, 0.6f, 0.3f)),
                B(new Vector3(0.06f, 0.12f, 0.04f), new Vector3(0.38f, 0.3f, 0), Dark),
            },
            // popcorn popper: a red cart with a glass box of popcorn
            (3, 1) => new List<RacePart>
            {
                B(new Vector3(0.6f, 0.45f, 0.6f), new Vector3(0, 0.23f, 0), new Rgba(0.85f, 0.15f, 0.12f)),
                B(new Vector3(0.56f, 0.5f, 0.56f), new Vector3(0, 0.72f, 0), new Rgba(0.85f, 0.92f, 1.0f, 1.0f)),
                S(0.18, new Vector3(0.05f, 0.6f, 0.05f), new Rgba(1.0f, 0.95f, 0.7f)),
                S(0.12, new Vector3(-0.12f, 0.72f, -0.1f), new Rgba(1.0f, 0.95f, 0.7f)),
                B(new Vector3(0.66f, 0.1f, 0.66f), new Vector3(0, 1.02f, 0), new Rgba(0.85f, 0.15f, 0.12f)),
                C(0.08, 0.15, new Vector3(0, 1.13f, 0), new Rgba(1.0f, 0.85f, 0.2f)),
            },
            // hot sauce: a tall red bottle with a green cap
            (3, 2) => new List<RacePart>
            {
                C(0.24, 0.7, new Vector3(0, 0.35f, 0), new Rgba(0.85f, 0.12f, 0.1f)),
                C(0.1, 0.3, new Vector3(0, 0.85f, 0), new Rgba(0.85f, 0.12f, 0.1f)),
                C(0.11, 0.12, new Vector3(0, 1.05f, 0), new Rgba(0.2f, 0.6f, 0.25f)),
                B(new Vector3(0.3f, 0.25f, 0.02f), new Vector3(0, 0.38f, -0.24f), White),
                S(0.06, new Vector3(0, 0.38f, -0.26f), new Rgba(1.0f, 0.5f, 0.1f)),
            },
            // freezer: a white chest freezer with frost on top
            (3, 3) => new List<RacePart>
            {
                B(new Vector3(1.0f, 0.6f, 0.7f), new Vector3(0, 0.3f, 0), White),
                B(new Vector3(1.02f, 0.06f, 0.72f), new Vector3(0, 0.62f, 0), new Rgba(0.8f, 0.85f, 0.9f)),
                B(new Vector3(0.3f, 0.05f, 0.05f), new Vector3(0, 0.5f, -0.37f), Steel),
                S(0.12, new Vector3(0.25f, 0.68f, 0.1f), new Rgba(0.75f, 0.92f, 1.0f)),
                S(0.09, new Vector3(-0.3f, 0.67f, -0.1f), new Rgba(0.75f, 0.92f, 1.0f)),
            },
            // frying pan: a big black pan on a stand, handle up
            (3, 4) => new List<RacePart>
            {
                C(0.08, 0.5, new Vector3(0, 0.25f, 0), Dark),
                C(0.42, 0.08, new Vector3(0, 0.55f, 0), new Rgba(0.12f, 0.12f, 0.13f), new Vector3(-25, 0, 0)),
                C(0.36, 0.02, new Vector3(0, 0.6f, 0.02f), new Rgba(0.3f, 0.3f, 0.32f), new Vector3(-25, 0, 0)),
                B(new Vector3(0.08f, 0.06f, 0.55f), new Vector3(0, 0.75f, 0.6f), new Rgba(0.45f, 0.3f, 0.2f), new Vector3(-25, 0, 0)),
            },
            // squirt gun: a little orange water pistol on a float
            (4, 0) => new List<RacePart>
            {
                C(0.45, 0.14, new Vector3(0, 0.07f, 0), new Rgba(0.3f, 0.75f, 1.0f)),
                B(new Vector3(0.16f, 0.22f, 0.4f), new Vector3(0, 0.3f, 0), new Rgba(1.0f, 0.55f, 0.1f)),
                B(new Vector3(0.12f, 0.3f, 0.12f), new Vector3(0, 0.18f, 0.18f), new Rgba(0.2f, 0.65f, 0.3f)),
                C(0.05, 0.15, new Vector3(0, 0.32f, -0.27f), new Rgba(1.0f, 0.85f, 0.2f), new Vector3(90, 0, 0)),
            },
            // super soaker: a big green blaster with a tank, up on a tripod
            (4, 1) => new List<RacePart>
            {
                C(0.04, 0.8, new Vector3(0.2f, 0.4f, 0), Steel, new Vector3(0, 0, 15)),
                C(0.04, 0.8, new Vector3(-0.2f, 0.4f, 0), Steel, new Vector3(0, 0, -15)),
                B(new Vector3(0.22f, 0.22f, 0.85f), new Vector3(0, 0.88f, -0.05f), new Rgba(0.25f, 0.75f, 0.3f)),
                C(0.16, 0.35, new Vector3(0, 1.1f, 0.15f), new Rgba(1.0f, 0.85f, 0.2f)),
                C(0.06, 0.25, new Vector3(0, 0.88f, -0.55f), new Rgba(1.0f, 0.45f, 0.1f), new Vector3(90, 0, 0)),
            },
            // cannonball: a diving board on a blue block
            (4, 2) => new List<RacePart>
            {
                B(new Vector3(0.6f, 0.5f, 0.6f), new Vector3(0, 0.25f, 0.2f), new Rgba(0.3f, 0.55f, 0.95f)),
                B(new Vector3(0.3f, 0.05f, 1.0f), new Vector3(0, 0.55f, -0.15f), White, new Vector3(-6, 0, 0)),
                B(new Vector3(0.06f, 0.3f, 0.06f), new Vector3(0.18f, 0.7f, 0.4f), Chrome),
                B(new Vector3(0.06f, 0.3f, 0.06f), new Vector3(-0.18f, 0.7f, 0.4f), Chrome),
                S(0.15, new Vector3(0, 0.75f, -0.5f), new Rgba(0.15f, 0.15f, 0.2f)),
            },
            // wave machine: a blue box with a curling white wave
            (4, 3) => new List<RacePart>
            {
                B(new Vector3(0.9f, 0.35f, 0.6f), new Vector3(0, 0.18f, 0), new Rgba(0.15f, 0.45f, 0.85f)),
                C(0.3, 0.8, new Vector3(0, 0.55f, 0), new Rgba(0.4f, 0.75f, 1.0f), new Vector3(0, 0, 90)),
                C(0.2, 0.82, new Vector3(0, 0.62f, -0.08f), White, new Vector3(0, 0, 90)),
                B(new Vector3(0.2f, 0.15f, 0.1f), new Vector3(0.3f, 0.3f, 0.32f), new Rgba(1.0f, 0.85f, 0.2f)),
            },
            // lifeguard chair: a tall white chair with a red cross and a whistle
            (4, 4) => new List<RacePart>
            {
                B(new Vector3(0.07f, 1.2f, 0.07f), new Vector3(0.3f, 0.6f, 0.25f), White),
                B(new Vector3(0.07f, 1.2f, 0.07f), new Vector3(-0.3f, 0.6f, 0.25f), White),
                B(new Vector3(0.07f, 1.2f, 0.07f), new Vector3(0.3f, 0.6f, -0.25f), White),
                B(new Vector3(0.07f, 1.2f, 0.07f), new Vector3(-0.3f, 0.6f, -0.25f), White),
                B(new Vector3(0.7f, 0.08f, 0.6f), new Vector3(0, 1.2f, 0), White),
                B(new Vector3(0.7f, 0.45f, 0.06f), new Vector3(0, 1.45f, 0.28f), new Rgba(0.9f, 0.2f, 0.15f)),
                B(new Vector3(0.2f, 0.06f, 0.02f), new Vector3(0, 1.48f, 0.25f), White),
                B(new Vector3(0.06f, 0.2f, 0.02f), new Vector3(0, 1.48f, 0.25f), White),
                C(0.25, 0.08, new Vector3(0, 0.3f, 0), new Rgba(1.0f, 0.85f, 0.2f), new Vector3(90, 0, 0)),
            },
            _ => new List<RacePart>
            {
                B(new Vector3(0.8f, 0.8f, 0.8f), new Vector3(0, 0.4f, 0), new Rgba(1f, 0f, 1f)),
            },
        };

        /// <summary>ltw_races.gd:332-417 branch_parts(r, s, b): what a level-4 branch adds on top. Anything else: an empty list.</summary>
        public static List<RacePart> BranchParts(int r, int s, int b) => (r, s, b) switch
        {
            // GREEN THUMB
            (1, 0, 0) => new List<RacePart>   // ROSE BUSH
            {
                S(0.14, new Vector3(0.2f, 0.7f, 0.1f), new Rgba(0.95f, 0.15f, 0.3f)),
                S(0.14, new Vector3(-0.2f, 0.72f, -0.15f), new Rgba(0.95f, 0.15f, 0.3f)),
                S(0.12, new Vector3(0, 0.75f, 0.3f), new Rgba(1.0f, 0.5f, 0.65f)),
            },
            (1, 0, 1) => new List<RacePart>   // CACTUS
            {
                C(0.16, 0.7, new Vector3(0, 0.9f, 0), new Rgba(0.3f, 0.6f, 0.3f)),
                C(0.08, 0.3, new Vector3(0.22f, 0.95f, 0), new Rgba(0.3f, 0.6f, 0.3f), new Vector3(0, 0, -60)),
            },
            (1, 1, 0) => new List<RacePart>   // KILLER BEES
            {
                S(0.08, new Vector3(0.4f, 1.3f, 0.2f), Dark),
                S(0.08, new Vector3(-0.4f, 1.35f, 0), Dark),
                S(0.08, new Vector3(0.1f, 1.45f, -0.3f), Dark),
                S(0.08, new Vector3(-0.1f, 1.5f, 0.3f), new Rgba(1f, 0.85f, 0.1f)),
            },
            (1, 1, 1) => new List<RacePart>   // HONEY POT
            {
                C(0.2, 0.25, new Vector3(0, 1.2f, 0), new Rgba(0.95f, 0.65f, 0.1f)),
                C(0.22, 0.04, new Vector3(0, 1.33f, 0), new Rgba(0.7f, 0.4f, 0.15f)),
            },
            (1, 2, 0) => new List<RacePart>   // MUSHROOM RING
            {
                C(0.1, 0.25, new Vector3(0.38f, 0.6f, 0.38f), White),
                S(0.16, new Vector3(0.38f, 0.75f, 0.38f), new Rgba(0.85f, 0.15f, 0.1f)),
                C(0.1, 0.25, new Vector3(-0.38f, 0.6f, -0.38f), White),
                S(0.16, new Vector3(-0.38f, 0.75f, -0.38f), new Rgba(0.85f, 0.15f, 0.1f)),
            },
            (1, 2, 1) => new List<RacePart>   // ROT PILE
            {
                S(0.3, new Vector3(0, 1.0f, 0), new Rgba(0.45f, 0.7f, 0.2f)),
                S(0.12, new Vector3(0.15f, 1.3f, 0), new Rgba(0.6f, 0.8f, 0.3f)),
            },
            (1, 3, 0) => new List<RacePart>   // KUDZU
            {
                S(0.3, new Vector3(0.2f, 0.5f, 0.1f), new Rgba(0.15f, 0.5f, 0.15f)),
                S(0.28, new Vector3(-0.25f, 0.48f, -0.15f), new Rgba(0.2f, 0.55f, 0.2f)),
            },
            (1, 3, 1) => new List<RacePart>   // POISON IVY
            {
                B(new Vector3(0.22f, 0.05f, 0.16f), new Vector3(0.2f, 0.62f, 0.2f), new Rgba(0.2f, 0.75f, 0.2f), new Vector3(0, 30, 20)),
                B(new Vector3(0.22f, 0.05f, 0.16f), new Vector3(-0.2f, 0.6f, -0.15f), new Rgba(0.6f, 0.15f, 0.15f), new Vector3(0, -30, -20)),
                B(new Vector3(0.22f, 0.05f, 0.16f), new Vector3(0.0f, 0.66f, -0.3f), new Rgba(0.2f, 0.75f, 0.2f)),
            },
            (1, 4, 0) => new List<RacePart>   // SUNFLOWER FIELD
            {
                C(0.04, 0.7, new Vector3(0.4f, 0.45f, 0.3f), Leaf),
                C(0.18, 0.05, new Vector3(0.4f, 0.82f, 0.3f), new Rgba(1.0f, 0.82f, 0.1f), new Vector3(70, 0, 0)),
                C(0.04, 0.7, new Vector3(-0.4f, 0.45f, 0.3f), Leaf),
                C(0.18, 0.05, new Vector3(-0.4f, 0.82f, 0.3f), new Rgba(1.0f, 0.82f, 0.1f), new Vector3(70, 0, 0)),
            },
            (1, 4, 1) => new List<RacePart>   // GIANT SUNFLOWER
            {
                C(0.5, 0.06, new Vector3(0, 1.32f, -0.03f), new Rgba(1.0f, 0.7f, 0.05f), new Vector3(70, 0, 0)),
            },
            // GARAGE
            (2, 0, 0) => new List<RacePart>   // RIVET GUN
            {
                C(0.08, 0.35, new Vector3(0, 0.75f, -0.3f), Steel, new Vector3(90, 0, 0)),
                B(new Vector3(0.28f, 0.22f, 0.25f), new Vector3(0, 0.78f, 0.05f), new Rgba(0.9f, 0.75f, 0.15f)),
            },
            (2, 0, 1) => new List<RacePart>   // STAPLE GATLING
            {
                C(0.14, 0.4, new Vector3(0, 0.75f, -0.2f), Dark, new Vector3(90, 0, 0)),
                C(0.05, 0.42, new Vector3(0.07f, 0.75f, -0.2f), Steel, new Vector3(90, 0, 0)),
                C(0.05, 0.42, new Vector3(-0.07f, 0.75f, -0.2f), Steel, new Vector3(90, 0, 0)),
            },
            (2, 1, 0) => new List<RacePart>   // CAR BATTERY
            {
                B(new Vector3(0.8f, 0.3f, 0.55f), new Vector3(0, 0.15f, 0), new Rgba(0.15f, 0.3f, 0.6f)),
                S(0.1, new Vector3(0, 1.4f, 0), new Rgba(0.5f, 0.8f, 1.0f)),
            },
            (2, 1, 1) => new List<RacePart>   // TESLA COIL
            {
                C(0.12, 0.7, new Vector3(0, 1.35f, 0), new Rgba(0.75f, 0.5f, 0.25f)),
                S(0.2, new Vector3(0, 1.8f, 0), new Rgba(0.6f, 0.85f, 1.0f)),
                C(0.25, 0.05, new Vector3(0, 1.5f, 0), Chrome),
            },
            (2, 2, 0) => new List<RacePart>   // SPRAY BOOTH
            {
                B(new Vector3(1.0f, 0.9f, 0.06f), new Vector3(0, 0.45f, 0.48f), new Rgba(0.95f, 0.95f, 0.95f, 1.0f)),
                B(new Vector3(0.3f, 0.3f, 0.05f), new Vector3(0.2f, 0.55f, 0.5f), new Rgba(1.0f, 0.3f, 0.6f)),
            },
            (2, 2, 1) => new List<RacePart>   // SANDBLASTER
            {
                C(0.15, 0.5, new Vector3(0.35f, 0.3f, 0.3f), new Rgba(0.85f, 0.75f, 0.55f)),
                B(new Vector3(0.1f, 0.1f, 0.5f), new Vector3(0, 0.95f, -0.3f), Steel),
            },
            (2, 3, 0) => new List<RacePart>   // GREASE FIRE
            {
                S(0.16, new Vector3(-0.2f, 0.2f, 0), new Rgba(1.0f, 0.5f, 0.1f)),
                S(0.12, new Vector3(-0.35f, 0.28f, 0.15f), new Rgba(1.0f, 0.8f, 0.2f)),
                S(0.1, new Vector3(-0.1f, 0.3f, -0.25f), new Rgba(1.0f, 0.4f, 0.1f)),
            },
            (2, 3, 1) => new List<RacePart>   // TAR PIT
            {
                C(0.6, 0.08, new Vector3(0, 0.05f, 0), new Rgba(0.05f, 0.05f, 0.05f)),
                S(0.12, new Vector3(-0.2f, 0.1f, 0.25f), new Rgba(0.1f, 0.1f, 0.1f)),
            },
            (2, 4, 0) => new List<RacePart>   // TOOL WALL
            {
                B(new Vector3(1.0f, 0.9f, 0.06f), new Vector3(0, 1.2f, -0.35f), new Rgba(0.35f, 0.55f, 0.35f)),
                B(new Vector3(0.08f, 0.35f, 0.04f), new Vector3(0.3f, 1.25f, -0.3f), Steel),
                B(new Vector3(0.25f, 0.08f, 0.04f), new Vector3(-0.3f, 1.35f, -0.3f), new Rgba(0.9f, 0.2f, 0.15f)),
            },
            (2, 4, 1) => new List<RacePart>   // POWER STRIP
            {
                B(new Vector3(0.6f, 0.1f, 0.16f), new Vector3(0, 0.7f, 0.15f), new Rgba(0.95f, 0.95f, 0.9f)),
                S(0.05, new Vector3(0.22f, 0.77f, 0.15f), new Rgba(1.0f, 0.2f, 0.2f)),
                C(0.03, 0.6, new Vector3(-0.3f, 0.4f, 0.25f), Dark),
            },
            // KITCHEN
            (3, 0, 0) => new List<RacePart>   // TOASTER OVEN
            {
                B(new Vector3(0.85f, 0.35f, 0.55f), new Vector3(0, 0.75f, 0), Dark),
                B(new Vector3(0.5f, 0.2f, 0.04f), new Vector3(0, 0.75f, -0.28f), new Rgba(1.0f, 0.55f, 0.15f)),
            },
            (3, 0, 1) => new List<RacePart>   // WAFFLE IRON
            {
                B(new Vector3(0.6f, 0.06f, 0.45f), new Vector3(0, 0.78f, 0), new Rgba(0.95f, 0.75f, 0.35f)),
                B(new Vector3(0.6f, 0.06f, 0.45f), new Vector3(0, 0.84f, 0), new Rgba(0.85f, 0.6f, 0.25f)),
            },
            (3, 1, 0) => new List<RacePart>   // KETTLE CORN
            {
                S(0.2, new Vector3(0, 1.25f, 0), new Rgba(0.95f, 0.75f, 0.35f)),
                S(0.12, new Vector3(0.18f, 1.2f, 0.1f), new Rgba(1.0f, 0.9f, 0.6f)),
            },
            (3, 1, 1) => new List<RacePart>   // COTTON CANDY
            {
                C(0.03, 0.4, new Vector3(0, 1.3f, 0), White),
                S(0.25, new Vector3(0, 1.55f, 0), new Rgba(1.0f, 0.6f, 0.8f)),
            },
            (3, 2, 0) => new List<RacePart>   // GHOST PEPPER
            {
                B(new Vector3(0.15f, 0.4f, 0.1f), new Vector3(0, 1.25f, 0), new Rgba(0.9f, 0.9f, 0.9f)),
                S(0.14, new Vector3(0, 1.45f, 0), White),
                S(0.04, new Vector3(0.05f, 1.48f, -0.13f), Dark),
            },
            (3, 2, 1) => new List<RacePart>   // FLAMBE
            {
                S(0.2, new Vector3(0, 1.3f, 0), new Rgba(1.0f, 0.5f, 0.1f)),
                S(0.13, new Vector3(0, 1.5f, 0), new Rgba(1.0f, 0.85f, 0.2f)),
            },
            (3, 3, 0) => new List<RacePart>   // DEEP FREEZE
            {
                S(0.18, new Vector3(0.2f, 0.75f, 0.15f), new Rgba(0.7f, 0.9f, 1.0f)),
                S(0.15, new Vector3(-0.25f, 0.73f, -0.1f), new Rgba(0.7f, 0.9f, 1.0f)),
                S(0.12, new Vector3(0.0f, 0.8f, -0.2f), White),
            },
            (3, 3, 1) => new List<RacePart>   // ICE MAKER
            {
                B(new Vector3(0.18f, 0.18f, 0.18f), new Vector3(0.2f, 0.75f, 0.1f), new Rgba(0.75f, 0.92f, 1.0f), new Vector3(20, 30, 0)),
                B(new Vector3(0.18f, 0.18f, 0.18f), new Vector3(-0.15f, 0.75f, -0.15f), new Rgba(0.75f, 0.92f, 1.0f), new Vector3(-20, 10, 15)),
            },
            (3, 4, 0) => new List<RacePart>   // CAST IRON
            {
                C(0.5, 0.1, new Vector3(0, 0.6f, 0), new Rgba(0.08f, 0.08f, 0.08f), new Vector3(-25, 0, 0)),
            },
            (3, 4, 1) => new List<RacePart>   // WOK
            {
                S(0.4, new Vector3(0, 0.75f, 0), new Rgba(0.2f, 0.2f, 0.22f)),
                B(new Vector3(0.08f, 0.06f, 0.5f), new Vector3(0.45f, 0.85f, 0), new Rgba(0.45f, 0.3f, 0.2f), new Vector3(0, 90, 0)),
            },
            // POOL PARTY
            (4, 0, 0) => new List<RacePart>   // WATER BLASTER
            {
                C(0.16, 0.35, new Vector3(0, 0.55f, 0.05f), new Rgba(0.3f, 0.5f, 1.0f)),
                C(0.07, 0.3, new Vector3(0, 0.4f, -0.4f), new Rgba(0.2f, 0.2f, 0.25f), new Vector3(90, 0, 0)),
            },
            (4, 0, 1) => new List<RacePart>   // SPRAY PARK
            {
                C(0.04, 0.6, new Vector3(0.3f, 0.3f, 0.3f), new Rgba(1.0f, 0.85f, 0.2f)),
                S(0.12, new Vector3(0.3f, 0.65f, 0.3f), new Rgba(0.4f, 0.8f, 1.0f)),
                C(0.04, 0.6, new Vector3(-0.3f, 0.3f, -0.3f), new Rgba(1.0f, 0.3f, 0.5f)),
                S(0.12, new Vector3(-0.3f, 0.65f, -0.3f), new Rgba(0.4f, 0.8f, 1.0f)),
            },
            (4, 1, 0) => new List<RacePart>   // HYDRO CANNON
            {
                C(0.13, 0.7, new Vector3(0, 1.0f, -0.3f), new Rgba(0.2f, 0.3f, 0.75f), new Vector3(90, 0, 0)),
                C(0.2, 0.4, new Vector3(0, 1.3f, 0.2f), new Rgba(0.3f, 0.55f, 1.0f)),
            },
            (4, 1, 1) => new List<RacePart>   // BALLOON MORTAR
            {
                S(0.2, new Vector3(0, 1.3f, 0), new Rgba(1.0f, 0.3f, 0.5f)),
                S(0.16, new Vector3(0.25f, 1.2f, 0.1f), new Rgba(0.3f, 0.85f, 0.4f)),
            },
            (4, 2, 0) => new List<RacePart>   // BELLY FLOP
            {
                B(new Vector3(0.35f, 0.05f, 1.2f), new Vector3(0, 0.95f, -0.2f), new Rgba(0.95f, 0.85f, 0.2f), new Vector3(-6, 0, 0)),
                B(new Vector3(0.06f, 0.4f, 0.06f), new Vector3(0, 0.75f, 0.3f), Chrome),
            },
            (4, 2, 1) => new List<RacePart>   // DEPTH CHARGE
            {
                S(0.25, new Vector3(0, 0.85f, -0.5f), Dark),
                C(0.04, 0.25, new Vector3(0, 1.1f, -0.5f), new Rgba(1.0f, 0.5f, 0.1f)),
            },
            (4, 3, 0) => new List<RacePart>   // TSUNAMI
            {
                C(0.38, 0.9, new Vector3(0, 0.95f, 0), new Rgba(0.25f, 0.6f, 1.0f), new Vector3(0, 0, 90)),
                C(0.25, 0.92, new Vector3(0, 1.05f, -0.1f), White, new Vector3(0, 0, 90)),
            },
            (4, 3, 1) => new List<RacePart>   // LAZY RIVER
            {
                C(0.5, 0.06, new Vector3(0, 0.4f, 0), new Rgba(0.4f, 0.8f, 1.0f)),
                C(0.18, 0.08, new Vector3(0.25f, 0.45f, 0.2f), new Rgba(1.0f, 0.45f, 0.6f)),
            },
            (4, 4, 0) => new List<RacePart>   // HEAD LIFEGUARD
            {
                C(0.35, 0.05, new Vector3(0, 1.75f, 0), new Rgba(0.9f, 0.2f, 0.15f)),
                C(0.04, 0.35, new Vector3(0, 1.55f, 0), White),
            },
            (4, 4, 1) => new List<RacePart>   // SNACK BAR
            {
                B(new Vector3(0.8f, 0.5f, 0.5f), new Vector3(0, 0.25f, -0.4f), new Rgba(1.0f, 0.85f, 0.3f)),
                B(new Vector3(0.85f, 0.08f, 0.55f), new Vector3(0, 0.55f, -0.4f), new Rgba(0.9f, 0.2f, 0.15f)),
            },
            _ => new List<RacePart>(),
        };

        /// <summary>ltw_races.gd:420-431 dt_color(dt): shot / stream colour by damage type.</summary>
        public static Rgba DtColor(string dt) => dt switch
        {
            "fire" => new Rgba(1.0f, 0.45f, 0.1f),
            "impact" => new Rgba(0.85f, 0.95f, 0.3f),
            "zap" => new Rgba(0.6f, 0.75f, 1.0f),
            "toxic" => new Rgba(0.55f, 0.9f, 0.2f),
            _ => new Rgba(0.4f, 0.75f, 1.0f),
        };
    }
}
