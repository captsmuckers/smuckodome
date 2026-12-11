using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1241-1247 _progress: how far pest d still has to go (smaller = nearer the door).</summary>
        public static double Progress(LtwPest d, LtwLane l)
        {
            if (LtwTables.Creeps[d.K].Fly)
                return (LtwTables.DoorZ - d.Z) * 0.8;
            int c = LtwGrid.CellAt(d.X, d.Z);
            if (c < 0)
                return d.Z < 0.0 ? 999.0 : 0.0;
            return !float.IsPositiveInfinity(l.Dist[c]) ? l.Dist[c] : 0.0;
        }

        /// <summary>line_tower_wars.gd:1196-1238 _creeps_tick: timers, poison, stun, and every pest walks one step.</summary>
        public static void CreepsTick(LtwMatch m, double dt)
        {
            foreach (int id in m.Creeps.Keys())
            {
                if (!m.Creeps.Has(id))
                    continue;
                LtwPest d = m.Creeps[id];
                LtwLane l = m.Lanes[d.Lane];
                LtwCreepKind cd = LtwTables.Creeps[d.K];
                d.SlowT -= dt;
                d.Hop = Math.Max(0.0, d.Hop - dt);
                d.Imm = Math.Max(0.0, d.Imm - dt);
                d.AmpT -= dt;
                d.StunImm -= dt;
                if (d.DotT > 0.0)   // poison / burn (race specials)
                {
                    d.DotT -= dt;
                    Hurt(m, id, d.Dot * dt, d.DotBy);
                    if (!m.Creeps.Has(id))
                        continue;
                }
                if (d.StunT > 0.0)   // stunned: stands still
                {
                    d.StunT -= dt;
                    continue;
                }
                double spd = cd.Spd * (d.SlowT > 0.0 ? 1.0 - d.Slow : 1.0);
                Vector2 door = new Vector2(0, (float)(LtwTables.DoorZ + 1.0));
                Vector2 tgt;
                if (cd.Fly)
                    tgt = door;
                else
                {
                    int c = LtwGrid.CellAt(d.X, d.Z);
                    if (c < 0)
                        tgt = d.Z < 0.0 ? LtwGrid.CellCenter(LtwGrid.Entry) : door;
                    else if (c == LtwGrid.Exit || l.Nxt[c] < 0)
                        tgt = door;
                    else
                        tgt = LtwGrid.CellCenter(l.Nxt[c]);
                }
                Vector2 pos = new Vector2((float)d.X, (float)d.Z);
                Vector2 to = tgt - pos;
                double step = spd * dt;
                if (to.LengthGd() <= step)
                    pos = tgt;
                else
                    pos += to.Normalized() * (float)step;
                d.X = pos.X;
                d.Z = pos.Y;
                if (d.Z >= LtwTables.DoorZ)
                    Leak(m, id);
            }
        }
    }
}