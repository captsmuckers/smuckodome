using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 2836-3102 (P4-LW-23): the bots' tick, the driver (a plan into controls: the walk, a
    /// sidestep when stuck, attacks in reach, abilities and items now and then, presses, grabs) and the routes (zones,
    /// lane joins, round the clubhouse).</summary>
    public sealed partial class LunchRules
    {
        static readonly string[] DoFightish = { "fight", "lane", "push" };
        static readonly string[] DoClose = { "press", "repair_go", "lunch", "steal", "steal_run", "home" };

        public void BotsTick(double dt)
        {
            for (int t = 0; t < 2; t++)
            {
                PushTick(t);
                foreach (var s in Slots[t])
                    if ((s.Bot && BotsOnFlag) || (s.Pid == 1 && Autopilot) || E.IsBot(s.Pid))
                        Bot(t, s, dt);
            }
        }

        public int BotLane(int t, LunchSlot s) => Slots[t].IndexOf(s) % 2;

        /// <summary>One bot this frame: think now and then, then drive.</summary>
        public void Bot(int t, LunchSlot s, double dt)
        {
            var p = E.PlayerByPeer(s.Pid);
            if (p == null || !p.Valid)
                return;
            var br = s.Brain;
            if (br.Think == null)
            {
                double think = Rng.Randf() * 1.0;
                double front = Rng.RandfRange(-1.5, 1.5);
                double abT = Rng.RandfRange(0.5, 1.5);
                double sendT = Rng.RandfRange(20.0, 40.0);
                br.Think = think;
                br.Goal ??= p.Position;
                br.Do ??= "";
                if (!br.HasTgt)
                    br.SetTgt(null);
                br.Pb ??= 0;
                br.Front ??= front;
                br.AbT ??= abT;
                br.ShopT ??= 0.0;
                br.SendT ??= sendT;
            }
            Vector3 pos = p.Position;
            long b = 0;
            if (HeroOfPid(s.Pid) < 0 || (!GatesOpen && !E.Lab.StartsWith("lunch_", StringComparison.Ordinal)))
            {
                E.SetInputs(s.Pid, Vector2.Zero, Vector2.Zero, p.Facing, 0);
                return;
            }
            br.Think -= dt;
            if (br.Think <= 0.0)
            {
                br.Think = Rng.RandfRange(0.35, 0.7);
                BotPlan(t, s, p, br);
                BotWalkie(t, s, p, br);
            }
            Vector3 goal = br.Goal!.Value;
            var tgt = br.Tgt;
            var hero = Heroes!.HeroOf(s.Pid);
            double rng = Heroes.AttackRange(s.Pid);
            bool inReach = false;
            if (tgt != null && tgt.Valid && Array.IndexOf(DoFightish, br.Do) >= 0)
            {
                double keep = hero.Ranged ? rng - 1.0 : 0.9;
                Vector3 tp = tgt.Position;
                double d2 = new Vector2(tp.X - pos.X, tp.Z - pos.Z).LengthGd();
                inReach = d2 <= rng + (!tgt.IsPlayer ? RadiusOf(tgt) : 0.35) - 0.1;
                if (br.Do != "push" || (br.Chase ?? false) || inReach)
                    goal = d2 > keep ? tp : pos;
            }
            if (br.Do == "steal" || br.Do == "steal_run")
                goal = StealGoal(t, pos, br);
            else if (br.Do == "repair_go" && InBox(goal, t) && !InBox(pos, t))
            {
                var door = GapDoor(t, pos);
                if (!(door.X == float.PositiveInfinity || Near2(pos, door, 1.4)))
                    goal = Detour(pos, door);
            }
            else if (br.Do == "push" && InBox(pos, 1 - t))
            {
                // (walking through a gap: no detours)
            }
            else
                goal = BotRoute(pos, goal);
            var to = new Vector3(goal.X - pos.X, 0, goal.Z - pos.Z);
            var m = Vector2.Zero;
            double close = Array.IndexOf(DoClose, br.Do) >= 0 ? 0.5 : 1.0;
            if (to.LengthGd() > close)
                m = new Vector2(to.X, to.Z).Normalized() * (s.Bot ? 0.85f : 1.0f);
            if (br.Do == "recall" || br.Do == "walkie")
                m = Vector2.Zero;
            Vector3 aim = to.LengthGd() > 0.1 ? new Vector3(to.X, 0, to.Z).Normalized() : p.Facing;
            double hvb = new Vector2(p.Velocity.X, p.Velocity.Z).LengthGd();
            if (m.LengthGd() > 0.3 && hvb < 0.5 && p.Knocked <= 0.0 && !p.Grabbing)
                br.Stuck = (br.Stuck ?? 0.0) + dt;
            else
                br.Stuck = Math.Max(0.0, (br.Stuck ?? 0.0) - dt * 2.0);
            if (br.Stuck > 1.2)
            {
                br.Stuck = 0.0;
                br.SideT = 0.9;
                br.Side = new Vector2(-m.Y, m.X) * (Rng.Randf() < 0.5 ? 1.0f : -1.0f);
            }
            if ((br.SideT ?? 0.0) > 0.0)
            {
                br.SideT -= dt;
                m = (br.Side!.Value + m * 0.3f).Normalized() * 0.9f;
                if ((br.Pb!.Value & 1) == 0 && Rng.Randf() < 0.1)
                    b |= 1;
            }
            if (inReach)
            {
                Vector3 ta = tgt!.Position - pos;
                ta.Y = 0f;
                if (ta.LengthGd() > 0.05)
                    aim = ta.Normalized();
                b |= 4;
            }
            br.AbT -= dt;
            if (br.AbT <= 0.0)
            {
                br.AbT = s.Bot ? Rng.RandfRange(0.4, 1.0) : 0.3;
                var foe = br.Foe;
                if (foe == null || !foe.Valid)
                    foe = tgt != null && tgt.Valid ? tgt : null;
                var bb = new LunchBotBrain { Sieging = br.Sieging ?? false, Do = br.Do ?? "", Healing = br.Healing ?? false };
                Heroes.BotCast(p, foe, bb);
                Heroes.BotItems(p, foe, bb);
            }
            switch (br.Do)
            {
                case "press":
                {
                    string key = br.Key ?? "";
                    if (key != "" && E.ButtonPos(key).DistanceTo(pos) < 2.6)
                    {
                        string pr = E.ButtonPress(s.Pid, "m", key.Split('|')[1]);
                        br.Key = "";
                        br.Do = "done";
                        br.Think = 0.3;
                        br.Pressed = pr;
                    }
                    break;
                }
                case "repair_go":
                {
                    var pe = E.Entity(br.Piece ?? 0);
                    if (pe != null && pe.Valid && Near2(pos, pe.Position, 1.6))
                        b |= 2;
                    break;
                }
                case "repair_carry":
                    b |= 2;
                    break;
                case "push":
                {
                    Vector3 wall = br.Wall ?? GdVec.Inf;
                    if (wall != GdVec.Inf && Near2(pos, wall, rng + 1.1))
                    {
                        var tw = new Vector3(wall.X - pos.X, 0, wall.Z - pos.Z);
                        if (tw.LengthGd() > 0.05)
                            aim = tw.Normalized();
                        if (Near2(pos, wall, 1.6))
                            m = Vector2.Zero;
                        b |= 4;
                    }
                    break;
                }
                case "steal":
                case "steal_run":
                {
                    if (m.LengthGd() > 0.3 && hvb < 1.2 && (br.Pb!.Value & 1) == 0 && Rng.Randf() < 0.15)
                        b |= 1;
                    var lb = Lunch[1 - t];
                    int lbEid = lb != null && lb.Valid ? lb.Eid : -1;
                    if (p.GrabEid != 0 && p.GrabEid != lbEid)
                    {
                        // holding the wrong thing (a loose wall, a toy): let go of it
                    }
                    else if (lb != null && lb.Valid && (p.GrabEid == lbEid || Near2(pos, lb.Position, 1.6)))
                    {
                        if (p.GrabEid != lbEid)
                        {
                            Vector3 tl = lb.Position - pos;
                            aim = new Vector3(tl.X, 0, tl.Z).Normalized();
                            m = Near2(pos, lb.Position, 0.9) ? Vector2.Zero : m;
                        }
                        b |= 2;
                    }
                    break;
                }
            }
            br.Pb = b;
            E.SetInputs(s.Pid, m, m, aim, b);
        }

        /// <summary>Where a point is: a yard, the road, the alley, the jungle (back yards) or the playground pocket.</summary>
        public static string Zone(Vector3 p)
        {
            if (Math.Abs(p.X) >= 30.6)
                return p.X < 0.0 ? "yard0" : "yard1";
            if (Math.Abs(p.X) > 6.3 && Math.Abs(p.X) < 29.7 && p.Z < -7.3 && p.Z > -13.7)
                return "jg";
            if (p.Z < -13.6)
                return "alley";
            if (Math.Abs(p.X) < 6.0 && p.Z < -6.6)
                return "pocket";
            return "road";
        }

        static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        /// <summary>Next point to walk to on the way to goal: lanes join only at the yard mouths and the playground.</summary>
        public static Vector3 BotRoute(Vector3 pos, Vector3 goal)
        {
            string a = Zone(pos);
            string b = Zone(goal);
            if (b == "jg" && a != "jg")
            {
                double sx = GdMath.Sign(goal.X);
                bool alley = a == "alley";
                var gap = V3(sx * (alley ? 10.0 : 20.0), 0, alley ? -15.0 : -5.8);
                var inside = V3(gap.X, 0, alley ? -12.6 : -8.3);
                if (Near2(pos, gap, 1.0))
                    return inside;
                if (a == "road" || a == "alley")
                    return gap;
                return BotRoute(pos, gap);
            }
            if (a == "jg" && b != "jg")
            {
                double sx2 = GdMath.Sign(pos.X);
                bool alley2 = b == "alley";
                var gap2 = V3(sx2 * (alley2 ? 10.0 : 20.0), 0, alley2 ? -15.0 : -5.8);
                var inside2 = V3(gap2.X, 0, alley2 ? -12.6 : -8.3);
                return Near2(pos, inside2, 1.0) || Math.Abs(pos.X - gap2.X) < 0.8 ? gap2 : inside2;
            }
            if (a == b)
                return a.StartsWith("yard", StringComparison.Ordinal) ? Detour(pos, goal) : goal;
            if (a.StartsWith("yard", StringComparison.Ordinal))
            {
                double laneZ = b == "alley" ? ALLEY_Z : GdMath.Clamp(goal.Z, -4.5, 4.5);
                if (b.StartsWith("yard", StringComparison.Ordinal) || b == "pocket")
                    laneZ = GdMath.Clamp(pos.Z, -4.5, 4.5);
                return Detour(pos, V3(GdMath.Sign(pos.X) * 29.0, 0, laneZ));
            }
            if (b.StartsWith("yard", StringComparison.Ordinal))
            {
                if (a == "pocket")
                    return V3(GdMath.Clamp(pos.X, -3.0, 3.0), 0, -4.0);
                double z = a == "alley" ? ALLEY_Z : GdMath.Clamp(pos.Z, -4.5, 4.5);
                return V3(GdMath.Sign(goal.X) * 32.0, 0, z);
            }
            switch (a)
            {
                case "road":
                    if (Math.Abs(pos.X) > 4.5)
                        return V3(GdMath.Clamp(pos.X, -3.0, 3.0), 0, GdMath.Clamp(pos.Z, -4.0, 4.0));
                    return b == "pocket" ? goal : V3(0, 0, -8.5);
                case "alley":
                    if (Math.Abs(pos.X) > 1.0)
                        return V3(0, 0, ALLEY_Z);
                    return b == "road" ? V3(0, 0, -9.0) : goal;
                default:
                    if (b == "alley")
                        return Math.Abs(pos.X) > 1.0 ? V3(0, 0, -12.0) : V3(0, 0, ALLEY_Z - 0.5);
                    return V3(GdMath.Clamp(pos.X, -3.0, 3.0), 0, -4.0);
            }
        }

        /// <summary>Inside a yard: walk round the clubhouse instead of into it.</summary>
        public static Vector3 Detour(Vector3 pos, Vector3 goal)
        {
            int side = Side(pos);
            var c = At(side, HOME);
            double h = CLUB + 0.7;
            if (Math.Abs(pos.X - c.X) < CLUB && Math.Abs(pos.Z) < CLUB)
                return goal;
            if (!SegHitsBox(new Vector2(pos.X, pos.Z), new Vector2(goal.X, goal.Z), new Vector2(c.X, c.Z), h))
                return goal;
            double s = GdMath.Sign((double)pos.Z + goal.Z);
            if (s == 0.0)
                s = 1.0;
            double zc = s * (CLUB + 1.4);
            var c1 = V3(c.X - (CLUB + 1.4), 0, zc);
            var c2 = V3(c.X + (CLUB + 1.4), 0, zc);
            if (Math.Abs(pos.Z) >= CLUB + 0.6 && GdMath.Sign(pos.Z) == s)
                return Math.Abs(goal.X - c2.X) < Math.Abs(goal.X - c1.X) ? c2 : c1;
            var near = Math.Abs(pos.X - c1.X) < Math.Abs(pos.X - c2.X) ? c1 : c2;
            var far = near == c1 ? c2 : c1;
            return Near2(pos, near, 1.2) ? far : near;
        }

        /// <summary>Does segment a-b cross the square of half size h round c? (slab test; the box is float32, the maths double)</summary>
        public static bool SegHitsBox(Vector2 a, Vector2 b, Vector2 c, double h)
        {
            var lo = c - new Vector2((float)h, (float)h);
            var hi = c + new Vector2((float)h, (float)h);
            double t0 = 0.0;
            double t1 = 1.0;
            var d = b - a;
            for (int k = 0; k < 2; k++)
            {
                double dk = k == 0 ? d.X : d.Y;
                double ak = k == 0 ? a.X : a.Y;
                double lok = k == 0 ? lo.X : lo.Y;
                double hik = k == 0 ? hi.X : hi.Y;
                if (Math.Abs(dk) < 1e-6)
                {
                    if (ak < lok || ak > hik)
                        return false;
                    continue;
                }
                double u0 = (lok - ak) / dk;
                double u1 = (hik - ak) / dk;
                if (u0 > u1)
                {
                    double tmp = u0;
                    u0 = u1;
                    u1 = tmp;
                }
                t0 = Math.Max(t0, u0);
                t1 = Math.Min(t1, u1);
                if (t0 > t1)
                    return false;
            }
            return true;
        }

        public double HpFrac(int pid) => KidHp.Get(pid, 1.0) / Math.Max(1.0, MaxHp(pid));
    }
}
