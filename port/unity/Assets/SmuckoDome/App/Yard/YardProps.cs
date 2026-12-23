using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// Spawn data for the yard's toys, by the toy name the Core rules spawn (courts.gd:74-89 _ball_data / _spawn_pin /
    /// _spawn_bowl_ball, throws.gd:51-64 beanbags / _spawn_can, toys.gd:69-103 the garage and rack). Vectors and
    /// colours as lists, the shape PropBody.Setup reads; a top-level "shape" (sphere / cyl) becomes a single part.
    /// A model (PropBody / VehicleBody read "model"; Assets/ThirdParty/README.md) goes in here. By kind, a file each: Vehicles, Toys, Games, Junk.
    /// </summary>
    public static partial class YardProps
    {
        static List<object?> L(params double[] v)
        {
            var o = new List<object?>();
            foreach (var x in v)
                o.Add(x);
            return o;
        }

        static GdDict<string, object?> Part(string shape, double r, double h, List<object?> color, List<object?>? offset = null, bool nocol = false)
        {
            var p = new GdDict<string, object?> { ["shape"] = shape, ["radius"] = r, ["height"] = h, ["color"] = color };
            if (offset != null)
                p["offset"] = offset;
            if (nocol)
                p["nocol"] = true;
            return p;
        }

        static GdDict<string, object?> BoxPart(List<object?> size, List<object?> color, List<object?>? offset = null, bool nocol = false)
        {
            var p = new GdDict<string, object?> { ["size"] = size, ["color"] = color };
            if (offset != null)
                p["offset"] = offset;
            if (nocol)
                p["nocol"] = true;
            return p;
        }

        /// <summary>kind "prop" / "vehicle"; toy the rules' name (a vehicle's preset kind).</summary>
        public static GdDict<string, object?> Data(string kind, string toy)
        {
            if (kind == "vehicle")
                return Vehicle(toy);
            var d = new GdDict<string, object?> { ["toy"] = toy, ["fragility"] = 0.0 };
            var parts = new List<object?>();
            if (!Games(toy, d, parts) && !RackToy(toy, d, parts))
                d["size"] = 0.4;
            if (parts.Count > 0)
                d["parts"] = parts;
            return d;
        }
    }
}
