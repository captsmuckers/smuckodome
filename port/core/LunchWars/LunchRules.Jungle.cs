using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 6593-6800 (P4-LW-22): the jungle. GARDEN GNOMES and a WASP NEST in each back yard, the ICE
    /// CREAM TRUCK in the playground: neutral toys (team 2) that come up on timers, get angry at whoever hurts them (the
    /// whole camp), fight kids and pets near home, reset when left alone, and pay out when cleared (LEMONADE, SUGAR RUSH).
    /// truck_up / _camp_for live in LunchRules.BotPlan.cs (the bots read them).</summary>
    public sealed partial class LunchRules
    {
        public const double CAMP_FIRST = 120.0;
        public const double TRUCK_FIRST = 480.0;
        public const double TRUCK_BACK = 300.0;
        public static readonly Vector2 TRUCK_POS = new Vector2(0.0f, -8.9f);
        public static readonly LunchUnit GNOME = new LunchUnit { Name = "Garden Gnome", Hp = 120, Dmg = 10, Atk = "bonk", Arm = "hard", Spd = 2.6, Rng = 1.2, Cd = 1.0, Mass = 12,
            Size = new Vector3(0.45f, 0.7f, 0.45f), Sup = 0, Gold = 10, Xp = 20 };
        public static readonly LunchUnit BIG_GNOME = new LunchUnit { Name = "Garden Gnome KING", Hp = 300, Dmg = 18, Atk = "bonk", Arm = "hard", Spd = 2.2, Rng = 1.4, Cd = 1.1, Mass = 25,
            Size = new Vector3(0.7f, 1.1f, 0.7f), Sup = 0, Gold = 25, Xp = 50 };
        public static readonly LunchUnit NEST = new LunchUnit { Name = "Wasp Nest", Hp = 400, Dmg = 6, Atk = "pop", Arm = "soft", Spd = 0.0, Rng = 3.0, Cd = 1.0, Mass = 20,
            Size = new Vector3(0.9f, 1.1f, 0.9f), Sup = 0, Gold = 40, Xp = 80, Still = true };
        public static readonly LunchUnit TRUCK = new LunchUnit { Name = "ICE CREAM TRUCK", Hp = 3000, Dmg = 60, Atk = "smash", Arm = "hard", Spd = 0.0, Rng = 3.0, Cd = 4.0, Mass = 200,
            Size = new Vector3(3.2f, 1.7f, 1.6f), Sup = 0, Gold = 0, Xp = 0, Still = true };

        partial void CampsSetup()
        {
            for (int side = 0; side < 2; side++)
            {
                Camps.Add(new LunchCamp { Kind = "gnomes", Side = side, Pos = At(side, new Vector2(22.5f, -9.8f)), Back = CAMP_FIRST, Killer = -1 });
                Camps.Add(new LunchCamp { Kind = "wasps", Side = side, Pos = At(side, new Vector2(10.0f, -11.8f)), Back = CAMP_FIRST, Killer = -1 });
            }
            Camps.Add(new LunchCamp { Kind = "truck", Side = -1, Pos = new Vector3(TRUCK_POS.X, 0, TRUCK_POS.Y), Back = TRUCK_FIRST, Killer = -1 });
        }

        int SpawnCampToy(int ci, LunchUnit u, Vector3 at)
        {
            int eid = E.SpawnCampToy(ci, u, new Vector3(at.X, (float)(u.Size.Y * 0.5 + 0.05), at.Z));
            Toys[eid] = new LunchToy
            {
                B = E.Entity(eid)!, T = 2, Look = -1, U = u, Hp = u.Hp, Max = u.Hp, Lane = -1, Dmul = 1.0, Wp = 0, Pts = new List<Vector3>(), Cd = 0.5,
                Tgt = null, Re = 0.0, Owner = 0, Stuck = 0.0, Hop = 0.0, Sent = false, Until = 0.0, Force = null, ForceT = 0.0,
                Camp = ci, Home = new Vector3(at.X, 0, at.Z), AngryT = 0.0,
            };
            return eid;
        }

        public void CampsTick(double dt)
        {
            if (Camps.Count == 0 || Quiet)
                return;
            for (int ci = 0; ci < Camps.Count; ci++)
            {
                var c = Camps[ci];
                var ids = c.Ids;
                for (int i = ids.Count - 1; i >= 0; i--)
                    if (!Toys.Has(ids[i]))
                        ids.RemoveAt(i);
                if (ids.Count == 0 && c.Back <= 0.0)
                    CampCleared(ci);
                if (ids.Count == 0 && c.Back > 0.0 && Clock >= c.Back)
                {
                    c.Back = 0.0;
                    c.Killer = -1;
                    Vector3 at = c.Pos;
                    switch (c.Kind)
                    {
                        case "gnomes":
                            ids.Add(SpawnCampToy(ci, GNOME, at + new Vector3(-0.9f, 0, 0.5f)));
                            ids.Add(SpawnCampToy(ci, GNOME, at + new Vector3(0.9f, 0, 0.5f)));
                            ids.Add(SpawnCampToy(ci, BIG_GNOME, at + new Vector3(0, 0, -0.6f)));
                            break;
                        case "wasps":
                            ids.Add(SpawnCampToy(ci, NEST, at));
                            break;
                        case "truck":
                            ids.Add(SpawnCampToy(ci, TRUCK, at));
                            E.Fx("tape", at + GdVec.Up * 2.0f, 2.0);
                            break;
                    }
                }
            }
        }

        /// <summary>A camp's last monster broke: the rewards and the respawn clock.</summary>
        void CampCleared(int ci)
        {
            var c = Camps[ci];
            int t = c.Killer;
            c.Back = Clock + (c.Kind == "gnomes" ? 60.0 : c.Kind == "wasps" ? 120.0 : TRUCK_BACK);
            if (t < 0 || t > 1)
                return;
            switch (c.Kind)
            {
                case "wasps":
                    foreach (var p in E.Players())
                        if (Teams.Get(p.PeerId, -1) == t && Near2(p.Position, c.Pos, 15.0))
                            Heroes!.Kid(p.PeerId).Buffs["lemon"] = Clock + 90.0;
                    break;
                case "truck":
                    RushUntil[t] = Clock + RUSH_T;
                    TruckN[t] += 1;
                    foreach (var s in Slots[t])
                    {
                        Earn(s, 60.0, c.Pos);
                        Heroes!.GiveXp(s.Pid, 150.0);
                        if (!Napping(s.Pid))
                            Heroes.Kid(s.Pid).Buffs["sugar"] = Clock + 120.0;
                    }
                    Feed("truck", 0, -1, t);
                    E.Fx("boom", c.Pos + GdVec.Up, 2.0);
                    break;
            }
        }

        partial void CampAggro(int ci, int byPid)
        {
            if (ci < 0 || ci >= Camps.Count)
                return;
            var c = Camps[ci];
            int tt = Teams.Get(byPid, -1);
            if (tt >= 0)
                c.Killer = tt;
            foreach (int id in c.Ids)
                if (Toys.TryGetValue(id, out var d))
                    d.AngryT = Clock + 5.0;
        }

        partial void CampTick(int id, LunchToy d, double dt)
        {
            var e = d.B;
            var u = d.U;
            Vector3 pos = e.Position;
            Vector3 home = d.Home!.Value;
            d.Cd -= dt;
            bool still = u.Still;
            bool angry = Clock < (d.AngryT ?? 0.0);
            if (!Near2(pos, home, 6.0) && !still)
            {
                angry = false;
                d.AngryT = 0.0;
            }
            if (!angry)
            {
                d.Hp = Math.Min(d.Max, d.Hp + d.Max * 0.2 * dt);
                E.SetState(e.Eid, HpState(d.Hp, d.Max));
                if (!still)
                {
                    var to0 = new Vector3(home.X - pos.X, 0, home.Z - pos.Z);
                    var hv0 = new Vector3(e.Velocity.X, 0, e.Velocity.Z);
                    Vector3 want0 = to0.LengthGd() > 0.4 ? to0.Normalized() * (float)u.Spd : Vector3.Zero;
                    e.ApplyForce((want0 - hv0) * 8.0f * e.Mass);
                }
                return;
            }
            // The nearest kid or pet near home.
            ILunchBody? best = null;
            double bd = 7.0;
            foreach (var q in E.Players())
            {
                if (Teams.Get(q.PeerId, -1) < 0 || q.Knocked > 0.0)
                    continue;
                double dd = q.Position.DistanceTo(pos);
                if (dd < bd && Near2(q.Position, home, 7.0))
                {
                    bd = dd;
                    best = q;
                }
            }
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.Pet && o.B.Valid)
                {
                    double dd2 = o.B.Position.DistanceTo(pos);
                    if (dd2 < bd && Near2(o.B.Position, home, 7.0))
                    {
                        bd = dd2;
                        best = o.B;
                    }
                }
            }
            if (best == null)
                return;
            if (still)
            {
                if (d.Cd <= 0.0 && bd <= u.Rng)
                {
                    d.Cd = u.Cd;
                    double r = u.Rng;
                    bool truck = u.Name == "ICE CREAM TRUCK";
                    if (truck)
                        E.Fx("boom", pos, 1.4);
                    else
                        E.Fx("splat", pos + GdVec.Up * 0.5f, 0.8);
                    foreach (var q in E.Players())
                    {
                        if (Teams.Get(q.PeerId, -1) >= 0 && Near2(q.Position, pos, r + 0.6))
                        {
                            if (truck)
                            {
                                Vector3 push = q.Position - pos;
                                push.Y = 0f;
                                q.ApplyImpulse((push.Normalized() * 5.0f + GdVec.Up * 3.0f) * q.Mass);
                            }
                            HurtKid(q, u.Dmg, 2, 0);
                        }
                    }
                    foreach (int oid in Toys.Keys())
                        if (Toys.TryGetValue(oid, out var o) && o.Pet && Near2(o.B.Position, pos, r + 0.6))
                            HurtToy(oid, u.Dmg, 2, 0);
                }
                return;
            }
            Vector3 goal = best.Position;
            double reach = u.Rng + (best.IsPlayer ? 0.5 : 0.4);
            bool stop = Near2(pos, goal, reach);
            if (stop && d.Cd <= 0.0)
            {
                d.Cd = u.Cd;
                Deal(best, u.Dmg, 2, 0, pos, null);
                if (!Toys.Has(id))
                    return;
            }
            var to = new Vector3(goal.X - pos.X, 0, goal.Z - pos.Z);
            var hv = new Vector3(e.Velocity.X, 0, e.Velocity.Z);
            Vector3 want = stop ? Vector3.Zero : to.Normalized() * (float)u.Spd;
            e.ApplyForce((want - hv) * 8.0f * e.Mass);
        }
    }
}
