using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.CritterCourt
{
    /// <summary>One look part (animals.gd:79 parts(): shape box|sphere|cyl|cone, sphere radius, size (box) or (r, h, r2)
    /// (cyl / cone), offset, colour, rotation in degrees, scale, tag wing|leg|tail|shell).</summary>
    public sealed class CcPart
    {
        public readonly string S, T;
        public readonly double R;
        public readonly Vec3 Z, O, Rot, K;
        public readonly Rgba C;

        public CcPart(string s, double r, Vec3 z, Vec3 o, Rgba c, Vec3 rot, Vec3 k, string t)
        {
            S = s; R = r; Z = z; O = o; C = c; Rot = rot; K = k; T = t;
        }
    }

    /// <summary>A built look: its root and the tagged parts (with their rest position / rotation) that animate.</summary>
    public sealed class CcLook
    {
        public Transform Root = null!;
        public readonly Dictionary<string, List<(Transform Part, Vec3 Pos, Vec3 RotDeg)>> Tags = new Dictionary<string, List<(Transform, Vec3, Vec3)>>
        {
            ["wing"] = new List<(Transform, Vec3, Vec3)>(), ["leg"] = new List<(Transform, Vec3, Vec3)>(),
            ["tail"] = new List<(Transform, Vec3, Vec3)>(), ["shell"] = new List<(Transform, Vec3, Vec3)>(),
        };
    }

    /// <summary>
    /// games/critter_court/animals.gd:70-323 (part of card P4-CC-17, client side): the eight animals and Pete the Possum as
    /// primitive looks built around the body centre (feet at y -0.5, facing -Z), the team hat, Pete's prop part list and the
    /// per-frame wiggle (wings flap, legs bob while moving, tails wag). Part lists GENERATED from animals.gd (the spider's
    /// and the beetle's leg loops by hand). The stats table (animals.gd:1-69) is Core's (card CC-07); only each animal's hat
    /// height ("top") is copied here. Cones are cylinders (TODO-L2: a cone mesh); meshes only where something draws.
    /// </summary>
    public static class CcAnimalLooks
    {
        public static readonly string[] Kinds = { "bee", "skunk", "chicken", "goat", "snail", "spider", "pig", "beetle" };
        public const int Pete = 8;
        /// <summary>animals.gd STATS[k]["top"] / PETE_STATS["top"]: where the team hat sits.</summary>
        public static readonly double[] Top = { 0.34, 0.25, 0.5, 0.55, 0.5, 0.25, 0.45, 0.35, 0.3 };

        static readonly Rgba Yel = new Rgba(1.0f, 0.82f, 0.1f), Blk = new Rgba(0.08f, 0.08f, 0.09f), Wht = new Rgba(0.97f, 0.97f, 0.95f),
            Red = new Rgba(0.9f, 0.12f, 0.1f), Org = new Rgba(1.0f, 0.55f, 0.1f), Gry = new Rgba(0.62f, 0.62f, 0.6f), Pink = new Rgba(1.0f, 0.62f, 0.7f),
            Grn = new Rgba(0.45f, 0.75f, 0.3f), Brn = new Rgba(0.55f, 0.33f, 0.15f), Wing = new Rgba(0.85f, 0.95f, 1.0f, 0.45f);

        static readonly List<CcPart>[] Table =
        {
            // bee
            new List<CcPart>
            {
                new CcPart("sphere", 0.3, Vec3.Zero, new Vec3(0f, 0.0f, 0f), Yel, Vec3.Zero, new Vec3(1f, 1f, 1.25f), ""),
                new CcPart("cyl", 0, new Vec3(0.305f, 0.08f, 0f), new Vec3(0f, 0f, 0.02f), Blk, new Vec3(90f, 0f, 0f), new Vec3(1f, 1f, 0.97f), ""),
                new CcPart("cyl", 0, new Vec3(0.27f, 0.08f, 0f), new Vec3(0f, 0f, 0.2f), Blk, new Vec3(90f, 0f, 0f), Vec3.One, ""),
                new CcPart("sphere", 0.17, Vec3.Zero, new Vec3(0f, 0.05f, -0.36f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.06, Vec3.Zero, new Vec3(-0.08f, 0.1f, -0.49f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.06, Vec3.Zero, new Vec3(0.08f, 0.1f, -0.49f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("cone", 0, new Vec3(0.0f, 0.22f, 0.07f), new Vec3(0f, -0.02f, 0.45f), Blk, new Vec3(-90f, 0f, 0f), Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.42f, 0.02f, 0.26f), new Vec3(-0.3f, 0.3f, 0.02f), Wing, Vec3.Zero, Vec3.One, "wing"),
                new CcPart("box", 0, new Vec3(0.42f, 0.02f, 0.26f), new Vec3(0.3f, 0.3f, 0.02f), Wing, Vec3.Zero, Vec3.One, "wing"),
                new CcPart("cyl", 0, new Vec3(0.015f, 0.2f, 0f), new Vec3(-0.07f, 0.26f, -0.42f), Blk, new Vec3(-25f, 0f, 0f), Vec3.One, ""),
                new CcPart("cyl", 0, new Vec3(0.015f, 0.2f, 0f), new Vec3(0.07f, 0.26f, -0.42f), Blk, new Vec3(-25f, 0f, 0f), Vec3.One, ""),
            },
            // skunk
            new List<CcPart>
            {
                new CcPart("box", 0, new Vec3(0.5f, 0.38f, 0.75f), new Vec3(0f, -0.15f, 0f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.14f, 0.04f, 0.76f), new Vec3(0f, 0.05f, 0f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.2, Vec3.Zero, new Vec3(0f, -0.05f, -0.45f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.06f, 0.2f, 0.05f), new Vec3(0f, 0.0f, -0.62f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.045, Vec3.Zero, new Vec3(-0.08f, 0.0f, -0.62f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.045, Vec3.Zero, new Vec3(0.08f, 0.0f, -0.62f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.2, Vec3.Zero, new Vec3(0f, 0.0f, 0.45f), Blk, Vec3.Zero, Vec3.One, "tail"),
                new CcPart("sphere", 0.23, Vec3.Zero, new Vec3(0f, 0.3f, 0.55f), Blk, Vec3.Zero, Vec3.One, "tail"),
                new CcPart("sphere", 0.19, Vec3.Zero, new Vec3(0f, 0.58f, 0.48f), Wht, Vec3.Zero, Vec3.One, "tail"),
                new CcPart("box", 0, new Vec3(0.1f, 0.2f, 0.1f), new Vec3(-0.17f, -0.4f, -0.25f), Blk, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.2f, 0.1f), new Vec3(0.17f, -0.4f, -0.25f), Blk, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.2f, 0.1f), new Vec3(-0.17f, -0.4f, 0.25f), Blk, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.2f, 0.1f), new Vec3(0.17f, -0.4f, 0.25f), Blk, Vec3.Zero, Vec3.One, "leg"),
            },
            // chicken
            new List<CcPart>
            {
                new CcPart("sphere", 0.32, Vec3.Zero, new Vec3(0f, -0.1f, 0.03f), Wht, Vec3.Zero, new Vec3(1f, 1f, 1.15f), ""),
                new CcPart("sphere", 0.19, Vec3.Zero, new Vec3(0f, 0.28f, -0.18f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.05f, 0.12f, 0.18f), new Vec3(0f, 0.49f, -0.18f), Red, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.05f, 0.1f, 0.06f), new Vec3(0f, 0.18f, -0.36f), Red, Vec3.Zero, Vec3.One, ""),
                new CcPart("cone", 0, new Vec3(0.0f, 0.16f, 0.07f), new Vec3(0f, 0.27f, -0.42f), Org, new Vec3(-90f, 0f, 0f), Vec3.One, ""),
                new CcPart("sphere", 0.04, Vec3.Zero, new Vec3(-0.1f, 0.33f, -0.33f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.04, Vec3.Zero, new Vec3(0.1f, 0.33f, -0.33f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.08f, 0.22f, 0.32f), new Vec3(-0.31f, -0.08f, 0.05f), new Rgba(0.9f, 0.9f, 0.88f), Vec3.Zero, Vec3.One, "wing"),
                new CcPart("box", 0, new Vec3(0.08f, 0.22f, 0.32f), new Vec3(0.31f, -0.08f, 0.05f), new Rgba(0.9f, 0.9f, 0.88f), Vec3.Zero, Vec3.One, "wing"),
                new CcPart("box", 0, new Vec3(0.22f, 0.2f, 0.06f), new Vec3(0f, 0.05f, 0.38f), Wht, new Vec3(-30f, 0f, 0f), Vec3.One, "tail"),
                new CcPart("cyl", 0, new Vec3(0.03f, 0.22f, 0f), new Vec3(-0.1f, -0.42f, 0f), Org, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("cyl", 0, new Vec3(0.03f, 0.22f, 0f), new Vec3(0.1f, -0.42f, 0f), Org, Vec3.Zero, Vec3.One, "leg"),
            },
            // goat
            new List<CcPart>
            {
                new CcPart("box", 0, new Vec3(0.48f, 0.42f, 0.85f), new Vec3(0f, -0.02f, 0.05f), Gry, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.3f, 0.32f, 0.38f), new Vec3(0f, 0.25f, -0.5f), new Rgba(0.7f, 0.7f, 0.68f), Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.2f, 0.14f, 0.12f), new Vec3(0f, 0.17f, -0.72f), new Rgba(0.5f, 0.5f, 0.5f), Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.1f, 0.18f, 0.06f), new Vec3(0f, 0.03f, -0.66f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("cyl", 0, new Vec3(0.045f, 0.34f, 0f), new Vec3(-0.1f, 0.48f, -0.42f), new Rgba(0.85f, 0.8f, 0.65f), new Vec3(40f, 0f, -12f), Vec3.One, ""),
                new CcPart("cyl", 0, new Vec3(0.045f, 0.34f, 0f), new Vec3(0.1f, 0.48f, -0.42f), new Rgba(0.85f, 0.8f, 0.65f), new Vec3(40f, 0f, 12f), Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.12f, 0.06f, 0.16f), new Vec3(-0.2f, 0.33f, -0.48f), Gry, new Vec3(0f, 0f, 30f), Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.12f, 0.06f, 0.16f), new Vec3(0.2f, 0.33f, -0.48f), Gry, new Vec3(0f, 0f, -30f), Vec3.One, ""),
                new CcPart("sphere", 0.04, Vec3.Zero, new Vec3(-0.1f, 0.33f, -0.69f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.04, Vec3.Zero, new Vec3(0.1f, 0.33f, -0.69f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.1f, 0.3f, 0.1f), new Vec3(-0.16f, -0.36f, -0.28f), new Rgba(0.45f, 0.45f, 0.45f), Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.3f, 0.1f), new Vec3(0.16f, -0.36f, -0.28f), new Rgba(0.45f, 0.45f, 0.45f), Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.3f, 0.1f), new Vec3(-0.16f, -0.36f, 0.35f), new Rgba(0.45f, 0.45f, 0.45f), Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.3f, 0.1f), new Vec3(0.16f, -0.36f, 0.35f), new Rgba(0.45f, 0.45f, 0.45f), Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.08f, 0.14f, 0.06f), new Vec3(0f, 0.18f, 0.5f), Gry, Vec3.Zero, Vec3.One, "tail"),
            },
            // snail
            new List<CcPart>
            {
                new CcPart("box", 0, new Vec3(0.36f, 0.22f, 1.0f), new Vec3(0f, -0.39f, -0.05f), Grn, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.17, Vec3.Zero, new Vec3(0f, -0.2f, -0.5f), Grn, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.42, Vec3.Zero, new Vec3(0f, 0.08f, 0.15f), new Rgba(0.78f, 0.45f, 0.2f), Vec3.Zero, Vec3.One, "shell"),
                new CcPart("sphere", 0.3, Vec3.Zero, new Vec3(0.17f, 0.12f, 0.15f), new Rgba(0.95f, 0.75f, 0.45f), Vec3.Zero, Vec3.One, "shell"),
                new CcPart("sphere", 0.17, Vec3.Zero, new Vec3(0.33f, 0.14f, 0.15f), new Rgba(0.7f, 0.35f, 0.15f), Vec3.Zero, Vec3.One, "shell"),
                new CcPart("cyl", 0, new Vec3(0.025f, 0.32f, 0f), new Vec3(-0.08f, 0.02f, -0.55f), Grn, new Vec3(-15f, 0f, -10f), Vec3.One, ""),
                new CcPart("cyl", 0, new Vec3(0.025f, 0.32f, 0f), new Vec3(0.08f, 0.02f, -0.55f), Grn, new Vec3(-15f, 0f, 10f), Vec3.One, ""),
                new CcPart("sphere", 0.06, Vec3.Zero, new Vec3(-0.11f, 0.18f, -0.6f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.06, Vec3.Zero, new Vec3(0.11f, 0.18f, -0.6f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.03, Vec3.Zero, new Vec3(-0.11f, 0.18f, -0.65f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.03, Vec3.Zero, new Vec3(0.11f, 0.18f, -0.65f), Blk, Vec3.Zero, Vec3.One, ""),
            },
            // spider
            new List<CcPart>
            {
                new CcPart("sphere", 0.24, Vec3.Zero, new Vec3(0f, -0.12f, -0.18f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.33, Vec3.Zero, new Vec3(0f, -0.02f, 0.25f), new Rgba(0.15f, 0.1f, 0.12f), Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.12f, 0.02f, 0.2f), new Vec3(0f, 0.3f, 0.25f), Red, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.045, Vec3.Zero, new Vec3(-0.07f, -0.02f, -0.39f), Red, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.045, Vec3.Zero, new Vec3(0.07f, -0.02f, -0.39f), Red, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.035, Vec3.Zero, new Vec3(-0.13f, -0.07f, -0.36f), Red, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.035, Vec3.Zero, new Vec3(0.13f, -0.07f, -0.36f), Red, Vec3.Zero, Vec3.One, ""),
            },
            // pig
            new List<CcPart>
            {
                new CcPart("sphere", 0.4, Vec3.Zero, new Vec3(0f, -0.07f, 0.05f), Pink, Vec3.Zero, new Vec3(1f, 0.95f, 1.25f), ""),
                new CcPart("sphere", 0.25, Vec3.Zero, new Vec3(0f, 0.1f, -0.42f), Pink, Vec3.Zero, Vec3.One, ""),
                new CcPart("cyl", 0, new Vec3(0.1f, 0.08f, 0f), new Vec3(0f, 0.06f, -0.66f), new Rgba(0.95f, 0.5f, 0.6f), new Vec3(90f, 0f, 0f), Vec3.One, ""),
                new CcPart("sphere", 0.02, Vec3.Zero, new Vec3(-0.04f, 0.06f, -0.71f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.02, Vec3.Zero, new Vec3(0.04f, 0.06f, -0.71f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.035, Vec3.Zero, new Vec3(-0.1f, 0.2f, -0.62f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.035, Vec3.Zero, new Vec3(0.1f, 0.2f, -0.62f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.12f, 0.14f, 0.04f), new Vec3(-0.15f, 0.35f, -0.42f), new Rgba(0.95f, 0.5f, 0.6f), new Vec3(-20f, 0f, 25f), Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.12f, 0.14f, 0.04f), new Vec3(0.15f, 0.35f, -0.42f), new Rgba(0.95f, 0.5f, 0.6f), new Vec3(-20f, 0f, -25f), Vec3.One, ""),
                new CcPart("sphere", 0.06, Vec3.Zero, new Vec3(0f, 0.05f, 0.55f), new Rgba(0.95f, 0.5f, 0.6f), Vec3.Zero, Vec3.One, "tail"),
                new CcPart("cyl", 0, new Vec3(0.07f, 0.18f, 0f), new Vec3(-0.17f, -0.41f, -0.22f), Pink, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("cyl", 0, new Vec3(0.07f, 0.18f, 0f), new Vec3(0.17f, -0.41f, -0.22f), Pink, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("cyl", 0, new Vec3(0.07f, 0.18f, 0f), new Vec3(-0.17f, -0.41f, 0.3f), Pink, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("cyl", 0, new Vec3(0.07f, 0.18f, 0f), new Vec3(0.17f, -0.41f, 0.3f), Pink, Vec3.Zero, Vec3.One, "leg"),
            },
            // beetle
            new List<CcPart>
            {
                new CcPart("sphere", 0.34, Vec3.Zero, new Vec3(0f, -0.12f, 0.05f), new Rgba(0.1f, 0.22f, 0.16f), Vec3.Zero, new Vec3(1f, 0.7f, 1.35f), ""),
                new CcPart("box", 0, new Vec3(0.02f, 0.05f, 0.85f), new Vec3(0f, 0.12f, 0.08f), new Rgba(0.3f, 0.5f, 0.35f), Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.17, Vec3.Zero, new Vec3(0f, -0.12f, -0.45f), new Rgba(0.08f, 0.12f, 0.1f), Vec3.Zero, Vec3.One, ""),
                new CcPart("cone", 0, new Vec3(0.0f, 0.3f, 0.06f), new Vec3(0f, 0.05f, -0.55f), new Rgba(0.15f, 0.15f, 0.12f), new Vec3(-30f, 0f, 0f), Vec3.One, ""),
                new CcPart("sphere", 0.035, Vec3.Zero, new Vec3(-0.08f, -0.07f, -0.6f), Wht, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.035, Vec3.Zero, new Vec3(0.08f, -0.07f, -0.6f), Wht, Vec3.Zero, Vec3.One, ""),
            },
            // Pete
            new List<CcPart>
            {
                new CcPart("box", 0, new Vec3(0.46f, 0.4f, 0.85f), new Vec3(0f, -0.15f, 0.05f), new Rgba(0.55f, 0.55f, 0.58f), Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.36f, 0.3f, 0.32f), new Vec3(0f, -0.02f, -0.5f), new Rgba(0.85f, 0.85f, 0.85f), Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.07, Vec3.Zero, new Vec3(0f, -0.05f, -0.7f), Pink, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.1f, 0.12f, 0.04f), new Vec3(-0.14f, 0.17f, -0.48f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("box", 0, new Vec3(0.1f, 0.12f, 0.04f), new Vec3(0.14f, 0.17f, -0.48f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.04, Vec3.Zero, new Vec3(-0.09f, 0.04f, -0.67f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("sphere", 0.04, Vec3.Zero, new Vec3(0.09f, 0.04f, -0.67f), Blk, Vec3.Zero, Vec3.One, ""),
                new CcPart("cyl", 0, new Vec3(0.04f, 0.8f, 0f), new Vec3(0f, -0.2f, 0.8f), Pink, new Vec3(80f, 0f, 0f), Vec3.One, "tail"),
                new CcPart("box", 0, new Vec3(0.1f, 0.18f, 0.1f), new Vec3(-0.15f, -0.42f, -0.25f), Blk, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.18f, 0.1f), new Vec3(0.15f, -0.42f, -0.25f), Blk, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.18f, 0.1f), new Vec3(-0.15f, -0.42f, 0.3f), Blk, Vec3.Zero, Vec3.One, "leg"),
                new CcPart("box", 0, new Vec3(0.1f, 0.18f, 0.1f), new Vec3(0.15f, -0.42f, 0.3f), Blk, Vec3.Zero, Vec3.One, "leg"),
            },
        };

        /// <summary>animals.gd:79-210 parts(kind) (any other kind: Pete).</summary>
        public static List<CcPart> Parts(int kind)
        {
            var o = new List<CcPart>(Table[kind >= 0 && kind < 8 ? kind : 8]);
            if (kind == 5)   // the spider's eight legs
                for (int i = 0; i < 4; i++)
                    foreach (float sx in new[] { -1f, 1f })
                        o.Add(new CcPart("box", 0, new Vec3(0.62f, 0.04f, 0.04f), new Vec3(sx * 0.36f, -0.2f, -0.3f + i * 0.16f), Blk,
                            new Vec3(0, (i - 1.5f) * -14.0f * sx, sx * -28.0f), Vec3.One, "leg"));
            if (kind == 7)   // the beetle's six legs
                for (int i = 0; i < 3; i++)
                    foreach (float sx in new[] { -1f, 1f })
                        o.Add(new CcPart("box", 0, new Vec3(0.4f, 0.04f, 0.04f), new Vec3(sx * 0.32f, -0.33f, -0.2f + i * 0.25f), Blk,
                            new Vec3(0, 0, sx * -25.0f), Vec3.One, "leg"));
            return o;
        }

        static Transform Make(Transform parent, CcPart p, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p.O.ToUnity();
            g.transform.localRotation = GdSpace.EulerDegToUnity(p.Rot);
            g.transform.localScale = new Vector3(p.K.X, p.K.Y, p.K.Z);
            if (Looks.Draws)
            {
                var prim = p.S == "sphere" ? PrimitiveType.Sphere : p.S == "box" ? PrimitiveType.Cube : PrimitiveType.Cylinder;
                Vector3 ms = p.S == "sphere" ? Vector3.one * (float)(p.R * 2.0)
                    : p.S == "box" ? new Vector3(p.Z.X, p.Z.Y, p.Z.Z)
                    : new Vector3(p.Z.X + (p.S == "cone" ? p.Z.Z : p.Z.X), p.Z.Y * 0.5f, p.Z.X + (p.S == "cone" ? p.Z.Z : p.Z.X));
                Looks.Part(g.transform, prim, Vector3.zero, ms, p.C);
            }
            return g.transform;
        }

        /// <summary>animals.gd:249-282 build: the look under parent and the team hat (when hat.A > 0).</summary>
        public static CcLook Build(Transform parent, int kind, Rgba hat)
        {
            var root = new GameObject("Critter").transform;
            root.SetParent(parent, false);
            var look = new CcLook { Root = root };
            foreach (var p in Parts(kind))
            {
                var t = Make(root, p, p.T != "" ? p.T : p.S);
                if (p.T != "")
                    look.Tags[p.T].Add((t, p.O, p.Rot));
            }
            if (hat.A > 0f)
            {
                double top = Top[kind >= 0 && kind < 8 ? kind : 8];
                var hp = new Vec3(0, (float)(top + 0.05), kind != 0 ? -0.15f : -0.3f);
                Make(root, new CcPart("sphere", 0.16, Vec3.Zero, hp, hat, Vec3.Zero, new Vec3(1, 0.6f, 1), ""), "hat");
                Make(root, new CcPart("cyl", 0, new Vec3(0.22f, 0.025f, 0), hp + new Vec3(0, -0.03f, 0), hat, Vec3.Zero, Vec3.One, ""), "hat_brim");
            }
            return look;
        }

        /// <summary>animals.gd:287-305 prop_parts: one plain collider first, then the look with no collisions (Pete the
        /// prop; cones become cylinders).</summary>
        public static List<object?> PropParts(int kind)
        {
            static List<object?> L(Vec3 v) => new List<object?> { (double)v.X, (double)v.Y, (double)v.Z };
            static List<object?> C(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
            var o = new List<object?> { new GdDict<string, object?> { ["size"] = L(new Vec3(0.6f, 0.7f, 0.9f)), ["color"] = C(new Rgba(0.55f, 0.55f, 0.58f, 0.0f)), ["offset"] = L(new Vec3(0, -0.15f, 0)) } };
            foreach (var p in Parts(kind))
            {
                var d = new GdDict<string, object?> { ["color"] = C(p.C), ["offset"] = L(p.O), ["rot"] = L(p.Rot), ["nocol"] = true };
                switch (p.S)
                {
                    case "sphere":
                        d["shape"] = "sphere";
                        d["radius"] = p.R;
                        break;
                    case "cyl":
                    case "cone":
                        d["shape"] = "cyl";
                        d["radius"] = p.S == "cone" ? Math.Max(p.Z.X, p.Z.Z) * 0.7 : p.Z.X;
                        d["height"] = (double)p.Z.Y;
                        break;
                    default:
                        d["size"] = L(p.Z);
                        break;
                }
                o.Add(d);
            }
            return o;
        }

        /// <summary>animals.gd:309-323 animate: wings flap, legs bob while moving (speed / 4), tails wag.</summary>
        public static void Animate(CcLook look, double t, double speed)
        {
            double walk = GdMath.Clamp(speed / 4.0, 0.0, 1.0);
            foreach (var (part, pos, rot) in look.Tags["wing"])
            {
                if (part == null) continue;
                double side = pos.X < 0f ? -1.0 : 1.0;
                part.localRotation = GdSpace.EulerDegToUnity(rot + new Vec3(0, 0, (float)GdMath.RadToDeg(side * Math.Sin(t * 38.0) * 0.6)));
            }
            int i = 0;
            foreach (var (part, pos, rot) in look.Tags["leg"])
            {
                if (part != null)
                    part.localPosition = (pos + new Vec3(0, (float)(Math.Abs(Math.Sin(t * 12.0 + i * 1.7)) * 0.06 * walk), 0)).ToUnity();
                i++;
            }
            foreach (var (part, pos, rot) in look.Tags["tail"])
            {
                if (part == null) continue;
                part.localRotation = GdSpace.EulerDegToUnity(rot + new Vec3(0, (float)GdMath.RadToDeg(Math.Sin(t * 6.0) * 0.25), 0));
            }
        }
    }
}
