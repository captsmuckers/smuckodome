using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 1975-2099 + 2515-2536 (P4-LW-17): the hero summons and ground effects (BEA's turrets, golem
    /// and rally, KEV's fort, BO's float), the zones' ticks (slows, damage, tosses, ally haste) and later().</summary>
    public sealed partial class LunchRules
    {
        /// <summary>BEA's BLOCK TURRET: the oldest goes past the cap.</summary>
        public void Turret(int t, Vector3 spot, double dps, int pid, int most)
        {
            var mine = new List<int>();
            foreach (var kv in Toys)
                if (kv.Value.Owner == pid && kv.Value.U.Turret)
                    mine.Add(kv.Key);
            while (mine.Count >= most)
            {
                int oldest = mine[0];
                mine.RemoveAt(0);
                KillToy(oldest, -1, 0, false);
            }
            SpawnToy(t, 0, TURRET, spot, pid, -1, new LunchToyExtra { Until = Clock + 20.0, Dmg = dps, Force = true });
            E.Fx("poof", spot + GdVec.Up * 0.5f, 1.2);
        }

        /// <summary>BEA's BIG BLOCK BUDDY: a BRICK GOLEM on her side walks down the nearest lane.</summary>
        public void Golem(int t, Vector3 pos, double hp, double secs, int pid)
        {
            int lane = Math.Abs(pos.Z - ALLEY_Z) > Math.Abs(pos.Z) ? 0 : 1;
            int id = SpawnToy(t, 0, UNITS[0][3], pos + At(t, new Vector2(-1.5f, 0)) - At(t, Vector2.Zero), pid, lane,
                new LunchToyExtra { Until = Clock + secs, Hp = hp, Force = true });
            if (Toys.TryGetValue(id, out var d))
            {
                int best = 0;
                double bd = 1e9;
                for (int i = 0; i < d.Pts.Count; i++)
                {
                    double dd = d.Pts[i].DistanceTo(pos);
                    if (dd < bd)
                    {
                        bd = dd;
                        best = i;
                    }
                }
                d.Wp = best;
            }
            E.Fx("boom", pos, 1.5);
        }

        /// <summary>BEA's RALLY: her team's toys near her get faster and hit harder.</summary>
        public void Rally(int t, Vector3 pos, double r, double add, double secs)
        {
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t && o.B.Valid && o.B.Position.DistanceTo(pos) < r)
                {
                    o.Rally = add;
                    o.RallyT = Clock + secs;
                }
            }
        }

        /// <summary>KEV's FORT TIME: 4 cardboard panels in a ring round the spot, for secs.</summary>
        public void Fort(int t, Vector3 spot, double secs, int pid)
        {
            for (int k = 0; k < 4; k++)
            {
                double a = 2.0 * Math.PI * k / 4.0 + Math.PI * 0.25;
                var at = spot + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * 2.0f;
                int id = E.SpawnFortPanel(t, at + GdVec.Up * 0.9f, -a + Math.PI * 0.5);
                Later(secs, () => E.Despawn(id));
            }
            E.Fx("boom", spot, 1.2);
        }

        /// <summary>BO's bubbles: a kid floats up, helpless.</summary>
        public void FloatKid(ILunchBody? q, double secs, int byTeam, int byPid)
        {
            if (q == null || !q.Valid || Teams.Get(q.PeerId, -1) != 1 - byTeam || (q.Knocked > 0.0 && Napping(q.PeerId)))
                return;
            q.Knock(secs);
            var d = Heroes!.Kid(q.PeerId);
            d.FloatT = Clock + secs;
            q.ApplyImpulse(GdVec.Up * 5.0f * q.Mass);
            E.Fx("splash", q.Position + GdVec.Up, 1.0);
            E.ZoneFx(q.Position, 0.9, secs, "bubble");
            Heroes.Mitigate(q.PeerId, 0.0, byPid);
        }

        public void AddZone(LunchZone z)
        {
            z.Next = Clock;
            Zones.Add(z);
            E.ZoneFx(z.Pos, z.R, z.Until - Clock, z.Kind);
        }

        public void ZonesTick(double dt)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var z = Zones[i];
                if (Clock > z.Until)
                {
                    Zones.RemoveAt(i);
                    continue;
                }
                int t = z.T;
                bool tick = Clock >= z.Next;
                if (tick)
                    z.Next = Clock + 0.5;
                foreach (int id in Toys.Keys())
                {
                    if (!Toys.TryGetValue(id, out var o) || o.T == t || !o.B.Valid || !Near2(o.B.Position, z.Pos, z.R))
                        continue;
                    if (o.U.Fly != null && z.Ground == true)
                        continue;
                    if (z.Slow != null)
                        o.GluedUntil = Clock + 0.3;
                    if (tick)
                    {
                        HitFlags = LunchHeroes.HF_ABIL;
                        HurtToy(id, z.Dps * 0.5, t, z.By);
                        HitFlags = 0;
                        if (z.Toss == true && Toys.Has(id))
                            o.B.ApplyImpulse(GdVec.Up * 3.0f * Math.Min(o.B.Mass, 20.0f));
                    }
                }
                foreach (var q in E.Players())
                {
                    if (!Near2(q.Position, z.Pos, z.R))
                        continue;
                    int qt = Teams.Get(q.PeerId, -1);
                    if (qt == t && z.AllyHaste != null)
                        Heroes!.Haste(q.PeerId, z.AllyHaste.Value, 0.3);
                    if (qt != 1 - t)
                        continue;
                    if (z.Slow != null)
                        Heroes!.Slow(q.PeerId, z.Slow.Value, 0.3);
                    if (tick)
                    {
                        HitFlags = LunchHeroes.HF_ABIL;
                        HurtKid(q, z.Dps * 0.5, t, z.By);
                        HitFlags = 0;
                        if (z.Toss == true)
                            q.ApplyImpulse(GdVec.Up * 4.0f * q.Mass);
                    }
                }
            }
            if (Zones.Count > 0)
            {
                bool any = false;
                foreach (var z in Zones)
                    if (z.Kind == "volcano")
                        any = true;
                if (any && GdMath.FMod(Clock, 0.5) < dt)
                {
                    foreach (var z in Zones)
                    {
                        if (z.Kind != "volcano")
                            continue;
                        double rx = Rng.RandfRange(-1.0, 1.0);
                        double rz = Rng.RandfRange(-1.0, 1.0);
                        E.Fx("fire", z.Pos + new Vector3((float)rx, 0.3f, (float)rz), 1.0);
                    }
                }
            }
        }

        /// <summary>Run f after secs (server clock), with the hit flags of what made it.</summary>
        public void Later(double secs, Action f) => Laters.Add((Clock + secs, f, HitFlags));

        public void LaterTick()
        {
            if (Laters.Count == 0)
                return;
            var due = new List<(double At, Action Fn, int Flags)>();
            for (int i = Laters.Count - 1; i >= 0; i--)
            {
                if (Clock >= Laters[i].At)
                {
                    due.Add(Laters[i]);
                    Laters.RemoveAt(i);
                }
            }
            foreach (var l in due)
            {
                HitFlags = l.Flags;
                l.Fn();
                HitFlags = 0;
            }
        }
    }
}
