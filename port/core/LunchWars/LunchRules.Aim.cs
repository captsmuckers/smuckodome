using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 2269-2400 (P4-LW-19): the targeting helpers the heroes use (enemies in a cone, the basic
    /// attack's target, the first in a line, toys near), the WALKIE-TALKIE's target and finished channels.</summary>
    public sealed partial class LunchRules
    {
        /// <summary>Enemy kids (awake, seen, not in their tent) and enemy toys within r of pos, inside a cone of half-angle
        /// deg round fwd (toys first).</summary>
        public List<ILunchBody> EnemiesIn(int t, Vector3 pos, Vector3 fwd, double r, double deg)
        {
            var o = new List<ILunchBody>();
            double cosv = Math.Cos(GdMath.DegToRad(deg));
            foreach (int id in Toys.Keys())
            {
                var x = Toys[id];
                if (x.T == t || !x.B.Valid)
                    continue;
                Vector3 to = x.B.Position - pos;
                if (Math.Abs(to.Y) > 2.5)
                    continue;
                to.Y = 0f;
                if (to.LengthGd() < r + RadiusOf(x.B) && (deg >= 180.0 || to.LengthGd() < 0.6 || fwd.Dot(to.Normalized()) >= cosv))
                    o.Add(x.B);
            }
            foreach (var q in E.Players())
            {
                if (Teams.Get(q.PeerId, -1) != 1 - t || (q.Knocked > 0.0 && Napping(q.PeerId)) || InTent(q) || !CanSee(t, q))
                    continue;
                Vector3 to2 = q.Position - pos;
                to2.Y = 0f;
                if (to2.LengthGd() < r + 0.35 && (deg >= 180.0 || to2.LengthGd() < 0.6 || fwd.Dot(to2.Normalized()) >= cosv))
                    o.Add(q);
            }
            return o;
        }

        /// <summary>The basic attack's target: an enemy kid, toy or open building within reach, nearest the aim (angle
        /// first, then distance).</summary>
        public ILunchBody? TargetAtAim(int t, Vector3 pos, Vector3 fa, double rng, double deg)
        {
            ILunchBody? best = null;
            double bs = 1e9;
            var cands = EnemiesIn(t, pos, fa, rng, deg);
            for (int i = 0; i < TOWERS.Length; i++)
            {
                var tw = Towers[1 - t][i];
                if (tw != null && TowerOpen(1 - t, i))
                {
                    var b = E.Entity(tw.Eid);
                    if (b != null)
                        cands.Add(b);
                }
            }
            if (WallsOpen(1 - t))
            {
                foreach (var pc in Pieces[1 - t])
                {
                    if (!pc.On)
                        continue;
                    var pe = E.Entity(pc.Eid);
                    if (pe != null)
                        cands.Add(pe);
                }
            }
            foreach (var c in cands)
            {
                Vector3 to = c.Position - pos;
                to.Y = 0f;
                double r = !c.IsPlayer ? RadiusOf(c) : 0.35;
                if (to.LengthGd() > rng + r)
                    continue;
                double ang = to.LengthGd() < r + 0.6 ? 0.0 : GdMath.RadToDeg(fa.AngleTo(to.Normalized()));
                if (ang > deg)
                    continue;
                double score = ang + to.LengthGd() * 2.0;
                if (score < bs)
                {
                    bs = score;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>The first enemy along a line (kids; toys too if toysBlock), within `width` of it.</summary>
        public ILunchBody? FirstInLine(int t, Vector3 pos, Vector3 dir, double length, double width, bool toysBlock)
        {
            ILunchBody? best = null;
            double bd = length;
            foreach (var c in EnemiesIn(t, pos, dir, length, 90.0))
            {
                if (!toysBlock && !c.IsPlayer)
                    continue;
                Vector3 to = c.Position - pos;
                to.Y = 0f;
                float along = to.Dot(dir);
                double side = (to - dir * along).LengthGd();
                double r = c.IsPlayer ? 0.35 : RadiusOf(c);
                if (along > 0.0 && along < bd && side < width + r)
                {
                    bd = along;
                    best = c;
                }
            }
            return best;
        }

        public int ToysNear(int t, Vector3 pos, double r) => ToysNearCount(t, pos, r);

        int ToysNearCount(int t, Vector3 pos, double r)
        {
            int n = 0;
            foreach (var kv in Toys)
            {
                var d = kv.Value;
                if (d.T == t && d.B.Valid && Near2(d.B.Position, pos, r))
                    n += 1;
            }
            return n;
        }

        /// <summary>WALKIE-TALKIE: your team's tower or toy nearest the crosshair (any distance, not within 3 m).</summary>
        public Vector3? WalkieTarget(int t, ILunchBody p)
        {
            var fa = Heroes!.FlatAim(p);
            Vector3 pos = p.Position;
            Vector3? best = null;
            double ba = 30.0;
            var cands = new List<Vector3>();
            for (int i = 0; i < TOWERS.Length; i++)
            {
                if (Towers[t][i] != null)
                {
                    var b = E.Entity(Towers[t][i]!.Eid);
                    if (b != null)
                        cands.Add(b.Position);
                }
            }
            foreach (var kv in Toys)
                if (kv.Value.T == t && kv.Value.B.Valid)
                    cands.Add(kv.Value.B.Position);
            foreach (var c in cands)
            {
                Vector3 to = c - pos;
                to.Y = 0f;
                if (to.LengthGd() < 3.0)
                    continue;
                double ang = GdMath.RadToDeg(fa.AngleTo(to.Normalized()));
                if (ang < ba)
                {
                    ba = ang;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>A finished channel: WALKIE-TALKIE (to its target, beside it) or recall (the tent).</summary>
        public void ChannelDone(ILunchBody p, LunchChan c)
        {
            int t = Teams.Get(p.PeerId, 0);
            switch (c.Kind)
            {
                case "walkie":
                {
                    Vector3 to = c.To!.Value;
                    var side = At(t, new Vector2(1.6f, 0)) - At(t, Vector2.Zero);
                    double rz = Rng.RandfRange(-0.8, 0.8);
                    E.Respawn(p, new Vector3(to.X + side.X, 1.2f, (float)(to.Z + rz)));
                    E.Fx("poof", to, 1.2);
                    break;
                }
                case "recall":
                    E.Respawn(p, At(t, NAP_TENT, 1.2));
                    E.Fx("tape", p.Position + GdVec.Up, 1.2);
                    break;
            }
        }
    }
}
