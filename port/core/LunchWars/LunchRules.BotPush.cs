using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 3449-3925 (P4-LW-25): group pushes (when, which lane, how long, backing off), steal windows
    /// and thieves, escorts, team strength (rating, edge), big waves, the clubhouse gaps and doors, the carrier's way
    /// home, and a bot's push / siege plan (escort, steal, the roof, defenders, walls, the lane's towers).</summary>
    public sealed partial class LunchRules
    {
        public static readonly Vector2 PUSH_FIRST = new Vector2(150.0f, 210.0f);
        public static readonly Vector2 PUSH_GAP = new Vector2(35.0f, 70.0f);
        public const double PUSH_LEN = 100.0;
        public const double PUSH_MAX = 150.0;
        public const double STEAL_AT = 600.0;
        public const double WON_EDGE = 1.5;
        public const double LOST_EDGE = 0.6;
        public const double SIEGE_EDGE = 0.75;
        public const double GO_EDGE = 0.9;
        public const double CARRY_T = 20.0;
        public const double CRUSH_EDGE = 2.0;
        public const double BEHIND = 0.8;
        public const double AHEAD = 1.2;

        public void PushTick(int t)
        {
            var pu = Push[t] ??= new LunchPush { On = false, Next = Rng.RandfRange(PUSH_FIRST.X, PUSH_FIRST.Y) };
            int e = 1 - t;
            bool sieging = ToysNearCount(t, At(e, HOME), 13.0) >= 3;
            int busy = 0;
            double sum = 0.0;
            int n = 0;
            foreach (var sl in Slots[t])
            {
                var q = E.PlayerByPeer(sl.Pid);
                if (q == null || !q.Valid || (sl.Brain.Do ?? "") != "push" || q.Knocked > 0.0)
                    continue;
                double a = q.Position.X * F(t);
                if (InYard(q.Position, e))
                    busy += 1;
                else if (a > -28.0)
                {
                    sum += a;
                    n += 1;
                }
            }
            pu.Gx = n > 0 ? sum / n : -999.0;
            pu.N = n;
            int upThem = KidsUp(e);
            double rating = Rating(t);
            double edge = Edge(t, 8.0);
            if (!pu.On)
            {
                bool won = upThem < Slots[e].Count && edge >= WON_EDGE && Clock > PICK_TIME + 120.0;
                bool behind = rating < BEHIND;
                int waveLane = BigWaveLane(t);
                if (Clock > PICK_TIME + 30.0 && (won || (!behind && edge >= GO_EDGE && (Clock >= pu.Next || sieging || waveLane >= 0))))
                {
                    pu.On = true;
                    pu.Why = won ? "won" : (waveLane >= 0 && Clock < pu.Next ? "wave" : "timer");
                    pu.All = won || rating >= AHEAD;
                    pu.Start = Clock;
                    pu.Until = Clock + PUSH_LEN;
                    pu.Thief = 0;
                    pu.Pushes += 1;
                    var left = new int[2];
                    for (int i = 0; i < 4; i++)
                        if (Towers[e][i] != null)
                            left[TOWERS[i].Lane] += 1;
                    if (left[0] != left[1])
                        pu.Lane = left[0] < left[1] ? 0 : 1;
                    else if (waveLane >= 0)
                        pu.Lane = waveLane;
                    else
                        pu.Lane = FrontX(t, 1) * F(t) > FrontX(t, 0) * F(t) + 4.0 ? 1 : 0;
                }
                return;
            }
            if (Edge(t, 4.0) < LOST_EDGE && LunchState[e] != 1 && Clock - pu.Start > 10.0)
                pu.Until = Math.Min(pu.Until, Clock);
            else if (WallsOpen(e) && busy > 0 && Edge(t, 4.0) >= 1.0)
                pu.Until = Math.Min(pu.Start + PUSH_MAX * 1.5, Math.Max(pu.Until, Clock + 10.0));
            if (busy > 0 || sieging || LunchState[e] != 0)
                pu.Until = Math.Min(pu.Start + PUSH_MAX, Math.Max(pu.Until, Clock + 8.0));
            if (Clock > pu.Until)
            {
                pu.On = false;
                pu.Next = Clock + Rng.RandfRange(PUSH_GAP.X, PUSH_GAP.Y);
            }
            if (pu.Thief != 0)
            {
                var th = E.PlayerByPeer(pu.Thief);
                if (th == null || !th.Valid || th.Knocked > 0.0 || !InYard(th.Position, e))
                    pu.Thief = 0;
            }
        }

        /// <summary>How many of team t's bots are fetching or carrying a wall slab now.</summary>
        public int Repairers(int t)
        {
            int n = 0;
            foreach (var sl in Slots[t])
                if (sl.Brain.Do == "repair_go" || sl.Brain.Do == "repair_carry")
                    n += 1;
            return n;
        }

        public bool MateRepairs(int t, LunchSlot me, int eid)
        {
            foreach (var sl in Slots[t])
                if (sl != me && sl.Brain.Do == "repair_go" && (sl.Brain.Piece ?? 0) == eid)
                    return true;
            return false;
        }

        /// <summary>What an escort hits: the enemy kid chasing our carrier first, else a toy right on it.</summary>
        public ILunchBody? EscortTarget(int t, ILunchBody cr) => NearestKid(1 - t, cr.Position, 14.0, t) ?? NearestEnemy(t, cr.Position, 4.0);

        /// <summary>Is now a good time for team t's thief to go in?</summary>
        public bool StealWindow(int t)
        {
            int e = 1 - t;
            int threats = 0;
            foreach (var sl in Slots[e])
            {
                if (E.PlayerByPeer(sl.Pid) == null || (Napping(sl.Pid) && NapUntil[sl.Pid] - Clock > CARRY_T))
                    continue;
                threats += 1;
            }
            if (threats == 0)
                return true;
            var roof = Towers[e][4];
            var rb = roof != null ? E.Entity(roof.Eid) : null;
            if (rb != null && ToysNearCount(t, rb.Position, TOWER_RANGE["roof"]) < 3 && Edge(t, CARRY_T) < CRUSH_EDGE)
                return false;
            var c = At(e, HOME);
            int ours = 0;
            foreach (var sl in Slots[t])
            {
                var q = E.PlayerByPeer(sl.Pid);
                if (q != null && q.Valid && q.Knocked <= 0.0 && !Napping(sl.Pid) && Near2(q.Position, c, 30.0))
                    ours += 1;
            }
            if (ours >= 2 && threats < Slots[e].Count && WavePower(t, c, 14.0) >= 6.0)
                ours += 1;
            return ours >= threats + 1 || (ours >= 2 && ((ours >= threats && Edge(t, CARRY_T) >= WON_EDGE) || Edge(t, CARRY_T) >= CRUSH_EDGE));
        }

        /// <summary>Team t's lane toys within r of pos, weighted: a MEGA ROBOT 3, a SUGARED toy 1.5, others 1.</summary>
        public double WavePower(int t, Vector3 pos, double r)
        {
            double v = 0.0;
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t && o.Lane >= 0 && o.Camp == null && !o.Pet && o.B.Valid && Near2(o.B.Position, pos, r))
                    v += o.U.Mega ? 3.0 : (o.Sugar ? 1.5 : 1.0);
            }
            return v;
        }

        public double KidPower(LunchSlot s) => 120.0 * Heroes!.Kid(s.Pid).Lv + NetWorth(s) - 0.5 * s.Wallet;

        public double TeamPower(int t, bool upOnly = false, double soon = 0.0)
        {
            double v = 0.0;
            foreach (var sl in Slots[t])
            {
                if (E.PlayerByPeer(sl.Pid) == null)
                    continue;
                if (upOnly && Napping(sl.Pid) && NapUntil[sl.Pid] - Clock > soon)
                    continue;
                v += KidPower(sl);
            }
            return v;
        }

        /// <summary>Whole-team strength against the other team (1 = even).</summary>
        public double Rating(int t) => TeamPower(t) / Math.Max(1.0, TeamPower(1 - t));

        /// <summary>Strength of the kids up now (or back within `soon` s) against theirs.</summary>
        public double Edge(int t, double soon = 0.0) => TeamPower(t, true, soon) / Math.Max(1.0, TeamPower(1 - t, true, soon));

        /// <summary>A lane where team t has a big wave past the middle, else -1.</summary>
        public int BigWaveLane(int t)
        {
            var n = new int[2];
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t && o.Lane >= 0 && o.Lane <= 1 && o.Camp == null && o.B.Valid && o.B.Position.X * F(t) > 2.0)
                    n[o.Lane] += 1;
            }
            int want = 12 + 3 * Math.Max(0, Slots[t].Count - 3);
            if (n[0] >= want || n[1] >= want)
                return n[0] >= n[1] ? 0 : 1;
            return -1;
        }

        /// <summary>Inside team t's clubhouse box?</summary>
        public static bool InBox(Vector3 pos, int t)
        {
            var c = At(t, HOME);
            return Math.Abs(pos.X - c.X) < CLUB - 0.15 && Math.Abs(pos.Z - c.Z) < CLUB - 0.15;
        }

        /// <summary>Outside the gap nearest pos in team t's clubhouse (INF if no gap).</summary>
        public Vector3 GapDoor(int t, Vector3 pos)
        {
            var g = NearestGap(t, pos);
            if (g == GdVec.Inf)
                return g;
            var c = At(t, HOME);
            var o = new Vector3(g.X - c.X, 0, g.Z - c.Z);
            o = Math.Abs(o.X) > Math.Abs(o.Z) ? new Vector3((float)GdMath.Sign(o.X), 0, 0) : new Vector3(0, 0, (float)GdMath.Sign(o.Z));
            return new Vector3(g.X, 0, g.Z) + o * 1.3f;
        }

        /// <summary>The carrier's way home: down the lane with fewer of their towers left.</summary>
        public Vector3 CarryRoute(int t, Vector3 pos)
        {
            int e = 1 - t;
            int road = (Towers[e][0] != null ? 1 : 0) + (Towers[e][1] != null ? 1 : 0);
            int alley = (Towers[e][2] != null ? 1 : 0) + (Towers[e][3] != null ? 1 : 0);
            string zn = Zone(pos);
            if (alley < road && zn != "yard" + t)
            {
                if (zn == "yard" + e)
                    return Detour(pos, V3(GdMath.Sign(pos.X) * 29.0, 0, ALLEY_Z));
                if (zn == "alley")
                    return V3(F(t) * -32.0, 0, ALLEY_Z);
            }
            return BotRoute(pos, At(t, TABLE));
        }

        /// <summary>Where a thief walks: in through the gap to the lunch, then out and home to our blanket.</summary>
        public Vector3 StealGoal(int t, Vector3 pos, LunchBrain br)
        {
            int e = 1 - t;
            var lb = Lunch[e];
            if (lb == null || !lb.Valid)
                return pos;
            var door = GapDoor(e, pos);
            if (br.Do == "steal_run")
            {
                if (InBox(pos, e) && door != GdVec.Inf)
                    return door + (door - At(e, HOME)).Normalized() * 1.5f;
                var g = CarryRoute(t, pos);
                if (Zone(pos) == "road")
                    g.Z = (float)GdMath.Clamp(g.Z, -2.5, 2.5);
                return g;
            }
            Vector3 lp = lb.Position;
            if (!Near2(pos, At(e, HOME), CLUB + 3.5))
                br.Inside = false;
            if (LunchState[e] != 0 || InBox(pos, e) || door == GdVec.Inf || (br.Inside ?? false) || Near2(pos, door, 1.4))
            {
                br.Inside = true;
                return new Vector3(lp.X, 0, lp.Z);
            }
            return BotRoute(pos, door);
        }

        /// <summary>The push / siege part of a bot's plan. True when it set the bot's job.</summary>
        public bool BotPushPlan(int t, LunchSlot s, ILunchBody p, LunchBrain br)
        {
            var pu = Push[t];
            int e = 1 - t;
            Vector3 pos = p.Position;
            // Our thief has their lunch: everyone within 35 m escorts, push or not.
            if (LunchState[e] == 1 && LunchCarriers[e].Count > 0)
            {
                var cr = E.PlayerByPeer(LunchCarriers[e][0]);
                if (cr != null && cr.Valid && cr != p && Teams.Get(cr.PeerId, -1) == t && Near2(cr.Position, pos, 35.0))
                {
                    br.Do = "push";
                    br.Wall = GdVec.Inf;
                    br.SetTgt(EscortTarget(t, cr));
                    br.SetFoe(br.Tgt);
                    br.Chase = br.Tgt != null;
                    br.Goal = br.Tgt == null ? cr.Position + V3(F(t) * 2.0, 0, Rng.RandfRange(-1.5, 1.5)) : br.Tgt.Position;
                    return true;
                }
            }
            if (pu == null || !pu.On)
                return false;
            var bots = Slots[t].FindAll(q => q.Bot);
            if (bots.Count >= 4 && bots[0] == s && !InYard(pos, e) && !(pu.All ?? false))
                return false;
            var c = At(e, HOME);
            var their = Lunch[e];
            if (their != null && their.Valid && LunchState[e] == 2 && Near2(their.Position, pos, 14.0))
            {
                br.Do = "steal";
                br.Wall = GdVec.Inf;
                return true;
            }
            if (LunchState[e] == 1 && LunchCarriers[e].Count > 0)
            {
                var carrier = E.PlayerByPeer(LunchCarriers[e][0]);
                if (carrier != null && carrier.Valid && Teams.Get(carrier.PeerId, -1) == t)
                {
                    br.Do = "push";
                    br.Wall = GdVec.Inf;
                    br.SetTgt(EscortTarget(t, carrier));
                    br.SetFoe(br.Tgt);
                    br.Chase = br.Tgt != null;
                    br.Goal = carrier.Position + V3(F(t) * 2.0, 0, Rng.RandfRange(-1.5, 1.5));
                    return true;
                }
            }
            br.Do = "push";
            br.SetTgt(null);
            br.Chase = false;
            br.Sieging = true;
            if (WallsOpen(e) && (InYard(pos, e) || Near2(pos, c, 16.0)))
            {
                var door = GapDoor(e, pos);
                if (pu.Thief == s.Pid && LunchState[e] == 0 && (HpFrac(s.Pid) < 0.35 || (!StealWindow(t) && !Near2(pos, c, CLUB + 1.0))))
                    pu.Thief = 0;
                var roof = Towers[e][4];
                if (door != GdVec.Inf && LunchState[e] == 0 && Clock >= STEAL_AT
                    && (pu.Thief == s.Pid || (pu.Thief == 0 && HpFrac(s.Pid) > (Edge(t, 15.0) >= CRUSH_EDGE ? 0.3 : 0.55) && StealWindow(t))))
                {
                    pu.Thief = s.Pid;
                    br.Do = "steal";
                    br.Wall = GdVec.Inf;
                    return true;
                }
                var rb = roof != null ? E.Entity(roof.Eid) : null;
                if (rb != null && LunchState[e] != 1 && (ToysNearCount(t, rb.Position, 12.0) >= 2 || roof!.Hp < roof.Max * 0.35 || Edge(t, 8.0) >= CRUSH_EDGE))
                {
                    var closeR = NearestEnemy(t, pos, 2.6);
                    if (closeR != null && closeR.IsPlayer)
                    {
                        br.SetTgt(closeR);
                        br.SetFoe(closeR);
                        br.Chase = true;
                        br.Goal = closeR.Position;
                        return true;
                    }
                    br.SetTgt(rb);
                    br.Goal = rb.Position + new Vector3(0, 0, pos.Z >= 0.0 ? 1.6f : -1.6f);
                    return true;
                }
                if (door != GdVec.Inf && LunchState[e] == 0)
                {
                    var dk = NearestKid(e, pos, 14.0, t);
                    if (dk != null && Edge(t, 4.0) < SIEGE_EDGE)
                        pu.Until = Math.Min(pu.Until, Clock);
                    else if (dk != null)
                    {
                        br.SetTgt(dk);
                        br.SetFoe(dk);
                        br.Chase = true;
                        br.Wall = GdVec.Inf;
                        br.Goal = dk.Position;
                        return true;
                    }
                }
                var closeE = NearestEnemy(t, pos, 2.6);
                if (closeE != null && (closeE.IsPlayer || (br.Wall ?? GdVec.Inf) == GdVec.Inf || !Near2(pos, br.Wall!.Value, 1.6)))
                {
                    br.SetTgt(closeE);
                    br.SetFoe(closeE);
                    br.Chase = true;
                    br.Wall = GdVec.Inf;
                    br.Goal = closeE.Position;
                    return true;
                }
                int best = -1;
                double bd = 1e9;
                for (int i = 0; i < Pieces[e].Count; i++)
                {
                    var pc = Pieces[e][i];
                    if (!pc.On)
                        continue;
                    double dd = new Vector2(pc.Pos.X - pos.X, pc.Pos.Z - pos.Z).LengthGd() - (pc.Door ? 2.0 : 0.0);
                    if (dd < bd)
                    {
                        bd = dd;
                        best = i;
                    }
                }
                if (best >= 0)
                {
                    Vector3 wp = Pieces[e][best].Pos;
                    var o = new Vector3(wp.X - c.X, 0, wp.Z - c.Z);
                    o = Math.Abs(o.X) > Math.Abs(o.Z) ? new Vector3((float)GdMath.Sign(o.X), 0, 0) : new Vector3(0, 0, (float)GdMath.Sign(o.Z));
                    var wall = new Vector3(wp.X, 0, wp.Z);
                    br.Wall = wall;
                    br.Goal = wall + o * 0.95f + new Vector3(-o.Z, 0, o.X) * (float)Rng.RandfRange(-0.6, 0.6);
                    return true;
                }
            }
            br.Wall = GdVec.Inf;
            int lane = pu.Lane;
            ILunchBody? towerB = null;
            bool rush = WallsOpen(e) && Edge(t, CARRY_T) >= WON_EDGE;
            for (int i = 0; i < TOWERS.Length; i++)
            {
                if (!rush && TOWERS[i].Lane == lane && Towers[e][i] != null && TowerOpen(e, i))
                {
                    towerB = E.Entity(Towers[e][i]!.Eid);
                    break;
                }
            }
            if (towerB == null && !WallsOpen(e))
                pu.Until = Math.Min(pu.Until, Clock);
            var near = NearestEnemy(t, pos, 3.0);
            if (near != null)
            {
                br.SetTgt(near);
                br.SetFoe(near);
                br.Chase = near.IsPlayer;
                if (br.Chase == true)
                {
                    br.Goal = near.Position;
                    return true;
                }
            }
            if (towerB != null)
            {
                Vector3 tp = towerB.Position;
                if (ToysNearCount(t, tp, 9.0) >= 2 || PiecesUp(e) < Pieces[e].Count)
                {
                    br.SetTgt(towerB);
                    br.Goal = tp - new Vector3((float)F(t), 0, 0) * 1.5f;
                    return true;
                }
                br.Goal = V3(tp.X - F(t) * 10.5, 0, lane == 0 ? GdMath.Clamp(pos.Z, -3.5, 3.5) : ALLEY_Z);
                br.SetTgt(BotLaneTarget(t, s, pos));
                return true;
            }
            double a = pos.X * F(t);
            double targetA = HOME.X - CLUB - 2.0;
            if (pu.Gx > -900.0 && !rush)
                targetA = Math.Min(targetA, pu.Gx + 6.0);
            if (a > targetA + 2.0 && !InYard(pos, e))
                targetA = a - 1.0;
            double gz = lane == 0 ? GdMath.Clamp(pos.Z, -3.5, 3.5) : ALLEY_Z;
            if (Math.Abs(targetA) >= 30.0)
                gz = GdMath.Clamp(pos.Z, -5.0, 5.0);
            br.Goal = V3(F(t) * targetA, 0, gz);
            br.SetTgt(BotLaneTarget(t, s, pos));
            return true;
        }

        public double WallHp(int t)
        {
            double hp = 0.0;
            foreach (var pc in Pieces[t])
                if (pc.On)
                    hp += pc.Hp;
            return hp;
        }

        /// <summary>How far this team's toys have pushed (x), per lane. Defaults to just before its outer tower.</summary>
        public double FrontX(int t, int lane)
        {
            double best = -F(t) * 18.0;
            foreach (var kv in Toys)
            {
                var d = kv.Value;
                if (d.T == t && d.Lane == lane && d.B.Valid && !d.U.Turret && !d.Pet)
                {
                    double x = d.B.Position.X;
                    if ((x - best) * F(t) > 0.0)
                        best = x;
                }
            }
            return best;
        }

        /// <summary>The nearest enemy toy (not a high flier) or awake, seen kid (+1.5 m) within r.</summary>
        public ILunchBody? NearestEnemy(int t, Vector3 pos, double r)
        {
            ILunchBody? best = null;
            double bd = r;
            foreach (var kv in Toys)
            {
                var d = kv.Value;
                if (d.T == t || d.Camp != null || !d.B.Valid || (d.U.Fly ?? 0.0) >= 2.0)
                    continue;
                double dd = d.B.Position.DistanceTo(pos);
                if (dd < bd)
                {
                    bd = dd;
                    best = d.B;
                }
            }
            foreach (var p in E.Players())
            {
                if (Teams.Get(p.PeerId, -1) == 1 - t && p.Knocked <= 0.0 && CanSee(t, p) && !InTent(p))
                {
                    double dd = p.Position.DistanceTo(pos) + 1.5;
                    if (dd < bd)
                    {
                        bd = dd;
                        best = p;
                    }
                }
            }
            return best;
        }

        /// <summary>The nearest gap in team t's clubhouse (INF if none).</summary>
        public Vector3 NearestGap(int t, Vector3 pos)
        {
            var best = GdVec.Inf;
            double bd = 1e9;
            foreach (var pc in Pieces[t])
            {
                if (pc.On)
                    continue;
                double dd = pc.Pos.DistanceTo(pos);
                if (dd < bd)
                {
                    bd = dd;
                    best = pc.Pos;
                }
            }
            return best;
        }

        public int TowersUp(int t)
        {
            int n = 0;
            foreach (var tw in Towers[t])
                if (tw != null)
                    n += 1;
            return n;
        }
    }
}
