using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Elevator
{
    /// <summary>
    /// elevator.gd:1637-1783 bots (docs/designs/bots.md): riders lean uphill, pick fights they can win (a rival nearer the
    /// edge, the last two, sudden death), step off bad tiles after their reaction time and jump the low beam; hecklers
    /// fetch pies and throw them at riders, and now and then walk to a lit DOOM button and press it.
    /// </summary>
    public sealed partial class ElevatorMode
    {
        sealed class ElvBotMem
        {
            public readonly BotMemory M = new BotMemory();
            public double Sk;
            public bool Fight;
            public double SlapT, BadT, ThrowAt, DoomT, PressT;
            public string Job = "";
        }

        sealed class BotBody : IBotBody
        {
            readonly PlayerBody _p;
            public BotBody(PlayerBody p) { _p = p; }
            public int PeerId => _p.PeerId;
            public Vec3 Position => _p.Position;
            public bool Frozen => _p.Frozen;
            public double Knocked => _p.Knocked;
        }

        readonly Dictionary<int, ElvBotMem> _mem = new Dictionary<int, ElvBotMem>();

        ElvBotMem Mem(int pid)
        {
            if (!_mem.TryGetValue(pid, out var m))
            {
                string name = Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : "";
                _mem[pid] = m = new ElvBotMem { Sk = BotRules.Skill(pid, name, null, Game.Rng) };
            }
            m.M.Seen = Rl.T;
            return m;
        }

        InputFrame Steer(PlayerBody p, ElvBotMem bm, Vec3 to, double arrive)
        {
            var (inp, unstuck) = BotRules.Steer(bm.M, new BotBody(p), to, Rl.T, Game.Rng, arrive);
            if (unstuck)
                Unstuck(p, UnstuckPoint(p));
            return F(inp.Move, (int)inp.Held);
        }

        /// <summary>:1637-1646 bot_input (plus: a bot holds still until the round begins).</summary>
        public override InputFrame? BotInput(int pid, double t)
        {
            var p = PlayerOf(pid);
            if (p == null || Rl.Winner != 0)
                return null;
            // Hold still until GO (not in elevator.gd): in the pre-match screen the server doesn't drive --bot clients,
            // so each one ran this on its own copy (no riders there) and fell back to Bots.Wander: it walked off the
            // platform and was OUT before the round began (playtest 2026-12-17). People still walk about freely.
            if (!Rl.Begun)
                return F(Vec2.Zero, 0);
            var bm = Mem(pid);
            if (p.Eliminated)
                return BotHeckle(p, bm);
            if (!Rl.Alive.Has(pid))
                return null;
            return BotRide(p, bm);
        }

        /// <summary>:1649-1718 _bot_ride</summary>
        InputFrame BotRide(PlayerBody p, ElvBotMem bm)
        {
            double sk = bm.Sk;
            var g = Game.Rng;
            var up = Rl.PlatformXf.Y;
            var downhill = -Vec3.UnitY - up * Vec3.Dot(up, -Vec3.UnitY);
            var pos = p.Position;
            var rs = Bodies(Rl.Riders());
            var want = -downhill * (float)(1.5 + 2.0 * sk);
            var aim = Vec3.Zero;
            int b = 0;
            // A fight: the nearest rival, if they're nearer the edge than me (and I'm not on the edge myself).
            PlayerBody? tgt = null;
            double td = 1e9;
            foreach (var o in rs)
            {
                if (o == p)
                    continue;
                double d = Vec3.Distance(o.Position, pos);
                if (d < td)
                {
                    td = d;
                    tgt = o;
                }
            }
            double myEdge = Math.Max(Math.Abs(pos.X), Math.Abs(pos.Z));
            bool fighting = false;
            if (tgt != null && td < 3.0 + 2.0 * sk && Rl.Begun)
            {
                double theirEdge = Math.Max(Math.Abs(tgt.Position.X), Math.Abs(tgt.Position.Z));
                // pick fights you can win: a rival near the edge (lower floors), the last two, sudden death
                bool brave = (theirEdge > Rl.Half - 1.4 && theirEdge > myEdge - 0.2 && Rl.FloorN <= 8) || Rl.Overtime || rs.Count == 2;
                if (brave && myEdge < Rl.Half - 0.5 && (bm.Fight || g.Randf() < 0.01 + 0.03 * sk))
                {
                    fighting = true;
                    var to = tgt.Position - pos;
                    to.Y = 0;
                    // come at them from the middle side, so the slap sends them outward
                    var fromMid = Norm(new Vec3(tgt.Position.X, 0, tgt.Position.Z)) * -0.9f;
                    var stand = tgt.Position + fromMid - pos;
                    stand.Y = 0;
                    want = to.Length() > 1.3f ? Norm(stand) * 2.0f : Norm(to);
                    aim = Norm(to);
                    if (to.Length() < 1.3f)
                    {
                        b |= (int)BotRules.Press(bm.M, Buttons.Slap, Rl.T > bm.SlapT);
                        if ((b & 4) != 0)
                            bm.SlapT = Rl.T + GdMath.Lerp(1.2, 0.45, sk);
                    }
                }
            }
            bm.Fight = fighting;
            // Bad tile under me (seen after my reaction time): the nearest good one.
            int ti = Rl.TileAt(pos);
            bool bad = ti < 0 || (Rl.TileState[ti] != 0 && Rl.TileState[ti] != 4) || (Rl.TileState[ti] == 4 && Rl.LavaT >= 0.0) || Rl.TileState[ti] == 3;
            bm.BadT = bad ? bm.BadT + 1.0 / 60.0 : 0.0;
            if (bad && bm.BadT > BotRules.Reaction(sk) * 0.6)
                want = NearestGoodTile(pos) * 2.0f;
            want += -new Vec3(pos.X, 0, pos.Z) * (float)(0.15 + 0.25 * sk);
            if (BeamNear(pos, 0.6 + 0.5 * sk))
                b |= 1;
            var mv = new Vec2(want.X, want.Z);
            return F(mv.Length() > 0.15f ? Limit(mv) : Vec2.Zero, b, aim != Vec3.Zero ? aim : (Vec3?)null);
        }

        /// <summary>:1721-1783 _bot_heckle</summary>
        InputFrame BotHeckle(PlayerBody p, ElvBotMem bm)
        {
            var g = Game.Rng;
            var held = p.GrabTarget as EntityBase;
            var rs = Bodies(Rl.Riders());
            if (held != null && held.Valid)
            {
                if (!_piePile.Contains(held.Eid) || rs.Count == 0)
                    return F(Vec2.Zero, 0);
                if (Rl.T < bm.ThrowAt)
                    return F(Vec2.Zero, 2);
                var tgt = rs[(int)(g.Randi() % (uint)rs.Count)];
                p.ThrowAt(tgt.Position + tgt.Velocity * 0.4f + BotRules.AimError(bm.Sk, g, 2.0));
                LabPies += 1;
                return F(Vec2.Zero, 0);
            }
            // A lit DOOM button: go press it (now and then, not every time it lights).
            if (bm.Job == "" && Rl.T > bm.DoomT)
            {
                bm.DoomT = Rl.T + g.RandfRange(3.0, 8.0);
                for (int i = 0; i < 3; i++)
                    if (Rl.DoomFree(i) && g.Randf() < 0.5)
                    {
                        bm.Job = "doom" + i;
                        break;
                    }
            }
            if (bm.Job != "")
            {
                int i = int.Parse(bm.Job.Substring(4));
                if (!Rl.DoomFree(i))
                    bm.Job = "";
                else
                {
                    string key = "m|doom" + i;
                    var at = WorldBtns.PosOf(key);
                    var spot = new Vec3(at.X, p.Position.Y, at.Z + 1.0f);
                    if (new Vec2(spot.X - p.Position.X, spot.Z - p.Position.Z).Length() < 0.6f)
                    {
                        if (Rl.T >= bm.PressT)
                        {
                            bm.PressT = Rl.T + 0.5;
                            WorldBtns.AimAt(p.PeerId, key);
                            string why = WorldBtns.Press(p.PeerId, "m", "doom" + i);
                            WorldBtns.AimAt(p.PeerId, "");
                            if (why == "")
                                LabDooms += 1;
                            if (why != "sight" && why != "range" && why != "rate")
                                bm.Job = "";
                        }
                        return F(Vec2.Zero, 0);
                    }
                    return Steer(p, bm, spot, 0.3);
                }
            }
            // Fetch a pie.
            EntityBase? best = null;
            double bd = 1e9;
            foreach (int id in _piePile)
            {
                if (!(Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid) || eb.Meta.Has("grabbers") && GdVar.Int(eb.Meta["grabbers"]) > 0)
                    continue;
                double d = Vec3.Distance(eb.Position, p.Position);
                if (d < bd)
                {
                    bd = d;
                    best = eb;
                }
            }
            if (best == null || rs.Count == 0)
                return F(Vec2.Zero, 0);
            var to = best.Position - p.Position;
            to.Y = 0;
            if (to.Length() < 1.1f)
            {
                bm.ThrowAt = Rl.T + BotRules.Reaction(bm.Sk) * 1.5;
                return F(Norm2(new Vec2(to.X, to.Z)) * 0.3f, 2, Norm(Norm(to) + new Vec3(0, -0.4f, 0)));
            }
            return Steer(p, bm, best.Position, 0.8);
        }

        static Vec2 Norm2(Vec2 v) => v.LengthSquared() > 1e-12f ? Vec2.Normalize(v) : Vec2.Zero;
    }
}
