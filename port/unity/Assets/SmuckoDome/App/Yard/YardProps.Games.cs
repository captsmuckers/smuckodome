using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>The games' loose things: basketballs, pins and bowling balls (courts.gd:74-89), beanbags and cans (throws.gd:51-64).
    /// What each looks like: data "model", an art model of that name if one is installed, else what <see cref="YardGamesLook"/> makes; the parts are the bodies.</summary>
    public static partial class YardProps
    {
        static int _cans, _bags;

        static bool Games(string toy, GdDict<string, object?> d, List<object?> parts)
        {
            switch (toy)
            {
                case "basketball":
                    d["name"] = "basketball";
                    d["model"] = "yard/basketball";
                    parts.Add(Part("sphere", 0.19, 0, L(0.95, 0.5, 0.15)));
                    d["mass"] = 0.6; d["bounce"] = 0.72; d["friction"] = 0.8; d["damp"] = 0.05;
                    d["bounce_max"] = true;   // (port-only: Godot's bounce off the rim, see PropBody)
                    break;
                case "pin":
                    d["name"] = "pin";
                    d["model"] = "yard/bowling_pin";
                    d["mass"] = 1.5; d["bounce"] = 0.3; d["friction"] = 0.4; d["adamp"] = 0.3;
                    parts.Add(Part("cyl", 0.11, 0.56, L(0.97, 0.97, 0.95)));
                    parts.Add(Part("cyl", 0.115, 0.05, L(0.85, 0.15, 0.15), L(0, 0.12, 0), true));
                    parts.Add(Part("sphere", 0.11 * 0.8, 0, L(0.97, 0.97, 0.95), L(0, 0.28, 0), true));
                    break;
                case "bowling":
                    d["name"] = "bowling ball";
                    d["model"] = "yard/bowling_ball";
                    parts.Add(Part("sphere", 0.22, 0, L(0.2, 0.25, 0.75)));
                    d["mass"] = 6.0; d["bounce"] = 0.05; d["friction"] = 0.4; d["damp"] = 0.02;
                    break;
                case "beanbag":
                    d["name"] = "beanbag";
                    d["model"] = "yard/sack_" + _bags++ % 2;   // (red, blue: the server deals them out, everybody gets it with the bag)
                    d["size"] = L(0.32, 0.12, 0.32);
                    d["color"] = L(0.9, 0.3, 0.3);
                    d["mass"] = 0.8; d["bounce"] = 0.0; d["friction"] = 1.0; d["damp"] = 0.3; d["adamp"] = 2.0;
                    break;
                case "can":
                    d["name"] = "can";
                    d["model"] = "yard/target_" + _cans++ % YardGamesLook.Targets;
                    parts.Add(Part("cyl", 0.07, 0.22, L(0.8, 0.82, 0.85)));
                    d["mass"] = 0.25; d["bounce"] = 0.2;
                    break;
                default:
                    return false;
            }
            return true;
        }
    }
}
