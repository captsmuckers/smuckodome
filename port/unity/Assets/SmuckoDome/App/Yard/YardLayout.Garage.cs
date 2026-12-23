using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>THE YARD's garage and the kart track in front of it.</summary>
    public static partial class YardLayout
    {
        static readonly Rgba Dirt = new Rgba(0.55f, 0.42f, 0.28f);

        /// <summary>yard.gd:97-129 _garage: walls, a visual roof, bay lines, the dirt track with its tyre island.</summary>
        static void Garage(Transform t)
        {
            var g = Y.Garage;
            float gw = (float)Y.GarageW, gd = (float)Y.GarageD;
            float hw = gw * 0.5f, hd = gd * 0.5f;
            var red = new Rgba(0.8f, 0.3f, 0.25f);
            World.Box(t, new Vec3(gw, 0.04f, gd), g + new Vec3(0, 0.02f, 0), new Rgba(0.6f, 0.6f, 0.6f), default, false);
            World.Box(t, new Vec3(gw + 0.4f, 3.0f, 0.25f), g + new Vec3(0, 1.5f, hd + 0.1f), red);
            for (int s = -1; s <= 1; s += 2)
                World.Box(t, new Vec3(0.25f, 3.0f, gd), g + new Vec3(s * (hw + 0.1f), 1.5f, 0), red);
            World.Box(t, new Vec3(gw + 0.8f, 0.2f, gd + 0.6f), g + new Vec3(0, 3.1f, 0.2f), new Rgba(0.35f, 0.35f, 0.38f), default, false);
            World.Board(t, "GARAGE", g + new Vec3(0, 3.2f, -hd - 0.1f), 0.0, 48);
            if (World.Draws)
                for (int i = 0; i < Y.BayX.Length - 1; i++)
                    World.Box(t, new Vec3(0.08f, 0.01f, gd - 0.6f), new Vec3((float)((Y.BayX[i] + Y.BayX[i + 1]) * 0.5), 0.045f, g.Z), new Rgba(0.95f, 0.85f, 0.3f), default, false);
            var tr = Y.Track;
            var isl = Y.Island;
            World.Box(t, new Vec3(Y.TrackSize.X, 0.03f, Y.TrackSize.Y), tr + new Vec3(0, 0.015f, 0), Dirt, default, false);
            World.Box(t, new Vec3(isl.X, 0.04f, isl.Z), tr + new Vec3(0, 0.03f, 0), new Rgba(0.36f, 0.62f, 0.28f), default, false);
            World.Collider(t, new Vec3(isl.X, isl.Y, isl.Z), tr + new Vec3(0, isl.Y * 0.5f, 0));
            if (World.Draws)
                for (int ix = -4; ix <= 4; ix++)
                    for (int side = -1; side <= 1; side += 2)
                        World.Cyl(t, 0.35, 0.7, tr + new Vec3(ix * 1.0f, 0.35f, side * (isl.Z * 0.5f - 0.3f)), new Rgba(0.1f, 0.1f, 0.1f), default, false);
            World.Paint(t, "KART TRACK", tr + new Vec3(0, 0.04f, -8.0f), 90, new Rgba(0.95f, 0.92f, 0.8f));
        }
    }
}
