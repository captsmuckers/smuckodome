using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>The rack's toys (toys.gd:69-103).</summary>
    public static partial class YardProps
    {
        static readonly List<object?>[] BalloonCols = { L(1, 0.35, 0.45), L(1, 0.85, 0.25), L(0.45, 0.75, 1), L(0.7, 0.45, 1) };
        static int _balloonN;

        static bool RackToy(string toy, GdDict<string, object?> d, List<object?> parts)
        {
            switch (toy)
            {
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
                    return false;
            }
            return true;
        }
    }
}
