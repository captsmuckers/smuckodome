using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// THE YARD's static scenery, built on every peer (scripts/modes/lobby.gd:75-165 build_static and
    /// scripts/lobby/yard.gd:68-230): the lawn and the street ground, the fence with its invisible walls, the house and
    /// the neighbours, five trees with solid trunks, the mirror corner, the Hall of Fame board, the grill and the kiddie
    /// pool, the toy rack and trampoline, the garage with the kart track, the basketball half-court, the bowling lane and
    /// the throw games. Positions are the Core layout (<see cref="Y"/>). No casino geometry (the casino is an on-demand
    /// sub-level, PHASE4 6.2).
    /// Owner rules applied: no floor pads (the wardrobe pad is gone: the mirror corner gets a MIRROR button, P4-YARD-17)
    /// and no floating how-to lines (the rack / balloon / garage / hoop hints are not built); signs and boards stay.
    /// </summary>
    public static class YardLayout
    {
        static readonly Rgba Sign = new Rgba(0.95f, 0.91f, 0.8f);
        static readonly Rgba Wood = new Rgba(0.55f, 0.38f, 0.22f);
        static readonly Rgba Dark = new Rgba(0.32f, 0.2f, 0.12f);
        static readonly Rgba Dirt = new Rgba(0.55f, 0.42f, 0.28f);
        static readonly Rgba Asphalt = new Rgba(0.26f, 0.3f, 0.36f);
        static readonly Rgba LaneWood = new Rgba(0.82f, 0.62f, 0.36f);
        static readonly Rgba White = new Rgba(0.95f, 0.95f, 0.92f);

        /// <summary>lobby.gd:186 WARDROBE: the mirror corner.</summary>
        public static readonly Vec3 Wardrobe = new Vec3(-5.5f, 0, 3.5f);
        /// <summary>lobby.gd:131-135 the five yard trees (trunks are solid on every peer: lab hitbox_trees_lobby).</summary>
        public static readonly Vec3[] Trees = { new Vec3(-13, 0, -18.5f), new Vec3(13, 0, -18.5f), new Vec3(15, 0, 25.5f), new Vec3(19.5f, 0, 12.5f), new Vec3(-1.5f, 0, 25.5f) };
        /// <summary>The trunk collider: Godot's model_hull.trunk of suburban/tree-large fit 7.5 m (lab: trunk_r 0.21-0.31,
        /// mesh 0.33 at knee / 0.30 at chest height), from 0.3 m up to the crown.</summary>
        public const float TrunkR = 0.28f;
        public const float TrunkY0 = 0.3f;
        public const float TrunkY1 = 3.2f;

        /// <summary>lobby.gd:75-165 build_static (scenery part) + yard.gd build. m = the mode (for WallIn).</summary>
        public static void Build(ModeBase m)
        {
            var t = m.transform;
            var c = Y.Center;
            var sz = Y.Size;
            World.Box(t, new Vec3(sz.X, 1, sz.Z), c + new Vec3(0, -0.5f, 0), ModeBase.Grass);
            // Street-level ground beyond the fence, so the neighbours' houses stand on something
            World.Box(t, new Vec3(150, 0.2f, 150), c + new Vec3(0, -0.12f, 0), ModeBase.Grass.Darkened(0.12), default, false);
            // Picket fence with invisible walls (the old white walls stand in for the fence models)
            for (int s = -1; s <= 1; s += 2)
            {
                World.Collider(t, new Vec3(sz.X, 1.2f, 0.3f), c + new Vec3(0, 0.6f, sz.Z * 0.5f * s));
                World.Collider(t, new Vec3(0.3f, 1.2f, sz.Z), c + new Vec3(sz.X * 0.5f * s, 0.6f, 0));
                if (World.Draws)
                {
                    World.Box(t, new Vec3(sz.X, 1.0f, 0.2f), c + new Vec3(0, 0.5f, sz.Z * 0.5f * s), new Rgba(0.95f, 0.95f, 0.9f), default, false);
                    World.Box(t, new Vec3(0.2f, 1.0f, sz.Z), c + new Vec3(sz.X * 0.5f * s, 0.5f, 0), new Rgba(0.95f, 0.95f, 0.9f), default, false);
                }
            }
            // The house behind the yard (the old facade until the model library: TODO-L2) with the name lettered on it
            World.Box(t, new Vec3(16, 6, 1), new Vec3(0, 3, -18.5f), ModeBase.Wall);
            World.Box(t, new Vec3(17, 0.6f, 3), new Vec3(0, 6.3f, -18), new Rgba(0.55f, 0.2f, 0.2f));
            World.Box(t, new Vec3(1.6f, 2.6f, 0.2f), new Vec3(0, 1.3f, -17.9f), ModeBase.DarkWood);
            // (lobby.gd:94-96 letters the model house's front at z -20.55, one-sided; on the old facade that is behind its
            // wall, so the letters go on the facade's front, above the door)
            World.LabelText(t, "SMUCKODOME", new Vec3(0, 4.55f, -17.94f), 150, new Rgba(1, 0.95f, 0.6f), false, doubleSided: false);
            World.LabelText(t, "Smuck Happens.", new Vec3(0, 3.35f, -17.94f), 64, new Rgba(1, 0.75f, 0.45f), false, doubleSided: false);
            // Trees: solid trunks on every peer (the dedicated server too)
            foreach (var p in Trees)
                Trunk(t, p);
            // (the mirror corner, lobby.gd:134-140, is App/Yard/Mirror: the booth and its MIRROR buttons, P4-YARD-17)
            // Hall of Fame board (text from the server's party ledger: P4-YARD-16)
            World.Box(t, new Vec3(6.5f, 6.0f, 0.3f), new Vec3(-13.5f, 3.0f, -15.0f), ModeBase.DarkWood);
            var hof = World.Label(t, "HALL OF FAME", new Vec3(-13.5f, 3.2f, -14.8f), 30, new Rgba(1, 0.95f, 0.75f), false);
            if (hof != null)
                hof.name = "Board";   // (game.gd _c_board sets its text, fitted to the 6.5 x 6 m board: LobbyMode.SetHallBoard)
            // Grill and the sad kiddie pool (the pool washes paint off)
            World.Cyl(t, 0.5, 0.9, new Vec3(-12, 0.45f, 6), ModeBase.Black);
            World.Cyl(t, 1.8, 0.35, new Vec3(-11, 0.17f, -1), new Rgba(0.3f, 0.7f, 1.0f));
            Rack(t);
            Garage(t);
            Court(t);
            Lane(t);
            Throws(t);
            // Signpost at the spawn: which way to everything
            World.Board(t, "TOY RACK  >\nHOOPS + BOWLING  >\n<  GARAGE + KARTS\n<  CORNHOLE + CANS", new Vec3(2.6f, 0, 1.2f), 0.0, 26);
            // lobby.gd:156-165 _hard_walls: a 45 m player-only wall along the fence line (balloons top out at 8 m)
            m.WallIn(new Vec3(Y.X0, -2.0f, Y.Z0), new Vec3(Y.X1, 0, Y.Z1));
        }

        /// <summary>A tree: the trunk collider (Godot static layer 1, named "tree"), and a stand-in crown when drawing.</summary>
        static void Trunk(Transform t, Vec3 p)
        {
            var g = new GameObject("tree");
            g.transform.SetParent(t, false);
            g.transform.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(p + new Vec3(0, (TrunkY0 + TrunkY1) * 0.5f, 0));
            var cap = g.AddComponent<CapsuleCollider>();
            cap.radius = TrunkR;
            cap.height = TrunkY1 - TrunkY0 + TrunkR * 2f;
            if (World.Draws)
            {
                World.Cyl(t, TrunkR, 3.4, p + new Vec3(0, 1.7f, 0), new Rgba(0.4f, 0.28f, 0.18f), default, false);
                World.Box(t, new Vec3(4.5f, 4.0f, 4.5f), p + new Vec3(0, 5.2f, 0), new Rgba(0.25f, 0.5f, 0.22f), default, false);
            }
        }

        /// <summary>yard.gd:79-94 _rack: the workbench, pegboard, balloon post and trampoline.</summary>
        static void Rack(Transform t)
        {
            var r = Y.Rack;
            float bh = (float)Y.BenchH;
            World.Box(t, new Vec3(7.2f, 0.1f, 1.1f), r + new Vec3(0, bh, 0), Wood);
            foreach (float lx in new[] { -3.4f, 3.4f })
                foreach (float lz in new[] { -0.45f, 0.45f })
                    World.Box(t, new Vec3(0.12f, bh, 0.12f), r + new Vec3(lx, bh * 0.5f, lz), Dark, default, false);
            World.Box(t, new Vec3(7.2f, 1.7f, 0.08f), r + new Vec3(0, bh + 1.0f, -0.62f), new Rgba(0.78f, 0.62f, 0.42f));
            World.Board(t, "TOY RACK", r + new Vec3(0, bh + 1.95f, -0.6f), 0.0, 40);
            World.Cyl(t, 0.07, 1.5, Y.BalloonPost + new Vec3(0, 0.75f, 0), new Rgba(0.9f, 0.9f, 0.9f));
            var tp = Y.Tramp;
            float top = (float)Y.TrampTop;
            World.Cyl(t, Y.TrampR, top, tp + new Vec3(0, top * 0.5f, 0), new Rgba(0.2f, 0.45f, 0.85f));
            World.Cyl(t, Y.TrampR - 0.15, 0.04, tp + new Vec3(0, top + 0.01f, 0), new Rgba(0.1f, 0.1f, 0.12f), default, false);
        }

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
