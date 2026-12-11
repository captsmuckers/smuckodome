using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 1424-1545 (LW-14 / LW-30, the pure half of the toys' steering, GameDev 2026-12-11): every toy
    /// each frame. Expiry, the fliers' hover force, the kiddie pool, being held, stuns, the healing teddy, the magnet tank,
    /// the attack / look-around timers, turrets, the walk (lane points, the sandbox, glue, rally, SUGAR RUSH), facing,
    /// hops and getting unstuck. The forces, impulses and yaw rate go to the bodies / engine; Unity applies them.</summary>
    public sealed partial class LunchRules
    {
        // WOOF WES's pets and the jungle camps (LW-21 / 22) fill these.
        partial void CampTick(int id, LunchToy d, double dt);
        partial void PetTick(int id, LunchToy d, double dt);

        public void ToysTick(double dt)
        {
            foreach (int id in Toys.Keys())
            {
                if (!Toys.TryGetValue(id, out var d))
                    continue;
                var e = d.B;
                if (!e.Valid)
                {
                    Toys.Remove(id);
                    Supply[d.T] = Math.Max(0, Supply[d.T] - 1);
                    continue;
                }
                var u = d.U;
                int t = d.T;
                if (d.Until > 0.0 && Clock >= d.Until)
                {
                    KillToy(id, -1, 0, false);
                    continue;
                }
                if (d.Camp != null)
                {
                    CampTick(id, d, dt);
                    continue;
                }
                Vector3 pos = e.Position;
                var hv = new Vector3(e.Velocity.X, 0, e.Velocity.Z);
                // Fliers hover at their height.
                if (u.Fly != null)
                    e.ApplyForce(new Vector3(0, (float)((u.Fly.Value - pos.Y) * 30.0 - e.Velocity.Y * 6.0), 0) * e.Mass);
                // Kiddie pool: soaks soft toys, shorts robots.
                if (Near2(pos, new Vector3(POOL.X, 0, POOL.Y), POOL_R) && pos.Y < 1.5)
                {
                    double soak = u.Arm == "elec" ? 25.0 : (u.Arm == "soft" ? 10.0 : 3.0);
                    if (HurtToy(id, soak * dt, -1))
                        continue;
                }
                // Held by kids: it dangles if they can lift it (about 40 kg a kid), never a boss.
                int gr = E.Grabbers(e.Eid);
                if (gr > 0 && !u.Boss && u.Mass <= 40.0 * gr)
                    continue;
                if (d.StunUntil != null && d.StunUntil.Value > Clock)
                {
                    e.Velocity = new Vector3(0, e.Velocity.Y, 0);
                    continue;
                }
                if (d.Pet)
                {
                    PetTick(id, d, dt);
                    continue;
                }
                // Healing teddy.
                if (u.Heal != null)
                {
                    HealToys(t, pos, 4.0, u.Heal.Value * dt);
                    foreach (var p in E.Players())
                        if (Teams.Get(p.PeerId, -1) == t && p.Position.DistanceTo(pos) < 4.0)
                            Heroes!.Heal(p.PeerId, u.Heal.Value * 0.6 * dt);
                }
                // Magnet tank: drags enemy toys (and a dropped lunch box) in.
                if (u.Magnet)
                {
                    foreach (var kv in Toys)
                    {
                        var o = kv.Value;
                        if (o.T != t && o.B.Valid && !o.U.Turret)
                        {
                            Vector3 to0 = pos - o.B.Position;
                            if (to0.LengthGd() < 6.0 && to0.LengthGd() > 1.2)
                                o.B.ApplyForce(new Vector3(to0.X, 0, to0.Z).Normalized() * 6.0f * o.B.Mass);
                        }
                    }
                    var lb = Lunch[1 - t];
                    if (LunchState[1 - t] == 2 && lb != null && lb.Valid && lb.Position.DistanceTo(pos) < 6.0)
                    {
                        Vector3 to2 = pos - lb.Position;
                        lb.ApplyForce(new Vector3(to2.X, 0, to2.Z).Normalized() * 8.0f * lb.Mass);
                    }
                }
                d.Cd -= dt;
                d.Re -= dt;
                // Look around on a timer (or at once when the current target is gone). (A freed target is == null in
                // Godot 4: it doesn't trigger the look-around; the walk below drops it.)
                if (d.Re <= 0.0 || (d.Tgt != null && d.Tgt.Valid && !ValidTarget(d, d.Tgt)))
                {
                    d.Re = Rng.RandfRange(0.3, 0.5);
                    d.Tgt = PickTarget(d, pos);
                }
                var tgt = d.Tgt;
                double rally = Clock < (d.RallyT ?? 0.0) ? d.Rally ?? 0.0 : 0.0;
                if (u.Turret)
                {
                    if (ValidTarget(d, tgt) && Near2(pos, tgt!.Position, u.Rng + RadiusOf(tgt)) && d.Cd <= 0.0)
                    {
                        d.Cd = u.Cd;
                        double dmg = (d.Dmg ?? 20.0) * u.Cd;
                        if (!tgt.IsPlayer && !tgt.IsToy)
                            dmg *= 2.0;
                        E.ShotFx(pos + GdVec.Up * 0.6f, tgt.Position + GdVec.Up * 0.3f, 0.15, "block");
                        Deal(tgt, dmg, t, d.Owner, pos, null);
                    }
                    continue;
                }
                Vector3 goal;
                double spd = u.Spd * (1.0 + rally) * (d.Sugar ? RUSH_SPD : 1.0);
                if (Math.Abs(pos.X) < SANDBOX.X && Math.Abs(pos.Z) < SANDBOX.Y && u.Fly == null)
                    spd *= 0.5;
                if (d.GluedUntil != null && d.GluedUntil.Value > Clock)
                    spd *= 0.45;
                bool stop = false;
                if (ValidTarget(d, tgt))
                {
                    goal = tgt!.Position;
                    double reach = u.Rng + (tgt.IsPlayer ? 0.5 : RadiusOf(tgt));
                    if (Near2(pos, goal, reach) && Math.Abs(goal.Y - pos.Y) < 2.5 + (u.Fly ?? 0.0))
                    {
                        stop = true;
                        if (d.Cd <= 0.0)
                        {
                            d.Cd = u.Cd;
                            ToyAttack(id, d, tgt, 1.0 + rally);
                            if (!Toys.Has(id))
                                continue;
                        }
                    }
                }
                else
                {
                    d.Tgt = null;
                    var pts = d.Pts;
                    while (d.Wp < pts.Count && Near2(pos, pts[d.Wp], 2.5))
                        d.Wp += 1;
                    goal = d.Wp < pts.Count ? pts[d.Wp] : At(1 - t, HOME);
                }
                var to = new Vector3(goal.X - pos.X, 0, goal.Z - pos.Z);
                Vector3 want = stop || to.LengthGd() < 0.3 ? Vector3.Zero : to.Normalized() * (float)spd;
                e.ApplyForce((want - hv) * 8.0f * e.Mass);
                // Face where it walks.
                Vector3 fwd = E.EntityForward(e.Eid);
                fwd.Y = 0f;
                if (to.LengthGd() > 0.2 && fwd.LengthGd() > 0.1)
                    E.SetYawRate(e.Eid, GdMath.Clamp(fwd.Normalized().SignedAngleTo(to.Normalized(), GdVec.Up) * 4.0, -4.0, 4.0));
                // Stuck on a fence or a pile of toys: hop.
                d.Hop -= dt;
                if (u.Hop && d.Hop <= 0.0 && !stop)
                {
                    d.Hop = Rng.RandfRange(1.2, 2.0);
                    e.ApplyImpulse(GdVec.Up * 4.5f * e.Mass);
                }
                if (!stop && want.LengthGd() > 0.5 && hv.LengthGd() < 0.3)
                {
                    d.Stuck += dt;
                    if (d.Stuck > 1.5)
                    {
                        d.Stuck = 0.0;
                        var side = new Vector3(-to.Z, 0, to.X).Normalized() * (Rng.Randf() < 0.5 ? 1.0f : -1.0f);
                        e.ApplyImpulse((GdVec.Up * 3.5f + side * 2.0f) * e.Mass);
                    }
                }
                else
                    d.Stuck = Math.Max(0.0, d.Stuck - dt);
            }
        }
    }
}
