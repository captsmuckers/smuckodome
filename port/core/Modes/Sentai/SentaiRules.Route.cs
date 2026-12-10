using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B8 (port/PHASE4.md P4-SEN-15): bots finding their way round the blocks (route, corners, clear
    /// lines, the slab test, steering), the nearest building / small hero, and the key-chip prompt (prompt_for).</summary>
    public static partial class SentaiRules
    {
        static Vector2 Flat(double x, double z) => new Vector2((float)x, (float)z);

        /// <summary>_route(pid, from, goal) (game.gd:3098-3123): where a bot on foot heads to reach goal: straight there
        /// when no standing building is in the way, else the street corner that starts the shortest walk round the
        /// blocks (kept ROUTE_EVERY seconds per bot).</summary>
        public static Vector3 Route(SentaiState s, int pid, Vector3 from, Vector3 goal)
        {
            if (s.Routes.TryGetValue(pid, out var r) && s.Now >= r.T && s.Now - r.T < RouteEvery && (r.At - from).LengthGd() > 1.0)
                return r.At;
            s.Routes.Remove(pid);
            if (ClearLine(s, from, goal))
                return goal;
            var to = goal;
            double best = double.PositiveInfinity;
            var gs = Corners(goal).Where(g => ClearLine(s, g, goal)).ToList();
            foreach (var g in gs)
            {
                double d0 = (double)Flat((double)g.X - from.X, (double)g.Z - from.Z).LengthGd() + Flat((double)goal.X - g.X, (double)goal.Z - g.Z).LengthGd();
                if (d0 < best && ClearLine(s, from, g))
                {
                    best = d0;
                    to = g;
                }
            }
            foreach (var c in Corners(from))
            {
                if (Flat((double)c.X - from.X, (double)c.Z - from.Z).LengthGd() < 1.5 || !ClearLine(s, from, c))
                    continue;
                foreach (var g in gs)
                {
                    double d = (double)Flat((double)c.X - from.X, (double)c.Z - from.Z).LengthGd() + Math.Abs((double)g.X - c.X)
                        + Math.Abs((double)g.Z - c.Z) + Flat((double)goal.X - g.X, (double)goal.Z - g.Z).LengthGd();
                    if (d < best)
                    {
                        best = d;
                        to = c;
                    }
                }
            }
            if (to != goal)
                s.Routes[pid] = (s.Now, to);
            return to;
        }

        /// <summary>_corners(at): every street crossing within a block of it, and the nearest point on each street
        /// line beside it.</summary>
        public static List<Vector3> Corners(Vector3 at)
        {
            var out_ = new List<Vector3>();
            double s0 = Streets[0], s1 = Streets[Streets.Length - 1];
            foreach (double x in Streets)
            {
                if (Math.Abs(x - at.X) <= Block + 0.5)
                {
                    out_.Add(new Vector3((float)x, at.Y, (float)GdMath.Clamp(at.Z, s0, s1)));
                    foreach (double z in Streets)
                        if (Math.Abs(z - at.Z) <= Block + 0.5)
                            out_.Add(new Vector3((float)x, at.Y, (float)z));
                }
            }
            foreach (double z in Streets)
                if (Math.Abs(z - at.Z) <= Block + 0.5)
                    out_.Add(new Vector3((float)GdMath.Clamp(at.X, s0, s1), at.Y, (float)z));
            return out_;
        }

        /// <summary>_clear_line(a, b): no standing building within ROUTE_R of the walk from a to b (one you are already
        /// closer to than that counts only as close as you are).</summary>
        public static bool ClearLine(SentaiState s, Vector3 a, Vector3 b)
        {
            for (int i = 0; i < s.City.Count; i++)
            {
                var c = s.City[i];
                if (!c.Up)
                    continue;
                double rr = Math.Min(RouteR, Math.Min(Bdist(s, i, a), Bdist(s, i, b)) - 0.02);
                if (rr < 0.0)
                    continue;
                var p = c.P;
                var h = c.S * 0.5f + new Vector3((float)rr, 0, (float)rr);
                if (SegBox(Flat((double)a.X - p.X, (double)a.Z - p.Z), Flat((double)b.X - p.X, (double)b.Z - p.Z), new Vector2(h.X, h.Z)))
                    return false;
            }
            return true;
        }

        /// <summary>_seg_box(a, b, h): does the segment a-b cross the box |x| &lt; h.x, |y| &lt; h.y? (slab test)</summary>
        public static bool SegBox(Vector2 a, Vector2 b, Vector2 h)
        {
            double t0 = 0.0, t1 = 1.0;
            var d = b - a;
            for (int k = 0; k < 2; k++)
            {
                double dk = k == 0 ? d.X : d.Y;
                double ak = k == 0 ? a.X : a.Y;
                double hk = k == 0 ? h.X : h.Y;
                if (Math.Abs(dk) < 0.000001)
                {
                    if (Math.Abs(ak) >= hk)
                        return false;
                    continue;
                }
                double u = (-hk - ak) / dk;
                double v = (hk - ak) / dk;
                t0 = Math.Max(t0, Math.Min(u, v));
                t1 = Math.Min(t1, Math.Max(u, v));
                if (t0 > t1)
                    return false;
            }
            return true;
        }

        static readonly double[] SteerAngles = { 0.0, 0.8, -0.8, 1.5, -1.5, 2.3, -2.3 };

        /// <summary>_steer(from, m): a building right ahead turns the move toward whichever side is clear.</summary>
        public static Vector2 Steer(SentaiState s, Vector3 from, Vector2 m)
        {
            if (m.LengthGd() < 0.1)
                return m;
            var d = m.Normalized();
            foreach (double ang in SteerAngles)
            {
                var r = d.Rotated(ang);
                var probe = from + new Vector3(r.X, 0, r.Y) * 1.4f;
                bool clear = true;
                for (int i = 0; i < s.City.Count; i++)
                {
                    if (s.City[i].Up && Bdist(s, i, probe) < 0.55)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                    return r * m.LengthGd();
            }
            return m;
        }

        /// <summary>_nearest_building(at): the nearest standing building's index, or -1.</summary>
        public static int NearestBuilding(SentaiState s, Vector3 at)
        {
            int best = -1;
            double bd = double.PositiveInfinity;
            for (int i = 0; i < s.City.Count; i++)
            {
                if (!s.City[i].Up)
                    continue;
                double d = Bdist(s, i, at);
                if (d < bd)
                {
                    bd = d;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>_nearest_small_hero(at): the nearest hero on foot's body, or null.</summary>
        public static SentaiBody? NearestSmallHero(SentaiState s, Vector3 at)
        {
            SentaiBody? best = null;
            double bd = double.PositiveInfinity;
            foreach (int h in SmallHeroes(s))
            {
                var hp = Pl(s, h)!;
                double d = hp.Pos.DistanceTo(at);
                if (d < bd)
                {
                    bd = d;
                    best = hp;
                }
            }
            return best;
        }

        /// <summary>prompt_for(player) (game.gd:2816-2856): the key chips for what this player can do right now, from
        /// the last state message (cl; null = none yet).</summary>
        public static string PromptFor(SentaiStateMsg? cl, int me)
        {
            if (cl == null)
                return "";
            foreach (var k in cl.K)
            {
                if (k.Pid == me)
                {
                    switch (k.St)
                    {
                        case 0:
                            return "{slap} claw · {use} tail sweep";
                        case 2:
                            return "{slap} claw · {use} " + (k.Form >= 2 ? "BREATH BEAM" : "sneeze") + " · {jump} body slam";
                    }
                    return "";
                }
            }
            if (!cl.H.TryGetValue(me, out var hd))
                return "";
            if (hd.Sq >= cl.S.Count)
                return "";
            var q = cl.S[hd.Sq];
            if (q.Open == 1)
                return "{use} GATTAI! together";
            if (q.Open == 2)
                return "{use} FINAL ATTACK! together";
            if (q.St == 1 || q.St == 2 || q.St == 3)
            {
                int j = q.Slots.IndexOf(me);
                string bust = q.Gauge >= 1.0 && q.St == 2 ? "{use} EMBLEM BUSTER · " : "";
                switch (j >= 0 ? Slots[j] : "")
                {
                    case "leg_l":
                    case "leg_r":
                        return bust + SlotNames[Slots[j]] + ": {move} walk (agree!) · {slap} stomp";
                    case "arm_l":
                    case "arm_r":
                        return bust + SlotNames[Slots[j]] + ": {slap} punch · {grab} guard";
                    case "head":
                        return bust + "HEAD: {slap} visor beam";
                    case "cannon":
                        return bust + "CANNON: {slap} fire";
                }
                return "";
            }
            if (hd.Armed)
                return "{slap} " + ColorNames[hd.Sq % 2][hd.Ci] + " " + SpecialNames[hd.Ci] + "!";
            return "{slap} punch (hold: heavy) · {grab} blaster · {crouch} roll · {use} pose";
        }
    }
}
