using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.MowYourStripes.MowRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.MowYourStripes
{
    /// <summary>
    /// games/mow_your_stripes/game.gd:1083-1216 bot_input + _bot_pick, in one class so it can move to Core as P4-MOW-01
    /// (MowBots.cs) later: bots mow the nearest cell that isn't theirs (enemy stripes a bit preferred, cells ahead much
    /// preferred, a home lane per bot), spread out from teammates, steer round gnomes and the dog, back up when stuck,
    /// and now and then go and ram an enemy mower (a {slap} lunge when lined up, a {jump} boost on long runs).
    /// </summary>
    public sealed class MowBots
    {
        sealed class Brain
        {
            public int Cell = -1, Ram;
            public double Re, RamUntil, RamCheck, RevUntil, LastT, Aggr, ChkT;
            public Vec3 ChkP;
        }

        readonly MowYourStripesMode _m;
        readonly Dictionary<int, Brain> _b = new Dictionary<int, Brain>();
        public MowBots(MowYourStripesMode m) => _m = m;
        public void Clear() => _b.Clear();
        public int Lane(int pid) => _b.TryGetValue(pid, out var b) ? b.Cell : -2;

        static InputFrame F(Vec2 m, int b) => new InputFrame { Move = m, Held = (Buttons)b, CamOrigin = GdVec.Inf };
        static Vec3 N(Vec3 v) => v.LengthSquared() > 1e-12f ? Vec3.Normalize(v) : Vec3.Zero;

        public InputFrame Input(int pid, double t)
        {
            var m = _m;
            var g = m.Game.Rng;
            if (!m.Game.PlayersByPeer.TryGetValue(pid, out var p) || p == null || !p.Valid || !m.Mowers.TryGetValue(pid, out var v) || !v.Valid
                || m.Phase != RoundPhase.Play)
                return F(Vec2.Zero, 1);
            if (!_b.TryGetValue(pid, out var br))
            {
                br = new Brain { RamCheck = t + g.RandfRange(1.0, 3.0), LastT = t, Aggr = g.RandfRange(0.15, 0.35), ChkT = t, ChkP = v.Position };
                _b[pid] = br;
            }
            br.LastT = t;
            if (m.S.Stall.Has(pid))
                return F(Vec2.Zero, 0);
            int tm = m.TeamOf(pid);
            var pos = v.Position;
            var fwd = Vec3.Transform(-Vec3.UnitZ, v.Rotation);
            fwd.Y = 0;
            fwd = N(fwd);
            // Stuck on a fence, a gnome or a teammate (moved under 1 m in 1.3 s): back up for a moment.
            if (t - br.ChkT > 1.3)
            {
                if (Vec3.Distance(pos, br.ChkP) < 1.0f && t > br.RevUntil + 0.5)
                {
                    br.RevUntil = t + 0.9;
                    br.Cell = -1;
                    br.Ram = 0;
                }
                br.ChkT = t;
                br.ChkP = pos;
            }
            if (t < br.RevUntil)   // {"m": -fwd, "r": (0.6, 1.0)}: the raw stick reverses, car style
                return new InputFrame { Move = -new Vec2(fwd.X, fwd.Z), Raw = new Vec2(0.6f, 1.0f), Human = true, CamOrigin = GdVec.Inf };
            int b = 0;
            var tgt = Vec3.Zero;
            // Ramming: sometimes pick an enemy mower that's ahead and close.
            if (t >= br.RamCheck)
            {
                br.RamCheck = t + g.RandfRange(1.2, 2.2);
                if (br.Ram == 0 && g.Randf() < br.Aggr)
                {
                    int best = 0;
                    float bd = 8f;
                    foreach (var kv in m.Mowers)
                    {
                        int q = kv.Key;
                        if (m.TeamOf(q) == tm || m.S.Stall.Has(q) || m.S.Immune.Has(q) || !kv.Value.Valid)
                            continue;
                        var d = kv.Value.Position - pos;
                        d.Y = 0;
                        if (d.Length() < bd && Vec3.Dot(fwd, N(d)) > 0.2f)
                        {
                            bd = d.Length();
                            best = q;
                        }
                    }
                    if (best != 0)
                    {
                        br.Ram = best;
                        br.RamUntil = t + 2.6;
                    }
                }
            }
            if (br.Ram != 0 && (t > br.RamUntil || !m.Mowers.TryGetValue(br.Ram, out var rv) || m.S.Stall.Has(br.Ram) || !rv.Valid))
                br.Ram = 0;
            if (br.Ram != 0)
            {
                var e = m.Mowers[br.Ram];
                tgt = e.Position + e.Velocity * 0.35f;
                var d = tgt - pos;
                d.Y = 0;
                if (d.Length() < 3.2f && Vec3.Dot(fwd, N(d)) > 0.8f && (int)(t * 8.0) % 2 == 0)
                    b |= 4;
                else if (d.Length() > 4.0f && (int)(t * 4.0) % 6 == 0)
                    b |= 1;
            }
            else
            {
                if (br.Cell < 0 || (m.S.Grid[br.Cell] & 3) == tm + 1 || t > br.Re)
                {
                    br.Cell = Pick(pid, pos, fwd, tm);
                    br.Re = t + g.RandfRange(1.6, 2.6);
                }
                tgt = br.Cell >= 0 ? R.CellCenter(br.Cell) : Vec3.Zero;
            }
            var to = tgt - pos;
            to.Y = 0;
            var dir = to.Length() > 0.05f ? N(to) : fwd;
            // Steer round gnomes (and away from the dog).
            foreach (var gn in m.Gnomes)
            {
                if (!gn.Valid)
                    continue;
                var gd = gn.Position - pos;
                gd.Y = 0;
                if (gd.Length() < 3.4f && Vec3.Dot(dir, N(gd)) > 0.35f)
                {
                    var side = N(new Vec3(-gd.Z, 0, gd.X));
                    if (Vec3.Dot(side, dir) < 0f)
                        side = -side;
                    dir = N(dir + side * 1.6f);
                }
            }
            if (m.S.DogState != "off" && m.Dog != null && m.Dog.Valid)
            {
                var dd = pos - m.Dog.Position;
                dd.Y = 0;
                if (dd.Length() < 4.0f)
                    dir = N(dir + N(dd) * 1.5f);
            }
            if (br.Ram == 0 && to.Length() > 7.0f && Vec3.Dot(fwd, dir) > 0.95f && (int)(t * 3.0 + pid) % 5 == 0)
                b |= 1;
            return F(new Vec2(dir.X, dir.Z), b);
        }

        /// <summary>game.gd:1172-1213 _bot_pick</summary>
        int Pick(int pid, Vec3 pos, Vec3 fwd, int tm)
        {
            var m = _m;
            var mates = new List<Vec3>();
            foreach (var kv in _b)
                if (kv.Key != pid && m.TeamOf(kv.Key) == tm && kv.Value.Cell >= 0)
                    mates.Add(R.CellCenter(kv.Value.Cell));
            foreach (var kv in m.Mowers)
                if (kv.Key != pid && m.TeamOf(kv.Key) == tm && kv.Value.Valid)
                    mates.Add(kv.Value.Position);
            // Each bot has a home lane (a band of z) so a team spreads over the lawn instead of driving in a convoy.
            var ids = m.TeamIds(tm);
            ids.Sort();
            double laneZ = ((Math.Max(ids.IndexOf(pid), 0) + 0.5) / Math.Max(ids.Count, 1.0)) * R.HZ * 2.0 - R.HZ;
            int best = -1;
            double bs = 1e9;
            var f2 = new Vec2(fwd.X, fwd.Z);
            for (int i = 0; i < R.N; i++)
            {
                int o = m.S.Grid[i] & 3;
                if (o == tm + 1)
                    continue;
                var c = R.CellCenter(i);
                var d = new Vec2(c.X - pos.X, c.Z - pos.Z);
                double dl = d.Length();
                if (dl < 1.0)
                    continue;
                double ang = Math.Atan2(f2.X * d.Y - f2.Y * d.X, f2.X * d.X + f2.Y * d.Y);   // Vector2.angle_to
                double s = dl + Math.Abs(ang) * 3.0 + R.Hash(i * 7 + pid) * 1.5 + Math.Abs(c.Z - laneZ) * 0.5;
                if (o != 0)
                    s -= 1.5;
                foreach (var mt in mates)
                    if (new Vec2(c.X - mt.X, c.Z - mt.Z).Length() < 3.5f)
                        s += 5.0;
                foreach (var gn in m.Gnomes)
                    if (gn.Valid && new Vec2(c.X - gn.Position.X, c.Z - gn.Position.Z).Length() < 1.4f)
                        s += 8.0;
                if (m.S.SprinkState != "off" && new Vec2(c.X - m.S.SprinkPos.X, c.Z - m.S.SprinkPos.Z).Length() < R.SprinkR + 0.5)
                    s += 10.0;
                if (s < bs)
                {
                    bs = s;
                    best = i;
                }
            }
            return best;
        }
    }
}
