using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 3103-3448 (P4-LW-24): a bot's plan (urgent jobs first: naps, walls, the lunches, hurt,
    /// threats at home, pings, repairs, pushes, sends, the truck and camps, fights, the lane), WALKIE-TALKIE jumps, MOM'S
    /// PICK-UP, lane targets, shopping, sends; plus what the plan reads of the jungle (truck_up, _camp_for, is_wes) and
    /// _kids_up / _kids_near.</summary>
    public sealed partial class LunchRules
    {
        public const double WALKIE_FAR = 45.0;
        public const double WALKIE_SAVE = 25.0;
        public const double WALKIE_LAND = 18.0;

        public void BotPlan(int t, LunchSlot s, ILunchBody p, LunchBrain br)
        {
            Vector3 pos = p.Position;
            int pid = s.Pid;
            br.SetTgt(null);
            br.SetFoe(null);
            br.Chase = false;
            br.Sieging = false;
            if ((br.Do == "recall" || br.Do == "walkie") && Heroes!.Kid(pid).Chan != null)
                return;
            if (Napping(pid))
            {
                br.Do = "nap";
                BotBuyback(t, s, p);
                return;
            }
            // Carrying a wall: take it to the nearest gap.
            int g = p.GrabEid;
            if (g != 0 && PieceOf.TryGetValue(g, out var gi) && gi.T == t)
            {
                var gap = NearestGap(t, pos);
                int held = g;
                if ((br.Do ?? "") != "repair_carry" || (br.Held ?? 0) != held)
                {
                    br.Held = held;
                    br.CarrySince = Clock;
                }
                if (gap != GdVec.Inf && Clock - (br.CarrySince ?? Clock) > 20.0)
                {
                    br.RepSkip ??= new GdDict<int, double>();
                    br.RepSkip[held] = Clock + 30.0;
                    gap = GdVec.Inf;
                }
                if (gap != GdVec.Inf)
                {
                    br.Do = "repair_carry";
                    var dir = gap - At(t, HOME, 1.1);
                    dir.Y = 0f;
                    br.Goal = gap + dir.Normalized() * 0.7f;
                    return;
                }
            }
            // Carrying THEIR lunch: run it home.
            var their = Lunch[1 - t];
            if (their != null && their.Valid && g == their.Eid)
            {
                br.Do = "steal_run";
                return;
            }
            // Own lunch in trouble: chase the thief / touch it.
            var lb = Lunch[t];
            if (LunchState[t] == 1)
            {
                foreach (int cid in LunchCarriers[t])
                {
                    var c = E.PlayerByPeer(cid);
                    if (c != null && c.Position.DistanceTo(pos) < 40.0)
                    {
                        br.Do = "fight";
                        br.SetTgt(c);
                        br.SetFoe(c);
                        return;
                    }
                }
            }
            if (LunchState[t] == 2 && lb != null && lb.Valid && lb.Position.DistanceTo(pos) < 45.0)
            {
                br.Do = "lunch";
                br.Goal = lb.Position;
                return;
            }
            double hp = HpFrac(pid);
            var home = At(t, HOME);
            bool inYard = InYard(pos, t);
            bool pushOn = Push[t]?.On ?? false;
            if ((br.Healing ?? false) && hp >= 0.15 && pushOn && Edge(t, 8.0) >= CRUSH_EDGE && !inYard)
                br.Healing = false;
            if (hp < (pushOn && Edge(t, 8.0) >= CRUSH_EDGE ? 0.15 : 0.3) || ((br.Healing ?? false) && hp < 0.92))
            {
                br.Healing = true;
                if (inYard)
                {
                    BotShop(t, s, br);
                    br.Do = "home";
                    br.Goal = At(t, NAP_TENT + new Vector2(-2.5f, -3.0f));
                    return;
                }
                if (NearestEnemy(t, pos, 12.0) == null && pos.DistanceTo(home) > 22.0 && Rng.Randf() < 0.7)
                {
                    if (Act(pid, 3, 0) == "")
                    {
                        br.Do = "recall";
                        return;
                    }
                }
                br.Do = "home";
                br.Goal = At(t, NAP_TENT);
                return;
            }
            br.Healing = false;
            if (inYard)
                BotShop(t, s, br);
            // Enemy toys or kids at our clubhouse: defend.
            var threat = NearestEnemy(t, home, 14.0);
            if (threat != null && (pos.DistanceTo(home) < 28.0
                || (WalkieReady(pid) && KidsNear(t, home, 20.0) < 2 && (threat.IsPlayer || ToysNearCount(1 - t, home, 14.0) >= 3))))
            {
                br.Do = "fight";
                br.SetTgt(threat);
                br.SetFoe(threat);
                return;
            }
            if (BotPingPlan(t, s, p, br))
                return;
            // Fallen walls near home: pick one up.
            bool allIn = pushOn && (Push[t]!.All ?? false);
            if (!allIn && Rng.Randf() < 0.6 && PiecesUp(t) < Pieces[t].Count && ((br.Do ?? "") == "repair_go" || Repairers(t) < (Slots[t].Count >= 5 ? 2 : 1)))
            {
                ILunchBody? best = null;
                double bd = 18.0;
                foreach (var kv in PieceOf)
                {
                    int eid = kv.Key;
                    var info = kv.Value;
                    if (info.T != t || Pieces[t][info.I].On)
                        continue;
                    var pe = E.Entity(eid);
                    if (pe == null || Clock < (br.RepSkip?.Get(eid, 0.0) ?? 0.0) || MateRepairs(t, s, eid))
                        continue;
                    double dd = pe.Position.DistanceTo(pos);
                    if (dd < bd && E.Grabbers(eid) == 0)
                    {
                        bd = dd;
                        best = pe;
                    }
                }
                if (best != null)
                {
                    if ((br.Do ?? "") != "repair_go" || (br.Piece ?? 0) != best.Eid)
                        br.RepSince = Clock;
                    else if (Clock - (br.RepSince ?? Clock) > 15.0)
                    {
                        br.RepSkip ??= new GdDict<int, double>();
                        br.RepSkip[best.Eid] = Clock + 30.0;
                        br.Do = "";
                        return;
                    }
                    br.Do = "repair_go";
                    br.Piece = best.Eid;
                    br.Goal = best.Position;
                    return;
                }
            }
            if (BotPushPlan(t, s, p, br))
                return;
            if (br.Do == "press" && (br.Key ?? "") != "" && Clock < (br.PressUntil ?? 0.0) && !allIn)
                return;
            if ((inYard || s.Wallet > 800.0) && Clock > br.SendT!.Value && BotSend(t, s, br))
                return;
            br.Wall = GdVec.Inf;
            // The ICE CREAM TRUCK: a team with 2+ more kids up goes for it together (1+ after a won fight).
            int upD = KidsUp(t) - KidsUp(1 - t);
            if (TruckUp() && (upD >= 2 || (upD >= 1 && Edge(t, 20.0) >= WON_EDGE)) && NearestKid(1 - t, pos, 9.0, t) == null)
            {
                if (Toys.TryGetValue(Camps[Camps.Count - 1].Ids[0], out var tr))
                {
                    br.Do = "fight";
                    br.SetTgt(tr.B);
                    return;
                }
            }
            // Jungle: WES clears his side's camps between fights; anyone takes a camp right next to them.
            double jr = IsWes(pid) ? 40.0 : 6.0;
            var camp = CampFor(t, pos, jr);
            if (camp != null && NearestKid(1 - t, pos, 10.0, t) == null && hp > 0.5)
            {
                br.Do = "fight";
                br.SetTgt(camp);
                return;
            }
            // A fight: an enemy kid near and we have the numbers (or they're hurt).
            var foe = NearestKid(1 - t, pos, 7.5, t);
            if (foe != null)
            {
                int mates = KidsNear(t, foe.Position, 9.0);
                int them = KidsNear(1 - t, foe.Position, 9.0);
                if (mates >= them || HpFrac(foe.PeerId) < 0.4)
                {
                    br.Do = "fight";
                    br.SetTgt(foe);
                    br.SetFoe(foe);
                    return;
                }
            }
            // The lane: behind our wave's front, hitting toys, out of enemy tower range alone.
            br.Do = "lane";
            int lane = BotLane(t, s);
            var hero = Heroes!.HeroOf(pid);
            double back = hero.Ranged ? Heroes.AttackRange(pid) - 1.0 : 1.5;
            double fx = FrontX(t, lane) - F(t) * (back + br.Front!.Value);
            fx = GdMath.Clamp(fx, -27.5, 27.5);
            if (Rating(t) < BEHIND && fx * F(t) > 4.0)
                fx = F(t) * 4.0;
            double gz = lane == 0 ? GdMath.Clamp(pos.Z, -3.5, 3.5) : ALLEY_Z;
            var goal = V3(fx, 0, gz);
            for (int i = 0; i < TOWERS.Length; i++)
            {
                var tw = Towers[1 - t][i];
                if (tw == null)
                    continue;
                var tb = E.Entity(tw.Eid);
                if (tb != null && Near2(tb.Position, goal, 10.0) && ToysNearCount(t, tb.Position, 9.0) < 2)
                    goal.X = (float)(tb.Position.X - F(t) * 10.5);
            }
            br.Goal = goal;
            br.SetTgt(BotLaneTarget(t, s, pos));
        }

        public bool WalkieReady(int pid)
        {
            var d = Heroes!.Kid(pid);
            int slot = LunchItems.Has(d.Items, "walkie");
            return slot >= 0 && Clock >= d.Items[slot]!.Cd && HpFrac(pid) >= 0.6;
        }

        /// <summary>WALKIE-TALKIE (COMING!): a bot whose job is 45 m+ away and nothing to fight here channels to the
        /// tower or toy of ours nearest that job, when it saves 25 m+ of walking.</summary>
        public void BotWalkie(int t, LunchSlot s, ILunchBody p, LunchBrain br)
        {
            int pid = s.Pid;
            if (p.Knocked > 0.0 || p.Grabbing || Napping(pid) || Heroes!.Kid(pid).Chan != null)
                return;
            string d0 = br.Do ?? "";
            if (!(d0 == "lane" || d0 == "push" || d0 == "fight" || d0 == "lunch" || d0 == "home"))
                return;
            int slot = LunchItems.Has(Heroes.Kid(pid).Items, "walkie");
            if (slot < 0 || Clock < Heroes.Kid(pid).Items[slot]!.Cd)
                return;
            Vector3 pos = p.Position;
            Vector3 want = br.Goal!.Value;
            var tg = br.Tgt;
            if (br.Do == "fight" && tg != null && tg.Valid)
                want = tg.Position;
            if (br.Do == "home")
                return;
            double far = new Vector2(want.X - pos.X, want.Z - pos.Z).LengthGd();
            if (far < WALKIE_FAR || NearestEnemy(t, pos, 12.0) != null || HpFrac(pid) < 0.6)
                return;
            var best = GdVec.Inf;
            double bd = WALKIE_LAND;
            for (int i = 0; i < TOWERS.Length; i++)
            {
                if (Towers[t][i] != null)
                {
                    var b = E.Entity(Towers[t][i]!.Eid);
                    if (b != null && Near2(b.Position, want, bd))
                    {
                        bd = new Vector2(b.Position.X - want.X, b.Position.Z - want.Z).LengthGd();
                        best = b.Position;
                    }
                }
            }
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t && o.Lane >= 0 && o.Camp == null && o.B.Valid && Near2(o.B.Position, want, bd))
                {
                    bd = new Vector2(o.B.Position.X - want.X, o.B.Position.Z - want.Z).LengthGd();
                    best = o.B.Position;
                }
            }
            if (best == GdVec.Inf || far - bd < WALKIE_SAVE || Near2(best, pos, 3.0))
                return;
            if (LunchItems.Use(Heroes, p, slot, best) == "")
            {
                br.Do = "walkie";
                br.Goal = pos;
                br.SetTgt(null);
                Walkies[t] += 1;
            }
        }

        /// <summary>MOM'S PICK-UP like a Dota team: only to save the game or to join a steal window, 12 s+ of nap left.</summary>
        public void BotBuyback(int t, LunchSlot s, ILunchBody p)
        {
            int pid = s.Pid;
            if (NapUntil.Get(pid, 0.0) - Clock < 12.0 || Clock < Heroes!.Kid(pid).BbT || s.Wallet < BuybackCost(pid))
                return;
            int e = 1 - t;
            bool save = LunchState[t] == 1 || (WallsOpen(t) && KidsNear(e, At(t, HOME), 14.0) >= 2);
            bool go = (Push[t]?.On ?? false) && WallsOpen(e) && Edge(t, 4.0) >= WON_EDGE;
            if ((save || go) && Rng.Randf() < 0.5)
                Act(pid, 3, 0);
        }

        /// <summary>A lane target: an enemy toy in reach; a dying one first most of the time (the last hit).</summary>
        public ILunchBody? BotLaneTarget(int t, LunchSlot s, Vector3 pos)
        {
            double rng = Heroes!.AttackRange(s.Pid) + 2.5;
            double dmg = Heroes.AttackDmg(s.Pid);
            ILunchBody? best = null;
            double bs = 1e9;
            bool lastHit = Rng.Randf() < 0.7;
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t || o.Camp != null || !o.B.Valid || ((o.U.Fly ?? 0.0) >= 2.0 && !Heroes.HeroOf(s.Pid).Ranged))
                    continue;
                double dd = o.B.Position.DistanceTo(pos);
                if (dd > rng)
                    continue;
                double score = dd;
                if (lastHit && o.Hp <= dmg)
                    score -= 50.0;
                if (score < bs)
                {
                    bs = score;
                    best = o.B;
                }
            }
            if (best == null)
            {
                best = TargetAtAim(t, pos, new Vector3((float)F(t), 0, 0), Heroes.AttackRange(s.Pid) + 1.5, 180.0);
                if (best != null && best.IsPlayer)
                    best = null;
            }
            return best;
        }

        /// <summary>Shopping at home: the next thing on the build list, if the wallet covers it.</summary>
        public void BotShop(int t, LunchSlot s, LunchBrain br)
        {
            if (Clock < (br.ShopT ?? 0.0))
                return;
            br.ShopT = Clock + Rng.RandfRange(1.0, 3.0);
            var d = Heroes!.Kid(s.Pid);
            string hid = Heroes.HeroOf(s.Pid).Id;
            bool fed = EnemyFed(t, s.Pid);
            for (int k = 0; k < 4; k++)
            {
                var step = LunchItems.BotStep(d.Items, hid, s.Wallet, fed);
                if (step.Action == "")
                    return;
                if (step.Action == "sell")
                {
                    if (Act(s.Pid, 5, step.Slot) != "")
                        return;
                }
                else if (Act(s.Pid, 4, LunchItems.Idx(step.Key)) != "")
                    return;
            }
        }

        /// <summary>A fed enemy: a kid of the other team 4+ KOs ahead of their naps, or 3+ levels above this bot.</summary>
        public bool EnemyFed(int t, int pid)
        {
            int myLv = Heroes!.Kid(pid).Lv;
            foreach (var sl in Slots[1 - t])
            {
                var d = Heroes.Kid(sl.Pid);
                if (d.Kills - d.Deaths >= 4 || d.Lv >= myLv + 3)
                    return true;
            }
            return false;
        }

        /// <summary>A send: the best unlocked one it can afford, on the lane where its team's front is furthest; it walks
        /// to that chest and presses the button.</summary>
        public bool BotSend(int t, LunchSlot s, LunchBrain br)
        {
            br.SendT = Clock + (s.Wallet > 450.0 ? 3.5 : Rng.RandfRange(15.0, 35.0));
            double keep = LunchItems.BotNext(Heroes!.Kid(s.Pid).Items, Heroes.HeroOf(s.Pid).Id, EnemyFed(t, s.Pid)) != "" ? 100.0 : 0.0;
            if (Rng.Randf() < 0.35)
                keep = 20.0;
            int lane = FrontX(t, 0) * F(t) >= FrontX(t, 1) * F(t) ? 0 : 1;
            int best = -1;
            for (int i = SENDS.Length - 1; i >= 0; i--)
            {
                if (i < SENDS.Length - 1 && Clock > 840.0 && s.Wallet < 600.0)
                    continue;
                if (SendWhy(t, lane, i, s.Pid) == "" && s.Wallet >= SENDS[i].Cost + keep)
                {
                    best = i;
                    break;
                }
            }
            if (best < 0)
                return false;
            string key = $"m|send.{t}.{lane}.{best}";
            br.Do = "press";
            br.Key = key;
            br.PressUntil = Clock + 25.0;
            br.Goal = E.ButtonSpot(key, 1.0);
            return true;
        }

        public int KidsNear(int team, Vector3 pos, double r)
        {
            int n = 0;
            foreach (var q in E.Players())
                if (Teams.Get(q.PeerId, -1) == team && q.Knocked <= 0.0 && Near2(q.Position, pos, r))
                    n += 1;
            return n;
        }

        public bool TruckUp() => Camps.Count > 0 && Camps[Camps.Count - 1].Ids.Count > 0;

        public ILunchBody? CampFor(int t, Vector3 pos, double r)
        {
            foreach (var c in Camps)
            {
                if (c.Side == t && c.Ids.Count > 0 && Near2(c.Pos, pos, r))
                    foreach (int id in c.Ids)
                        if (Toys.TryGetValue(id, out var o))
                            return o.B;
            }
            return null;
        }

        public bool IsWes(int pid) => HeroOfPid(pid) == LunchHeroes.HeroIdx("wes");

        public int KidsUp(int t)
        {
            int n = 0;
            foreach (var s in Slots[t])
                if (E.PlayerByPeer(s.Pid) != null && !Napping(s.Pid))
                    n += 1;
            return n;
        }
    }
}
