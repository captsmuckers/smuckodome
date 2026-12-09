using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// scripts/procgen/reach.gd: reachability for climbing levels (the parkour moves of player.gd). Part 1 of 2
    /// (card L1-18a, reach.gd:1-260): constants, the limit sets safe / route / best / designed, theory, and the small
    /// helpers. Part 2 (Reach.Graph.cs, card L1-18b): build, search, hard_count, route times, fastest.
    /// Reads Feel.PlayerConsts (player.gd PK_*), Feel.Profiles.Move["platformer"] and Feel.ClimbTable (climb.gd T).
    /// </summary>
    public static partial class Reach
    {
        /// <summary>reach.gd:24 FEET_TO_CENTRE: a standing body's centre over its feet.</summary>
        public const double FeetToCentre = 0.85;
        /// <summary>reach.gd:25 PROFILE: the movement profile climbing levels use.</summary>
        public const string Profile = "platformer";
        /// <summary>reach.gd:26 HARD: the moves that need skill.</summary>
        public static readonly string[] Hard = { "long", "band", "lunge" };
        /// <summary>reach.gd:48 MARGIN: best() = measured + 5%.</summary>
        public const double Margin = 1.05;

        /// <summary>reach.gd:31-47 MEASURED (lab lava_pk_reach, 2026-12-08). Tables are rise (m) -&gt; gap (m), in the
        /// GDScript order.</summary>
        public static class Measured
        {
            public static readonly GdDict<double, double> WalkFeet = new GdDict<double, double> { [-2.0] = 6.45, [-1.0] = 5.96, [0.0] = 5.31 };
            public static readonly GdDict<double, double> SprintFeet = new GdDict<double, double> { [-2.0] = 9.23, [-1.0] = 8.54, [0.0] = 7.69 };
            public static readonly GdDict<double, double> WalkAny = new GdDict<double, double>
            {
                [-2.0] = 6.65, [-1.0] = 6.15, [0.0] = 6.7, [0.5] = 6.72, [1.0] = 6.72, [1.5] = 6.39, [2.0] = 6.02, [2.5] = 5.59, [3.0] = 4.89,
            };
            public static readonly GdDict<double, double> SprintAny = new GdDict<double, double>
            {
                [-2.0] = 9.23, [-1.0] = 8.54, [0.0] = 8.88, [0.5] = 8.88, [1.0] = 8.88, [1.5] = 8.59, [2.0] = 8.03, [2.5] = 7.47, [3.0] = 6.62,
            };
            /// <summary>the highest top caught (3.5 never); theory: 0.85 + 1.61 + 0.95 = 3.41</summary>
            public const double RiseMax = 3.0;
            /// <summary>walking off a 1.2 m perch from its middle</summary>
            public const double StandFeet = 5.26;
            /// <summary>"run_0.3": sprinting from a standstill 0.3 m behind the edge</summary>
            public const double Run03 = 5.13;
            /// <summary>"run_1.0": ... 1 m behind it (the crisp controller is at full sprint in 0.2 s)</summary>
            public const double Run10 = 7.67;
            /// <summary>the furthest rope (edge to its axis) caught with a jump (the rope down to 0.3 m)</summary>
            public const double RopeWalk = 7.14;
            /// <summary>(the full run capped it at 9 m; the gate found 9.96)</summary>
            public const double RopeSprint = 9.96;
            /// <summary>a lunge up from the top of a climb catches the next one this far over its top</summary>
            public const double LungeRope = 1.94;
            public const double LungeWall = 1.81;
            /// <summary>a leap along a climbing wall catches the next panel across this gap</summary>
            public const double SideLeap = 4.1;
            /// <summary>at the top of a rope: the highest ledge beside it you get onto (lunge + catch)</summary>
            public const double TopUp = 2.24;
            /// <summary>leaping off a rope's top: the furthest block, by its rise</summary>
            public static readonly GdDict<double, double> TopOut = new GdDict<double, double> { [-1.0] = 4.22, [0.0] = 5.19, [1.0] = 4.1 };
        }

        /// <summary>reach.gd:51-52 gravity(): ProjectSettings physics/3d/default_gravity (project.godot does not set it: 9.8).</summary>
        public static double Gravity() => 9.8;

        /// <summary>reach.gd:57-64 _arc(v0): up and back down to the same height, launched at v0 up: {rise, air time}.</summary>
        public static double[] Arc(double v0)
        {
            double g = Gravity();
            double up = g * PlayerConsts.PkGUp;
            double a = Math.Min(PlayerConsts.PkApexV, v0);
            double rise = (v0 * v0 - a * a) / (2.0 * up) + a * a / (2.0 * g * PlayerConsts.PkGApex);
            double tUp = (v0 - a) / up + a / (g * PlayerConsts.PkGApex);
            double tDown = Math.Sqrt(2.0 * rise / (g * PlayerConsts.PkGFall));
            return new[] { rise, tUp + tDown };
        }

        /// <summary>reach.gd:69-96 theory(): what the movement constants allow on paper.</summary>
        public static ReachTheory Theory()
        {
            MoveProfile mv = Profiles.Move[Profile];
            double walk = mv.Walk;
            double sprint = walk * mv.Sprint;
            double[] w = Arc(PlayerConsts.PkJump);
            double[] s = Arc(PlayerConsts.PkJump + PlayerConsts.PkJumpRun);
            double up = Gravity() * PlayerConsts.PkGUp;
            double catchUp = ClimbTable.CatchUp;
            double[] reach = ClimbTable.CatchReach;
            Vector2 ls = ClimbTable.LeapSide;
            Vector2 lo = ClimbTable.Leap;
            return new ReachTheory
            {
                Walk = walk,
                Sprint = sprint,
                JumpRise = GdMath.Snapped(w[0], 0.01),
                SprintRise = GdMath.Snapped(s[0], 0.01),
                TapRise = GdMath.Snapped(PlayerConsts.PkJumpCut * PlayerConsts.PkJumpCut / (2.0 * up), 0.01),
                StandReach = FeetToCentre + ClimbTable.MantleUp,
                MantleMax = GdMath.Snapped(FeetToCentre + s[0] + catchUp, 0.01),
                AirT = GdMath.Snapped(w[1], 0.01),
                WalkGap = GdMath.Snapped(walk * w[1], 0.01),
                SprintGap = GdMath.Snapped(sprint * s[1], 0.01),
                CatchOut = reach[reach.Length - 1],
                LungeRise = ClimbTable.LungeRise,
                LungeReach = GdMath.Snapped(ClimbTable.LungeRise + 0.25 + 0.45, 0.01),
                SideLeap = GdMath.Snapped(ls.X * Arc(ls.Y)[1], 0.01),
                LeapOut = GdMath.Snapped(lo.X * Arc(lo.Y)[1], 0.01),
                Climb = ClimbTable.ClimbSpeed,
                ClimbSprint = ClimbTable.ClimbSprint,
            };
        }

        /// <summary>reach.gd:102-118 safe(): the moves a bot makes every time.</summary>
        public static ReachLimits Safe()
        {
            double stand = GdMath.Snapped(FeetToCentre + ClimbTable.MantleUp, 0.01) + 0.02;
            ReachDesigned d = Designed();
            double sg = d.Short.Gap + d.Short.Tol + 0.05;
            return new ReachLimits
            {
                Name = "safe",
                Step = stand,
                MantleGap = 0.6,
                Jump = new List<double[]> { new[] { 0.0, sg }, new[] { d.Short.Rise, sg }, new[] { stand, 1.45 } },
                DropBonus = 0.4,
                GrabNear = 0.7, GrabUp = 2.1,
                GrabFar = 1.6, GrabFarUp = 2.0,
                OffGap = 1.0, OffUp = 0.4,
                Hop = 1.0,
                RimUp = 2.2, RimGap = 0.2,
                ClimbGoalGap = 0.9, ClimbGoalDy = 0.0,
            };
        }

        /// <summary>reach.gd:123-131 route(): safe() + the designed long jump and climb lunge.</summary>
        public static ReachLimits Route()
        {
            ReachLimits l = Safe();
            ReachDesigned d = Designed();
            l.Name = "route";
            double lg = d.Long.Gap + d.Long.Tol + 0.05;
            l.Long = new List<double[]> { new[] { 0.0, lg }, new[] { d.Long.Rise, lg } };
            l.LongRun = d.Long.Run!.Value - 0.05;
            l.HopUp = d.Lunge.Up + d.Lunge.Tol + 0.05;
            return l;
        }

        /// <summary>reach.gd:136-170 best(): a great player (measured + 5%).</summary>
        public static ReachLimits Best()
        {
            var rows = new List<double[]>();
            foreach (double dy in new[] { -2.0, -1.0, 0.0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0 })
            {
                double gmax = Math.Max(Measured.SprintAny[dy], Measured.WalkAny[dy]);
                if (Measured.SprintFeet.Has(dy))
                    gmax = Math.Max(gmax, Measured.SprintFeet[dy]);
                rows.Add(new[] { dy, GdMath.Snapped(gmax * Margin, 0.01) });
            }
            double top = Math.Max(Measured.RiseMax, Theory().MantleMax) + 0.05;
            rows.Add(new[] { GdMath.Snapped(top, 0.01), 1.0 });
            double hands = GdMath.Snapped(FeetToCentre + Theory().SprintRise + 0.25 + 0.45 + 0.1, 0.01);
            var to = Measured.TopOut;
            var off = new List<double[]>
            {
                new[] { -1.0, GdMath.Snapped(to[-1.0] * Margin, 0.01) }, new[] { 0.0, GdMath.Snapped(to[0.0] * Margin, 0.01) },
                new[] { 1.0, GdMath.Snapped(to[1.0] * Margin, 0.01) }, new[] { GdMath.Snapped(Measured.TopUp + 0.1, 0.01), 0.6 },
            };
            double lunge = Math.Max(Measured.LungeRope, Measured.LungeWall) * Margin;
            return new ReachLimits
            {
                Name = "best",
                Step = GdMath.Snapped(top, 0.01),
                MantleGap = 0.8,
                Jump = rows,
                Runup = new List<double[]> { new[] { 0.7, GdMath.Snapped(Measured.Run03 / Measured.Run10 * Margin, 0.01) } },
                DropBonus = 0.6,
                GrabNear = 1.0, GrabUp = hands,
                GrabFar = GdMath.Snapped(Math.Max(Measured.RopeWalk, Measured.RopeSprint) * Margin, 0.01), GrabFarUp = hands,
                Off = off, OffGap = off[1][1], OffUp = off[3][0],
                Hop = GdMath.Snapped(Measured.SideLeap * Margin, 0.01),
                HopUp = GdMath.Snapped(lunge, 0.01),
                RimUp = 3.5, RimGap = 1.2,
                ClimbGoalGap = 1.2, ClimbGoalDy = GdMath.Snapped(lunge + 1.2, 0.01),
            };
        }

        /// <summary>reach.gd:179-185 designed(): the three moves every generated link is built from, and the band.</summary>
        public static ReachDesigned Designed() => new ReachDesigned
        {
            Short = new ReachDesignedMove { Gap = 2.5, Tol = 0.25, Rise = 1.0, Catch = 2.2 },
            Long = new ReachDesignedMove { Gap = 5.75, Tol = 0.25, Rise = 0.5, Catch = 1.5, Run = 3.0 },
            Lunge = new ReachDesignedLunge { Up = 1.4, Side = 3.0, Tol = 0.25 },
            Band = new[] { 3.0, 5.5 },
        };

        /// <summary>reach.gd:188-191 rect_gap: edge-to-edge distance of two (x, z) rects (0 when they touch or overlap).
        /// The length is a float32 Vector2 length.</summary>
        public static double RectGap(Rect2 a, Rect2 b)
        {
            double dx = Math.Max(Math.Max((double)b.Position.X - a.End.X, (double)a.Position.X - b.End.X), 0.0);
            double dz = Math.Max(Math.Max((double)b.Position.Y - a.End.Y, (double)a.Position.Y - b.End.Y), 0.0);
            return new Vector2((float)dx, (float)dz).LengthGd();
        }

        /// <summary>reach.gd:194-195 _contains: outer.grow(0.05).encloses(inner).</summary>
        public static bool Contains(Rect2 outer, Rect2 inner)
        {
            Rect2 o = outer.Grow(0.05f);
            return inner.Position.X >= o.Position.X && inner.Position.Y >= o.Position.Y
                && inner.Position.X + inner.Size.X <= o.Position.X + o.Size.X
                && inner.Position.Y + inner.Size.Y <= o.Position.Y + o.Size.Y;
        }

        /// <summary>reach.gd:199-208 _lerp_tab: interpolates a [[x, y], ...] table (x ascending); x past the ends: -1.0.</summary>
        public static double LerpTab(IReadOnlyList<double[]> tab, double x)
        {
            if (tab.Count == 0 || x < tab[0][0] - 0.0001 || x > tab[tab.Count - 1][0] + 0.0001)
                return -1.0;
            double[] prev = tab[0];
            foreach (double[] row in tab)
            {
                if (x <= row[0])
                {
                    double t = (x - prev[0]) / Math.Max(row[0] - prev[0], 0.001);
                    return GdMath.Lerp(prev[1], row[1], GdMath.Clamp(t, 0.0, 1.0));
                }
                prev = row;
            }
            return tab[tab.Count - 1][1];
        }

        /// <summary>reach.gd:213-224 jump_gap: the gap you can jump rising dy from a surface `run` m long.</summary>
        public static double JumpGap(ReachLimits l, double dy, double run = 99.0)
        {
            var tab = l.Jump;
            double f = 1.0;
            if (l.Runup != null)
                foreach (double[] row in l.Runup)
                    if (run < row[0])
                    {
                        f = row[1];
                        break;
                    }
            double lo = tab[0][0];
            if (dy <= lo)
                return (tab[0][1] + l.DropBonus * Math.Min(lo - dy, 3.0)) * f;
            double g = LerpTab(tab, dy);
            return g >= 0.0 ? g * f : -1.0;
        }

        /// <summary>reach.gd:228-231 long_gap: the designed long jump (route()): the gap allowed rising dy, or -1.</summary>
        public static double LongGap(ReachLimits l, double dy, double run)
        {
            if (l.Long == null || run < l.LongRun!.Value)
                return -1.0;
            return LerpTab(l.Long, Math.Max(dy, 0.0));
        }

        /// <summary>reach.gd:235-236 runway: a surface's longer side.</summary>
        public static double Runway(Rect2 r) => Math.Max(r.Size.X, r.Size.Y);

        /// <summary>reach.gd:240-259 move_of: the move a link is.</summary>
        public static string MoveOf(string kind, double gap, double dy, double extra = 0.0)
        {
            double[] band = Designed().Band;
            switch (kind)
            {
                case "step": return dy > 0.3 ? "mantle" : "walk";
                case "drop": return "walk";
                case "jump":
                    if (gap <= band[0])
                        return "short";
                    return gap < band[1] ? "band" : "long";
                case "grab": return gap <= band[0] ? "climb" : "long";
                case "off": return gap <= 1.0 && dy <= 0.45 ? "climb" : "lunge";
                case "hop": return gap <= 1.0 && extra <= 0.3 ? "climb" : "lunge";
                case "exit": return extra > 0.3 ? "lunge" : (gap < 0.0 ? "climb" : "mantle");
            }
            return "walk";
        }
    }
}
