using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// Spawn data for the yard's toys, by the toy name the Core rules spawn (courts.gd:74-89 _ball_data / _spawn_pin /
    /// _spawn_bowl_ball, throws.gd:51-64 beanbags / _spawn_can, toys.gd:69-103 the garage and rack). Vectors and
    /// colours as lists, the shape PropBody.Setup reads; a top-level "shape" (sphere / cyl) becomes a single part.
    /// Models stay names only until the model library (TODO-L2).
    /// </summary>
    public static class YardProps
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

        static readonly List<object?>[] BalloonCols = { L(1, 0.35, 0.45), L(1, 0.85, 0.25), L(0.45, 0.75, 1), L(0.7, 0.45, 1) };
        static int _balloonN;

        /// <summary>kind "prop" / "vehicle"; toy the rules' name (a vehicle's preset kind).</summary>
        public static GdDict<string, object?> Data(string kind, string toy)
        {
            if (kind == "vehicle")
                return new GdDict<string, object?> { ["kind"] = toy };
            var d = new GdDict<string, object?> { ["toy"] = toy, ["fragility"] = 0.0 };
            var parts = new List<object?>();
            switch (toy)
            {
                case "basketball":
                    d["name"] = "basketball";
                    parts.Add(Part("sphere", 0.19, 0, L(0.95, 0.5, 0.15)));
                    d["mass"] = 0.6; d["bounce"] = 0.72; d["friction"] = 0.8; d["damp"] = 0.05;
                    d["bounce_max"] = true;   // (port-only: Godot's bounce off the rim, see PropBody)
                    break;
                case "pin":
                    d["name"] = "pin";
                    d["mass"] = 1.5; d["bounce"] = 0.3; d["friction"] = 0.4; d["adamp"] = 0.3;
                    parts.Add(Part("cyl", 0.11, 0.56, L(0.97, 0.97, 0.95)));
                    parts.Add(Part("cyl", 0.115, 0.05, L(0.85, 0.15, 0.15), L(0, 0.12, 0), true));
                    parts.Add(Part("sphere", 0.11 * 0.8, 0, L(0.97, 0.97, 0.95), L(0, 0.28, 0), true));
                    break;
                case "bowling":
                    d["name"] = "bowling ball";
                    parts.Add(Part("sphere", 0.22, 0, L(0.2, 0.25, 0.75)));
                    d["mass"] = 6.0; d["bounce"] = 0.05; d["friction"] = 0.4; d["damp"] = 0.02;
                    break;
                case "beanbag":
                    d["name"] = "beanbag";
                    d["size"] = L(0.32, 0.12, 0.32);
                    d["color"] = L(0.9, 0.3, 0.3);
                    d["mass"] = 0.8; d["bounce"] = 0.0; d["friction"] = 1.0; d["damp"] = 0.3; d["adamp"] = 2.0;
                    break;
                case "can":
                    d["name"] = "can";
                    parts.Add(Part("cyl", 0.07, 0.22, L(0.8, 0.82, 0.85)));
                    d["mass"] = 0.25; d["bounce"] = 0.2;
                    break;
                case "paintgun":
                    d["name"] = "paint marker"; d["tool"] = "paintgun"; d["mass"] = 1.5;
                    parts.Add(BoxPart(L(0.14, 0.2, 0.55), L(1, 0.4, 0.75)));
                    break;
                case "rpg":
                    d["name"] = "foam rocket launcher"; d["tool"] = "rpg"; d["mass"] = 2.5;
                    parts.Add(BoxPart(L(0.22, 0.22, 0.95), L(0.35, 0.6, 0.3)));
                    break;
                case "blower":
                    d["name"] = "leaf blower"; d["tool"] = "blower"; d["mass"] = 3.0;
                    parts.Add(BoxPart(L(0.3, 0.3, 0.4), L(0.95, 0.5, 0.1)));
                    break;
                case "frisbee":
                    d["name"] = "frisbee"; d["mass"] = 0.3; d["gravity"] = 0.45; d["damp"] = 0.15; d["bounce"] = 0.3;
                    parts.Add(Part("cyl", 0.28, 0.05, L(1, 0.3, 0.3)));
                    break;
                case "balloon":
                    d["name"] = "balloon"; d["mass"] = 0.15; d["gravity"] = 0.0; d["damp"] = 2.5; d["adamp"] = 3.0;
                    parts.Add(Part("sphere", 0.36, 0, BalloonCols[_balloonN++ % 4]));
                    parts.Add(Part("cyl", 0.012, 1.3, L(0.95, 0.95, 0.95), L(0, -1.0, 0), true));
                    break;
                default:
                    d["size"] = 0.4;
                    break;
            }
            if (parts.Count > 0)
                d["parts"] = parts;
            return d;
        }
    }
}
