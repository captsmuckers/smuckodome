using SmuckoDome.Core.Gd;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>THE YARD's games: the basketball court, the bowling lane, cornhole and the tin cans. Here: what's solid, as in Godot; what's
    /// drawn over it is <see cref="YardGamesLook"/>'s.</summary>
    public static partial class YardLayout
    {
        /// <summary>A solid box nobody sees (its look is drawn over it).</summary>
        static GameObject Solid(Transform t, Vec3 size, Vec3 pos)
        {
            var g = World.Box(t, size, pos, Dark);
            YardLot.Off(g);
            return g;
        }

        /// <summary>yard.gd:132-180 _court: the pole, the solid backboard, a rim of ten small solid blocks.</summary>
        static void Court(Transform t)
        {
            var hoop = Y.Hoop;
            float bz = (float)Y.BackboardZ;
            float rim = (float)Y.RimR;
            Solid(t, new Vec3(0.2f, hoop.Y + 0.9f, 0.2f), new Vec3(hoop.X, (hoop.Y + 0.9f) * 0.5f, bz - 0.5f));
            Solid(t, new Vec3(1.8f, 1.1f, 0.08f), new Vec3(hoop.X, hoop.Y + 0.45f, bz));
            for (int i = 0; i < 10; i++)
            {
                double a = System.Math.PI * 2.0 * i / 10.0;
                var p = hoop + new Vec3((float)System.Math.Cos(a), 0, (float)System.Math.Sin(a)) * rim;
                World.Collider(t, new Vec3(0.28f, 0.05f, 0.05f), p, -a * 180.0 / System.Math.PI + 90.0);
            }
            if (!World.Draws)
                return;
            YardGamesLook.Register();   // (every peer builds the yard before the first ball comes)
            YardGamesLook.Hoops(t, Y.Court);
        }

        /// <summary>yard.gd:183-205 _lane: slick wood with bumpers both sides, a backstop, the ball return.</summary>
        static void Lane(Transform t)
        {
            float x = (float)Y.LaneX;
            float z0 = (float)Y.BackstopZ;
            float z1 = (float)Y.FoulZ + 3.5f;
            float ln = (float)(Y.FoulZ + 1.0 - Y.LaneEndZ);
            float lw = (float)Y.LaneW;
            var lane = Solid(t, new Vec3(lw, 0.06f, ln), new Vec3(x, 0.03f, (float)Y.LaneEndZ + ln * 0.5f));
            var col = lane.GetComponent<Collider>();
            if (col != null)
                col.sharedMaterial = new PhysicsMaterial("lane") { dynamicFriction = 0.15f, staticFriction = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
            for (int s = -1; s <= 1; s += 2)
                Solid(t, new Vec3(0.16f, 0.32f, z1 - z0 - 3.0f), new Vec3(x + s * (lw * 0.5f + 0.08f), 0.16f, z0 + (z1 - z0 - 3.0f) * 0.5f));
            Solid(t, new Vec3(lw + 0.4f, 1.2f, 0.25f), new Vec3(x, 0.6f, z0));
            Solid(t, new Vec3(0.7f, 0.4f, 0.7f), Y.BallHome - new Vec3(0, 0.42f, 0));
            if (World.Draws)
                YardGamesLook.Lane(t, x);
        }

        /// <summary>yard.gd:208-230 _throws: the cornhole board (four solid pieces round the hole) and the tin-can plank on its two
        /// stands with a backstop.</summary>
        static void Throws(Transform t)
        {
            var c = Y.HoleBoard;
            var h = Y.Hole;
            float hw = (float)Y.HoleW, bh = (float)Y.BoardH;
            float hx0 = h.X - hw * 0.5f, hx1 = h.X + hw * 0.5f, hz0 = h.Z - hw * 0.5f, hz1 = h.Z + hw * 0.5f;
            float x0 = c.X - Y.BoardSize.X * 0.5f, x1 = c.X + Y.BoardSize.X * 0.5f, z0 = c.Z - Y.BoardSize.Y * 0.5f, z1 = c.Z + Y.BoardSize.Y * 0.5f;
            foreach (var r in new[] { new[] { x0, hx0, z0, z1 }, new[] { hx1, x1, z0, z1 }, new[] { hx0, hx1, z0, hz0 }, new[] { hx0, hx1, hz1, z1 } })
                Solid(t, new Vec3(r[1] - r[0], bh, r[3] - r[2]), new Vec3((r[0] + r[1]) * 0.5f, bh * 0.5f, (r[2] + r[3]) * 0.5f));
            var p = Y.CanPlank;
            Solid(t, new Vec3(3.0f, 0.1f, 0.45f), p + new Vec3(0, -0.05f, 0));
            foreach (float sx in new[] { -1.2f, 1.2f })
                Solid(t, new Vec3(0.15f, p.Y - 0.1f, 0.5f), new Vec3(p.X + sx, (p.Y - 0.1f) * 0.5f, p.Z));
            Solid(t, new Vec3(4.0f, 1.6f, 0.1f), p + new Vec3(0, -0.2f, -1.6f));
            if (!World.Draws)
                return;
            YardGamesLook.CanWall(t, p);
            YardGamesLook.Cornhole(t, c, -23.5f, (float)Y.ThrowLineZ);
        }
    }
}
