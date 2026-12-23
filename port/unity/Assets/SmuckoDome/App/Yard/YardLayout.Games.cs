using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>THE YARD's games: the basketball court, the bowling lane, cornhole and the tin cans.</summary>
    public static partial class YardLayout
    {
        static readonly Rgba Asphalt = new Rgba(0.26f, 0.3f, 0.36f);
        static readonly Rgba LaneWood = new Rgba(0.82f, 0.62f, 0.36f);
        static readonly Rgba White = new Rgba(0.95f, 0.95f, 0.92f);

        /// <summary>yard.gd:132-180 _court: the court, lines, pole, solid backboard, a rim of ten small solid blocks.</summary>
        static void Court(Transform t)
        {
            var c = Y.Court;
            var hoop = Y.Hoop;
            float bz = (float)Y.BackboardZ;
            float rim = (float)Y.RimR;
            World.Box(t, new Vec3(Y.CourtSize.X, 0.04f, Y.CourtSize.Y), c + new Vec3(0, 0.02f, 0), Asphalt, default, false);
            if (World.Draws)
            {
                float kz0 = bz + 0.4f, kz1 = kz0 + 5.0f;
                for (int sx = -1; sx <= 1; sx += 2)
                    World.Box(t, new Vec3(0.08f, 0.01f, kz1 - kz0), new Vec3(hoop.X + sx * 1.8f, 0.045f, (kz0 + kz1) * 0.5f), White, default, false);
                World.Box(t, new Vec3(3.6f, 0.01f, 0.08f), new Vec3(hoop.X, 0.045f, kz1), White, default, false);
                World.Box(t, new Vec3(Y.CourtSize.X, 0.01f, 0.08f), new Vec3(c.X, 0.045f, c.Z + Y.CourtSize.Y * 0.5f - 0.1f), White, default, false);
            }
            var pole = new Rgba(0.3f, 0.3f, 0.33f);
            World.Box(t, new Vec3(0.2f, hoop.Y + 0.9f, 0.2f), new Vec3(hoop.X, (hoop.Y + 0.9f) * 0.5f, bz - 0.5f), pole);
            World.Box(t, new Vec3(0.2f, 0.15f, 0.5f), new Vec3(hoop.X, hoop.Y + 0.6f, bz - 0.25f), pole, default, false);
            World.Box(t, new Vec3(1.8f, 1.1f, 0.08f), new Vec3(hoop.X, hoop.Y + 0.45f, bz), new Rgba(0.97f, 0.97f, 0.97f));
            World.Box(t, new Vec3(0.6f, 0.45f, 0.02f), new Vec3(hoop.X, hoop.Y + 0.3f, bz + 0.05f), new Rgba(0.9f, 0.3f, 0.2f), default, false);
            for (int i = 0; i < 10; i++)
            {
                double a = System.Math.PI * 2.0 * i / 10.0;
                var p = hoop + new Vec3((float)System.Math.Cos(a), 0, (float)System.Math.Sin(a)) * rim;
                World.Collider(t, new Vec3(0.28f, 0.05f, 0.05f), p, -a * 180.0 / System.Math.PI + 90.0);
            }
            World.Box(t, new Vec3(0.1f, 0.05f, 0.5f), new Vec3(hoop.X, hoop.Y, (bz + hoop.Z - rim) * 0.5f), new Rgba(0.95f, 0.45f, 0.1f), default, false);
            if (World.Draws)
            {
                World.Cyl(t, rim, 0.04, hoop, new Rgba(0.95f, 0.45f, 0.1f), default, false);   // (the rim: a flat ring until 3D look work)
                World.Cyl(t, rim * 0.8, 0.45, hoop + new Vec3(0, -0.24f, 0), new Rgba(0.95f, 0.95f, 0.95f), default, false);
            }
            World.Board(t, "HOOPS", new Vec3(c.X - Y.CourtSize.X * 0.5f + 0.6f, 0, c.Z + 4.5f), -50.0, 40);
            // courts.gd:43-46: the chalkboard by the hoop (BEST STREAK; LobbyMode.SetCourtBoards writes both faces)
            var hb = World.Board(t, "BEST STREAK\n00 by SOMEBODY", new Vec3(Y.Court.X + 4.6f, 0, (float)Y.BackboardZ + 0.6f), -20.0, 30);
            if (hb != null)
                hb.name = "HoopBoard";
        }

        /// <summary>yard.gd:183-205 _lane: slick wood with bumpers both sides, a backstop, the pit, the ball return.</summary>
        static void Lane(Transform t)
        {
            float x = (float)Y.LaneX;
            float z0 = (float)Y.BackstopZ;
            float z1 = (float)Y.FoulZ + 3.5f;
            float ln = (float)(Y.FoulZ + 1.0 - Y.LaneEndZ);
            float lw = (float)Y.LaneW;
            var lane = World.Box(t, new Vec3(lw, 0.06f, ln), new Vec3(x, 0.03f, (float)Y.LaneEndZ + ln * 0.5f), LaneWood);
            var col = lane.GetComponent<Collider>();
            if (col != null)
                col.sharedMaterial = new PhysicsMaterial("lane") { dynamicFriction = 0.15f, staticFriction = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
            for (int s = -1; s <= 1; s += 2)
                World.Box(t, new Vec3(0.16f, 0.32f, z1 - z0 - 3.0f), new Vec3(x + s * (lw * 0.5f + 0.08f), 0.16f, z0 + (z1 - z0 - 3.0f) * 0.5f), new Rgba(0.25f, 0.4f, 0.85f));
            World.Box(t, new Vec3(lw + 0.4f, 1.2f, 0.25f), new Vec3(x, 0.6f, z0), Dark);
            World.Box(t, new Vec3(lw, 0.02f, (float)Y.LaneEndZ - z0), new Vec3(x, 0.01f, (z0 + (float)Y.LaneEndZ) * 0.5f), new Rgba(0.15f, 0.15f, 0.15f), default, false);
            if (World.Draws)
            {
                World.Box(t, new Vec3(lw, 0.01f, 0.08f), new Vec3(x, 0.07f, (float)Y.FoulZ), new Rgba(0.9f, 0.2f, 0.2f), default, false);
                for (int i = 0; i < 3; i++)
                    World.Box(t, new Vec3(0.12f, 0.01f, 0.4f), new Vec3(x - 0.5f + i * 0.5f, 0.065f, (float)Y.FoulZ - 3.0f), new Rgba(0.4f, 0.25f, 0.12f), default, false);
            }
            World.Box(t, new Vec3(0.7f, 0.4f, 0.7f), Y.BallHome - new Vec3(0, 0.42f, 0), new Rgba(0.3f, 0.3f, 0.33f));
            World.Board(t, "BOWLING", new Vec3(x - 2.2f, 0, (float)Y.FoulZ + 1.5f), -90.0, 40);
            // courts.gd:47-48: the chalkboard by the lane (LAST ROLL)
            var lb = World.Board(t, "LAST ROLL\nSOMEBODY: STRIKE", new Vec3((float)Y.LaneX - 2.4f, 0, (float)Y.FoulZ - 2.0f), -90.0, 30);
            if (lb != null)
                lb.name = "LaneBoard";
        }

        /// <summary>yard.gd:208-230 _throws: the lawn patch, the throw line, the cornhole board (four solid pieces round
        /// the hole) and the tin-can plank on two sawhorses with a backstop.</summary>
        static void Throws(Transform t)
        {
            World.Box(t, new Vec3(15.0f, 0.03f, 15.5f), new Vec3(-24.0f, 0.015f, -11.75f), new Rgba(0.42f, 0.66f, 0.32f), default, false);
            World.Box(t, new Vec3(12.0f, 0.01f, 0.1f), new Vec3(-23.5f, 0.035f, (float)Y.ThrowLineZ), new Rgba(0.95f, 0.95f, 0.9f), default, false);
            World.Paint(t, "THROW LINE", new Vec3(-23.5f, 0.03f, (float)Y.ThrowLineZ + 0.6f), 40, new Rgba(1, 1, 0.9f));
            var c = Y.HoleBoard;
            var h = Y.Hole;
            float hw = (float)Y.HoleW, bh = (float)Y.BoardH;
            float hx0 = h.X - hw * 0.5f, hx1 = h.X + hw * 0.5f, hz0 = h.Z - hw * 0.5f, hz1 = h.Z + hw * 0.5f;
            float x0 = c.X - Y.BoardSize.X * 0.5f, x1 = c.X + Y.BoardSize.X * 0.5f, z0 = c.Z - Y.BoardSize.Y * 0.5f, z1 = c.Z + Y.BoardSize.Y * 0.5f;
            var col = new Rgba(0.85f, 0.7f, 0.45f);
            foreach (var r in new[] { new[] { x0, hx0, z0, z1 }, new[] { hx1, x1, z0, z1 }, new[] { hx0, hx1, z0, hz0 }, new[] { hx0, hx1, hz1, z1 } })
                World.Box(t, new Vec3(r[1] - r[0], bh, r[3] - r[2]), new Vec3((r[0] + r[1]) * 0.5f, bh * 0.5f, (r[2] + r[3]) * 0.5f), col);
            World.Box(t, new Vec3(hw, 0.02f, hw), new Vec3(h.X, 0.01f, h.Z), new Rgba(0.08f, 0.08f, 0.08f), default, false);
            World.Box(t, new Vec3(Y.BoardSize.X, 0.01f, 0.12f), new Vec3(c.X, bh + 0.005f, z1 - 0.3f), new Rgba(0.85f, 0.2f, 0.2f), default, false);
            World.Board(t, "CORNHOLE", c + new Vec3(-1.6f, 0, 0.6f), 30.0, 34);
            var p = Y.CanPlank;
            World.Box(t, new Vec3(3.0f, 0.1f, 0.45f), p + new Vec3(0, -0.05f, 0), new Rgba(0.6f, 0.45f, 0.3f));
            foreach (float sx in new[] { -1.2f, 1.2f })
                World.Box(t, new Vec3(0.15f, p.Y - 0.1f, 0.5f), new Vec3(p.X + sx, (p.Y - 0.1f) * 0.5f, p.Z), Dark);
            World.Box(t, new Vec3(4.0f, 1.6f, 0.1f), p + new Vec3(0, -0.2f, -1.6f), new Rgba(0.9f, 0.9f, 0.85f));
            World.Board(t, "TIN CANS", p + new Vec3(2.4f, -1.0f, 0.6f), -30.0, 34);
        }
    }
}
