using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 832-1088 (P4-LW-12): the clubhouse (wall pieces: damage, breaking, repairs) and the lunch
    /// (steals, carrying, drops, the way home, the score). The pieces' and lunch box's look is the engine's.</summary>
    public sealed partial class LunchRules
    {
        partial void BuildClubhouse(int t)
        {
            var lay = WallLayout();
            for (int i = 0; i < lay.Count; i++)
            {
                var l = lay[i];
                var pos = At(t, l.Pos, 1.1);
                Pieces[t].Add(new LunchPiece { Pos = pos, Size = l.Size, Eid = 0, Hp = PIECE_HP, Max = PIECE_HP, On = true, Door = l.Door });
                SpawnPiece(t, i);
            }
        }

        void SpawnPiece(int t, int i)
        {
            var pc = Pieces[t][i];
            int eid = E.SpawnPiece(t, i, pc.Pos, pc.Size, pc.Door);
            pc.Eid = eid;
            PieceOf[eid] = (t, i);
        }

        public int PiecesUp(int t)
        {
            int n = 0;
            foreach (var pc in Pieces[t])
                if (pc.On)
                    n += 1;
            return n;
        }

        public static int HpState(double hp, double mx)
        {
            if (hp >= mx - 0.5)
                return 0;
            return (int)GdMath.ClampI(1 + (long)((1.0 - hp / mx) * 4.0), 1, 4);
        }

        /// <summary>Clubhouse walls (and the roof sprinkler) can be hurt once one of the team's lanes is broken.</summary>
        public bool WallsOpen(int t) => LaneBroken(t, 0) || LaneBroken(t, 1);

        public bool LaneBroken(int t, int lane)
        {
            for (int i = 0; i < 4; i++)
                if (TOWERS[i].Lane == lane && Towers[t][i] != null)
                    return false;
            return true;
        }

        public void DamagePiece(int t, int i, double dmg, int byTeam, int byPid = 0)
        {
            var pc = Pieces[t][i];
            if (!pc.On || !WallsOpen(t))
                return;
            if (Recess)
                dmg *= 1.5;
            pc.Hp -= dmg;
            var e = E.Entity(pc.Eid);
            if (e == null || !e.Valid)
                return;
            int st = HpState(pc.Hp, pc.Max);
            E.SetState(pc.Eid, st);
            if (pc.Hp > 0.0)
            {
                if (SndOk($"wall|{t}|{i}", 0.22))
                    E.Sfx(st >= 3 ? "lw_wall_crack" : "lw_wall_hit", e.Position, 0.9 + 0.1 * st, 1.0 - 0.04 * st, -1, 0);
                if (SndOk($"alert|{t}|club", 8.0))
                    E.TeamCue(t, "lw_alert", 0.7);
            }
            if (pc.Hp <= 0.0)
            {
                pc.On = false;
                pc.Hp = 0.0;
                E.SetState(pc.Eid, 0);
                E.Loosen(pc.Eid);
                Vector3 o = e.Position - At(t, HOME, 1.1);
                o.Y = 0f;
                e.ApplyImpulse((o.Normalized() * 3.5f + GdVec.Up * 2.5f) * e.Mass);
                E.Fx("poof", e.Position, 1.2);
                E.Sfx("lw_wall_break", e.Position, 1.3, 1.0, -1, 0);
                WallsTorn[byTeam] += 1;
                foreach (var s in Slots[byTeam])
                    Earn(s, 30.0);
                Feed("wall", byPid, -1, byTeam);
            }
        }

        /// <summary>A team's loose wall, carried near any gap in its own clubhouse, snaps back in at 50% HP.</summary>
        public void RepairTick()
        {
            foreach (int eid in PieceOf.Keys())
            {
                if (!PieceOf.TryGetValue(eid, out var info))
                    continue;
                var e = E.Entity(eid);
                int t = info.T;
                var pc = Pieces[t][info.I];
                if (pc.On || e == null || !e.Valid)
                    continue;
                int holder = 0;
                foreach (var p in E.Players())
                    if (p.GrabEid == eid && Teams.Get(p.PeerId, -1) == t)
                        holder = p.PeerId;
                if (holder == 0)
                    continue;
                int best = -1;
                double bd = 2.0;
                for (int j = 0; j < Pieces[t].Count; j++)
                {
                    var q = Pieces[t][j];
                    if (q.On)
                        continue;
                    double d = new Vector2(e.Position.X - q.Pos.X, e.Position.Z - q.Pos.Z).LengthGd();
                    if (d < bd)
                    {
                        bd = d;
                        best = j;
                    }
                }
                if (best < 0)
                    continue;
                bool contested = false;
                foreach (var p in E.Players())
                    if (Teams.Get(p.PeerId, -1) == 1 - t && !Napping(p.PeerId) && Near2(p.Position, Pieces[t][best].Pos, 6.0))
                        contested = true;
                if (contested)
                    continue;
                foreach (var p in E.Players())
                    if (p.GrabEid == eid)
                        E.Release(p);
                var qb = Pieces[t][best];
                if (info.I != best)
                {
                    int other = qb.Eid;
                    Pieces[t][info.I].Eid = other;
                    if (PieceOf.Has(other))
                        PieceOf[other] = (t, info.I);
                }
                PieceOf.Remove(eid);
                E.Despawn(eid);
                qb.Max = PIECE_HP;
                qb.Hp = qb.Max * 0.5;
                qb.On = true;
                SpawnPiece(t, best);
                var ne = E.Entity(qb.Eid);
                if (ne != null)
                    E.SetState(qb.Eid, HpState(qb.Hp, qb.Max));
                Repairs[holder] = Repairs.Get(holder, 0) + 1;
                E.Fx("tape", qb.Pos, 1.2);
            }
        }

        partial void SpawnLunch(int t)
        {
            int eid = E.SpawnLunch(t, At(t, HOME, 1.1));
            Lunch[t] = E.Entity(eid);
        }

        public void LunchHome(int t)
        {
            var e = Lunch[t]!;
            if (LunchState[t] != 0)
            {
                E.TeamCue(t, "lw_saved", 0.8);
                E.TeamCue(1 - t, "lw_denied", 0.7);
            }
            foreach (var p in E.Players())
                if (p.GrabEid == e.Eid)
                    E.Release(p);
            E.ResetProp(e.Eid, At(t, HOME, 1.1));
            LunchState[t] = 0;
            E.SetState(e.Eid, 0);
            LunchCarriers[t] = new List<int>();
        }

        /// <summary>The team whose lunch this kid holds (the "lunch" meta of its grab target), 0 if it holds none.</summary>
        int LunchTeamOf(int eid)
        {
            for (int t = 0; t < 2; t++)
                if (eid != 0 && Lunch[t] != null && Lunch[t]!.Valid && Lunch[t]!.Eid == eid)
                    return t;
            return -1;
        }

        /// <summary>The lunch carrier's speed: x0.9 with the clubhouse whole, up to x1/0.7 with all 12 pieces gone; SUDDEN
        /// RECESS: at least x1.0.</summary>
        public double CarryMul(ILunchBody p)
        {
            int t = Math.Max(0, LunchTeamOf(p.GrabEid));
            double torn = 1.0 - PiecesUp(t) / Math.Max(1.0, Pieces[t].Count);
            double mul = LunchHeroes.CARRY_SPEED + (1.0 / 0.7 - LunchHeroes.CARRY_SPEED) * torn;
            return Recess ? Math.Max(mul, LunchHeroes.CARRY_RECESS) : mul;
        }

        public bool CarryingLunch(ILunchBody p) => LunchTeamOf(p.GrabEid) >= 0;

        public void LunchTick(double dt)
        {
            for (int t = 0; t < 2; t++)
            {
                var e = Lunch[t];
                if (e == null || !e.Valid)
                {
                    SpawnLunch(t);
                    continue;
                }
                var holders = new List<ILunchBody>();
                int ownTouch = 0;
                foreach (var p in E.Players())
                {
                    int pt = Teams.Get(p.PeerId, -1);
                    if (p.GrabEid == e.Eid)
                    {
                        if (pt == t)
                            ownTouch = p.PeerId;
                        else
                            holders.Add(p);
                    }
                }
                Vector3 pos = e.Position;
                var home = At(t, HOME, 1.1);
                if (ownTouch != 0)
                {
                    if (LunchState[t] != 0)
                        Returns[ownTouch] = Returns.Get(ownTouch, 0) + 1;
                    LunchHome(t);
                    continue;
                }
                if (holders.Count > 0)
                {
                    if (LunchState[t] != 1)
                    {
                        StealTries[1 - t] += 1;
                        if (FirstStealT < 0.0)
                            FirstStealT = Clock;
                        Feed("alarm", holders[0].PeerId, -1, 1 - t);
                        E.Fx("boom", At(t, HOME + new Vector2((float)(-CLUB - 0.25), (float)(CLUB + 0.25)), 3.2), 0.6);
                    }
                    LunchState[t] = 1;
                    E.SetState(e.Eid, 1);
                    var ids = new List<int>();
                    foreach (var p in holders)
                    {
                        ids.Add(p.PeerId);
                        var hv = new Vector3(p.Velocity.X, 0, p.Velocity.Z);
                        p.ApplyForce(-hv * (holders.Count == 1 ? 1.6f : 0.5f) * p.Mass);
                    }
                    LunchCarriers[t] = ids;
                }
                else if (LunchState[t] == 1)
                {
                    LunchState[t] = 2;
                    E.SetState(e.Eid, 2);
                    LunchDropT[t] = 0.0;
                    foreach (int pid in LunchCarriers[t])
                        Drops[pid] = Drops.Get(pid, 0) + 1;
                }
                // Scored? Their lunch on our picnic blanket.
                int u = 1 - t;
                if (LunchState[t] != 0 && Near2(pos, At(u, TABLE), 2.0) && pos.Y < 3.0)
                {
                    Winner = u;
                    ThiefPid = LunchCarriers[t].Count > 0 ? LunchCarriers[t][0] : 0;
                    WinText = $"{TEAM_NAMES[u]} stole {TEAM_NAMES[t]}'s lunch!" + (ThiefPid != 0 ? $" ({PnameOf(ThiefPid)} carried it home)" : "");
                    E.Announce(WinText, true);
                    continue;
                }
                if (LunchState[t] == 2)
                {
                    LunchDropT[t] += dt;
                    foreach (var p in E.Players())
                    {
                        if (Teams.Get(p.PeerId, -1) == t && p.Knocked <= 0.0 && p.Position.DistanceTo(pos) < 1.5)
                        {
                            Returns[p.PeerId] = Returns.Get(p.PeerId, 0) + 1;
                            LunchHome(t);
                            break;
                        }
                    }
                    if (LunchState[t] == 2 && LunchDropT[t] > (Recess ? LUNCH_BACK_LATE : LUNCH_BACK))
                        LunchHome(t);
                }
                else if (LunchState[t] == 0 && pos.DistanceTo(home) > 1.5 && E.Grabbers(e.Eid) == 0)
                    E.ResetProp(e.Eid, home);
            }
        }
    }
}
