using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>The yard's loose junk (lobby.gd:170-183): trash cans, two big balls, a stack of boxes, three dummies.</summary>
    public static partial class YardProps
    {
        public static void Junk(IGame g)
        {
            for (int i = 0; i < 3; i++)
                g.Spawn("prop", new Vec3(-4 + i * 0.9f, 0.5f, 12), 0f, Loose(new GdDict<string, object?> { ["name"] = "Trash Can",
                    ["parts"] = new List<object?> { Shape("cyl", 0.35, 0.9, 0.4, 0.45, 0.4) }, ["mass"] = 6.0, ["fragility"] = 0.0, ["model"] = i == 1 ? "yard/trash_can_rust" : "yard/trash_can" }));
            g.Spawn("prop", new Vec3(3, 1, 2), 0f, Loose(new GdDict<string, object?> { ["parts"] = new List<object?> { Shape("sphere", 0.45, 0, 1, 0.3, 0.3) },
                ["mass"] = 1.0, ["bounce"] = 0.8, ["fragility"] = 0.0, ["gear"] = "ball_red" }));
            g.Spawn("prop", new Vec3(-3, 1, 2), 0f, Loose(new GdDict<string, object?> { ["parts"] = new List<object?> { Shape("sphere", 0.45, 0, 0.3, 0.5, 1) },
                ["mass"] = 1.0, ["bounce"] = 0.8, ["fragility"] = 0.0, ["gear"] = "ball_blue" }));
            for (int i = 0; i < 6; i++)
                g.Spawn("prop", new Vec3(16 + (i % 3) * 0.6f, 0.3f + (i / 3) * 0.55f, 4), 0f, Loose(new GdDict<string, object?> {
                    ["size"] = new List<object?> { 0.5, 0.5, 0.5 }, ["color"] = new List<object?> { 0.7, 0.55, 0.35 }, ["mass"] = 5.0, ["fragility"] = 0.0,
                    ["gear"] = "carton" }));
            for (int i = 0; i < 3; i++)
            {
                var body = Shape("cyl", 0.18, 0.5, 0.2, 0.4, 0.9);
                var head = Shape("sphere", 0.16, 0, 1, 0.85, 0.7);
                head["offset"] = new List<object?> { 0.0, 0.35, 0.0 };
                var hat = Shape("cyl", 0.02, 0.35, 0.9, 0.1, 0.1);
                hat["offset"] = new List<object?> { 0.0, 0.6, 0.0 };
                hat["nocol"] = true;
                g.Spawn("prop", new Vec3(-8 + i * 1.5f, 0.4f, 15), 0f, Loose(new GdDict<string, object?> {
                    ["parts"] = new List<object?> { body, head, hat }, ["mass"] = 3.0, ["fragility"] = 0.0, ["gear"] = "dummy" }));
            }
        }

        static SpawnData Loose(GdDict<string, object?> d) => new SpawnData { Values = d };

        static GdDict<string, object?> Shape(string shape, double r, double h, double cr, double cg, double cb)
            => new GdDict<string, object?> { ["shape"] = shape, ["radius"] = r, ["height"] = h, ["color"] = new List<object?> { cr, cg, cb } };
    }
}
