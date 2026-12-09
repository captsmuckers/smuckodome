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
        static RacePart B(Vector3 s, Vector3 o, Rgba c, Vector3 rot = default) => throw new NotImplementedException();

        /// <summary>ltw_races.gd:225-226 _c(r, h, o, c, rot := Vector3.ZERO): a cylinder part.</summary>
        static RacePart C(double r, double h, Vector3 o, Rgba c, Vector3 rot = default) => throw new NotImplementedException();

        /// <summary>ltw_races.gd:229-230 _s(r, o, c): a sphere part.</summary>
        static RacePart S(double r, Vector3 o, Rgba c) => throw new NotImplementedException();

        /// <summary>ltw_races.gd:241-329 parts(r, s): race r (1-4), slot s (0-4): the gadget's model. Anything else: one
        /// magenta box (ltw_races.gd:329, Color.MAGENTA = (1, 0, 1)).</summary>
        public static List<RacePart> Parts(int r, int s) => throw new NotImplementedException();

        /// <summary>ltw_races.gd:332-417 branch_parts(r, s, b): what a level-4 branch adds on top. Anything else: an empty list.</summary>
        public static List<RacePart> BranchParts(int r, int s, int b) => throw new NotImplementedException();

        /// <summary>ltw_races.gd:420-431 dt_color(dt): shot / stream colour by damage type.</summary>
        public static Rgba DtColor(string dt) => throw new NotImplementedException();
    }
}
