using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.TapeBridge.BridgeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TapeBridge
{
    /// <summary>
    /// P4-TB-08, tape_bridge.gd:1192-1497: the lab brain (_bot_think: fetch junk from your pile, tape a 2- or 4-piece
    /// bridge, then haul the grill and cooler over) and the networked / filler bot (bot_input: the same brain with skill,
    /// idling, the shared stuck check, and a raider that rips the other team's bridge while the wall is down). Plus the
    /// generic filler of scripts/bots.gd (FILL_TO 4, peers 800+), as Tug has it: the bridge has no filler of its own.
    /// </summary>
    public sealed partial class TapeBridgeMode
    {
        /// <summary>The brain dict (_bots[pid] / bot_brain.gd mem()).</summary>
        public sealed class BridgeBot
        {
            public readonly BotMemory M = new BotMemory();
            public double Sk = -1.0;
            public int I;
            public double Cd, At, St, Idle;
            public Vec3? Sp;
            public bool Raid, RaidDone;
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

        readonly Dictionary<int, BridgeBot> _brains = new Dictionary<int, BridgeBot>();
        /// <summary>The lab's bots (_bots: the host too in the bot rounds).</summary>
        public readonly List<int> LabBots = new List<int>();
        /// <summary>Generic filler bots (bots.gd FIRST_ID 800..), driven every tick by BotInput.</summary>
        public readonly List<int> Fillers = new List<int>();
        bool _filled;
        public int LabRips;
        public const int FillTo = 4;

        /// <summary>:1192 SLOTS: [dx from the lane, bank side (+1 near / -1 far)].</summary>
        static readonly (double Dx, int Side)[] Slots = { (0.0, 1), (0.0, -1), (1.2, 1), (1.2, -1), (-1.2, 1), (-1.2, -1) };

        public BridgeBot BotOf(int pid)
        {
            if (!_brains.TryGetValue(pid, out var m))
                _brains[pid] = m = new BridgeBot();
            return m;
        }

        /// <summary>bot_brain.gd mem(): the brain, with its skill, marked as driven now.</summary>
        BridgeBot Mem(int pid)
        {
            var m = BotOf(pid);
            if (m.Sk < 0.0)
            {
                string name = Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : "";
                m.Sk = BotRules.Skill(pid, name, e?.Skill, Game.Rng);
            }
            m.M.Seen = S.T;
            return m;
        }

        /// <summary>bot_brain.gd:59-62 driven.</summary>
        List<IPlayer> Driven(List<IPlayer> bodies)
        {
            var o = new List<IPlayer>();
            foreach (var b in bodies)
                if (b != null && _brains.TryGetValue(b.PeerId, out var m) && S.T - m.M.Seen < 1.0)
                    o.Add(b);
            return o;
        }

        (Vec2 M, int B) BrainSteer(PlayerBody p, BridgeBot bm, Vec3 to, double arrive)
        {
            var (inp, unstuck) = BotRules.Steer(bm.M, new BotBody(p), to, S.T, Game.Rng, arrive);
            if (unstuck)
                Unstuck(p, UnstuckPoint(p));
            return (inp.Move, (int)inp.Held);
        }

        /// <summary>:1195-1201 _slot_filled.</summary>
        bool SlotFilled(int t, (double Dx, int Side) s)
        {
            var want = new Vec3((float)(R.Lanes[t] + s.Dx), 0.1f, (float)(s.Side * (R.Canal * 0.5 + 0.05)));
            foreach (int id in S.Junk)
                if (Game.Entities.TryGetValue(id, out var e) && e is PropBody p && p.Valid && St(p) > 0
                    && new Vec2(p.Position.X - want.X, p.Position.Z - want.Z).Length() < 0.6f)
                    return true;
            return false;
        }

        /// <summary>:1256-1262 _steer.</summary>
        static Vec2 Steer(PlayerBody p, Vec3 to)
        {
            var d = to - p.Position;
            d.Y = 0f;
            if (d.Length() < 0.15f)
                return Vec2.Zero;
            return Vec2.Normalize(new Vec2(d.X, d.Z)) * (float)GdMath.Clamp(d.Length() * 1.5, 0.35, 1.0);
        }

        /// <summary>:1266-1271 _deck_x: the middle of a strip taped on both halves.</summary>
        double DeckX(int t, double c)
        {
            foreach (double dx in new[] { 0.0, 1.2, -1.2 })
                if (SlotFilled(t, (dx, 1)) && SlotFilled(t, (dx, -1)))
                    return c + dx;
            return c;
        }

        static Vec2 Limit(Vec2 v, float len) => v.Length() > len ? Vec2.Normalize(v) * len : v;
        static bool IsSpan(IEntity? e) => SpanOf(e) != null;

        /// <summary>:1274-1406 _bot_think.</summary>
        InputFrame BotThink(PlayerBody p, BridgeBot br, double dt)
        {
            int t = p.Team;
            float Cn = (float)R.Canal;
            double c = R.Lanes[t];
            int need = TeamPlayers(t).Count == 1 ? 2 : 4;
            double deckX = c + (need == 4 ? 0.6 : 0.0);
            double stripX = DeckX(t, c);
            var held = p.GrabTarget as PropBody;
            var m = Vec2.Zero;
            var a = Vec3.Normalize(new Vec3(0, -0.3f, -1));
            int b = 0;
            br.Cd = Math.Max(0.0, br.Cd - dt);
            (double Dx, int Side)? slot = null;
            for (int i = 0; i < need; i++)
                if (!SlotFilled(t, Slots[i]))
                {
                    slot = Slots[i];
                    break;
                }
            if (held != null && IsSpan(held) && St(held) == 0 && slot == null)
                return F(m, b, a);   // let go: the bridge is done
            var pos = p.Position;
            if (held != null && IsSpan(held) && St(held) == 0)
            {
                // Carry it to the slot's standing spot, then Use.
                var sl = slot!.Value;
                float sx = (float)(c + sl.Dx);
                var stand = sl.Side > 0 ? new Vec3(sx, 0, Cn + 1.3f) : new Vec3(sx, 0, 1.15f);
                var via = new Vec3(sx, 0, Cn + 1.3f);
                b = 2;
                var target = stand;
                if (sl.Side < 0 && pos.Z > Cn + 0.4f && Math.Abs(pos.X - sx) > 0.25f)
                    target = via;
                m = Steer(p, target);
                if (new Vec2(pos.X - stand.X, pos.Z - stand.Z).Length() < 0.45f)
                {
                    br.At += dt;
                    if (br.At > 0.5 && br.Cd <= 0.0)
                    {
                        b = 2 | 8;
                        br.At = 0.0;
                        br.Cd = 0.6;
                    }
                }
                else
                    br.At = Math.Max(0.0, br.At - dt);
                return F(m, b, a);
            }
            if (slot != null)
            {
                // Fetch the nearest loose junk on our side of the canal.
                PropBody? best = null;
                double bd = 1e9;
                foreach (int id in S.Junk)
                {
                    if (!Game.Entities.TryGetValue(id, out var ee) || !(ee is PropBody e) || !e.Valid || St(e) > 0 || e.Position.Z < Cn + 0.5f)
                        continue;
                    if (R.SideOf(e.Position) != t)
                        continue;   // the other team's pile (behind the wall)
                    if (Grabbers(e) > 0 && !ReferenceEquals(e, held))
                        continue;
                    double d = Vec3.Distance(e.Position, pos);
                    if (d < bd)
                    {
                        bd = d;
                        best = e;
                    }
                }
                if (best == null)
                    return F(m, b, a);
                var tp = best.Position;
                var dd = tp - pos;
                dd.Y = 0f;
                if (dd.Length() > 0.1f)
                    a = Vec3.Normalize(Vec3.Normalize(dd) + new Vec3(0, -0.3f, 0));
                m = dd.Length() > 0.9f ? Steer(p, tp) : Vec2.Zero;
                // Grab it (let go first if we're holding the wrong thing or still locked from the last piece).
                if (dd.Length() < 1.3f && held == null && !p.GrabLock)
                    b = 2;
                return F(m, b, a);
            }
            // Bridge done: haul the BBQ stuff. Two on the grill (if there are two), the rest on the cooler.
            var items = new[] { S.Grills[t], S.Coolers[t] };
            int idx = br.I;
            int teamN = TeamPlayers(t).Count;
            var order = new List<int>();
            foreach (int id in items)
                if (!R.InZone(S, id, t))
                    order.Add(id);
            if (order.Count == 0)
            {
                m = Steer(p, R.Zone(t) + new Vec3((idx - 1) * 0.8f, 0, 0.5f));
                return F(m, b, a);
            }
            int mine = teamN >= 3 ? (idx < 2 || order.Count == 1 ? order[0] : order[1]) : order[0];
            if (!Game.Entities.TryGetValue(mine, out var ie) || !(ie is EntityBase item))
                return F(m, b, a);
            float side = teamN >= 2 && mine == S.Grills[t] ? (idx % 2 == 0 ? -0.55f : 0.55f) : 0f;
            if (ReferenceEquals(p.GrabTarget, item))
            {
                b = 2;
                // Stuck (e.g. can't get up onto the end of the plank with the grill)? Hop.
                var sp = br.Sp ?? pos;
                if (Vec3.Distance(pos, sp) > 0.25f)
                {
                    br.Sp = pos;
                    br.St = 0.0;
                }
                br.St += dt;
                if (br.St > 2.0)
                {
                    b = 2 | 1;
                    if (br.St > 2.3)
                    {
                        br.St = 0.0;
                        br.Sp = pos;
                    }
                }
                var goal = R.Zone(t);
                var ip = item.Position;
                float laneX = (float)(side != 0f ? deckX + side : stripX);
                if (ip.Z > Cn + 0.3f && Math.Abs(ip.X - (side != 0f ? deckX : stripX)) > 0.4)
                    m = Steer(p, new Vec3(laneX, 0, Cn + 1.8f));
                else if (pos.Z > -Cn - 0.8f)
                    m = Limit(new Vec2((laneX - pos.X) * 2.5f, -1.0f), 1.0f) * 0.6f;   // on the bridge: hold the deck line, slowly
                else
                {
                    m = Steer(p, goal + new Vec3(side, 0, 0));
                    if (new Vec2(ip.X - goal.X, ip.Z - goal.Z).Length() < 1.0f)
                        b = 0;
                }
                a = Vec3.Normalize(new Vec3(0, -0.2f, -1));
                return F(m, b, a);
            }
            if (p.GrabTarget != null)
                return F(m, b, a);   // holding something else: drop it
            // Walk back over if we're on the far side
            if (pos.Z < Cn + 0.6f && item.Position.Z > 0)
            {
                if (pos.Z > -Cn - 0.9f)
                    m = Limit(new Vec2((float)(stripX - pos.X) * 2.5f, 1.0f), 1.0f) * 0.7f;
                else if (Math.Abs(pos.X - stripX) > 0.25)
                    m = Steer(p, new Vec3((float)stripX, 0, -Cn - 1.4f));
                else
                    m = new Vec2(0, 0.7f);
                return F(m, b, a);
            }
            var ip2 = item.Position;
            var grabAt = ip2 + new Vec3(side, 0, 0.9f);
            var dd2 = ip2 - pos;
            dd2.Y = 0f;
            // Come at it from behind (the side away from the canal), going round it rather than through it.
            if (pos.Z < ip2.Z + 0.4f && new Vec2(pos.X - ip2.X, pos.Z - ip2.Z).Length() < 1.6f)
                m = Steer(p, ip2 + new Vec3(pos.X >= ip2.X ? 1.4f : -1.4f, 0, 0.6f));
            else
                m = Steer(p, grabAt);
            if (new Vec2(pos.X - grabAt.X, pos.Z - grabAt.Z).Length() < 0.5f && !p.GrabLock)
            {
                a = Vec3.Normalize(Norm(dd2) + new Vec3(0, -0.3f, 0));
                b = 2;
            }
            return F(m, b, a);
        }

        /// <summary>:1409-1436 bot_input.</summary>
        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var ipl) || !(ipl is PlayerBody p) || !p.Valid || p.Team < 0 || S.Winner >= 0)
                return F(Vec2.Zero, 0);
            var br = Mem(pid);
            double sk = br.Sk;
            br.I = Math.Max(0, TeamPlayers(p.Team).IndexOf(p));
            double dt = GameSession.Dt;
            // Sloppy bots stand around now and then (a person looking at the wall, the water...).
            br.Idle = Math.Max(0.0, br.Idle - dt);
            if (br.Idle > 0.0)
                return F(Vec2.Zero, p.GrabTarget != null ? 2 : 0);
            if (Game.Rng.Randf() < (1.1 - sk) * 0.006 && p.GrabTarget == null)
                br.Idle = Game.Rng.RandfRange(0.4, 1.5);
            var raid = BotRaid(p, br, sk);
            if (raid != null)
                return raid.Value;
            var inp = BotThink(p, br, dt);
            // People are slower than the lab brain: bots walk at 75-95% of the stick by skill.
            inp.Move *= (float)GdMath.Lerp(0.75, 0.95, sk);
            // Stuck walking somewhere: the shared check sidesteps, hops, and in the end UNSTUCKs.
            var mv = inp.Move;
            if (mv.Length() > 0.3f)
            {
                var st = BrainSteer(p, br, p.Position + new Vec3(mv.X, 0, mv.Y) * 3.0f, 0.1);
                if ((st.B & 1) != 0)
                {
                    inp.Held |= Buttons.Jump;
                    inp.Move = st.M;
                }
            }
            return inp;
        }

        /// <summary>:1439-1497 _bot_raid: while the wall is down, one sharp bot of a crew of 2+ rips an enemy piece off
        /// at their bank and gets home before the wall slams back up. null = not raiding.</summary>
        InputFrame? BotRaid(PlayerBody p, BridgeBot br, double sk)
        {
            int t = p.Team;
            float Cn = (float)R.Canal;
            var mates = TeamPlayers(t);
            var bots = Driven(mates);
            bool raider = (mates.Count >= 2 && sk > 0.55 && bots.Count > 0 && ReferenceEquals(bots[bots.Count - 1], p) && !IsAcross(p) && p.GrabTarget == null) || br.Raid;
            var pos = p.Position;
            bool homeSide = R.SideOf(pos) == t;
            if (!raider || (!S.WallOpen && homeSide))
            {
                br.Raid = false;
                br.RaidDone = false;
                return null;
            }
            var held = p.GrabTarget as PropBody;
            // Wall closing soon (or the rip is done): let go and run home.
            if (!S.WallOpen || R.WallLeft(S) < 5.0 || br.RaidDone)
            {
                if (homeSide && Math.Abs(pos.X - R.Lanes[t]) < 4.0)
                {
                    br.Raid = false;
                    return F(Vec2.Zero, 0);
                }
                var st = BrainSteer(p, br, new Vec3((float)R.Lanes[t], 0, Cn + 4.0f), 1.0);
                return F(st.M, st.B);
            }
            if (held != null && IsSpan(held))
            {
                if (St(held) == 2 - t)
                {
                    br.RaidDone = true;
                    LabRips++;
                    return F(Vec2.Zero, 2 | 8);
                }
                return F(Vec2.Zero, 0);
            }
            // The nearest enemy piece taped down at their bank.
            PropBody? best = null;
            double bd = 1e9;
            foreach (int id in S.Junk)
            {
                if (!Game.Entities.TryGetValue(id, out var ee) || !(ee is PropBody e) || !e.Valid || St(e) != 2 - t || e.Position.Z < 0.0f)
                    continue;
                double d = Vec3.Distance(e.Position, pos);
                if (d < bd)
                {
                    bd = d;
                    best = e;
                }
            }
            if (best == null || (R.WallLeft(S) < 8.0 && !br.Raid))
            {
                br.Raid = false;
                return null;
            }
            br.Raid = true;
            var stand = new Vec3(best.Position.X, 0, Cn + 1.1f);
            var to = stand - pos;
            to.Y = 0f;
            if (to.Length() > 0.5f)
            {
                var st2 = BrainSteer(p, br, stand, 0.3);
                return F(st2.M, st2.B);
            }
            var look = best.Position - pos;
            look.Y = 0f;
            return F(Vec2.Zero, 2, Vec3.Normalize(Norm(look) + new Vec3(0, -0.3f, 0)));
        }

        /// <summary>:721-722 _is_across.</summary>
        static bool IsAcross(IPlayer p) => p.Position.Z < -R.Canal - 0.3 && p.Position.Y > -0.5f;

        // ------------------------------------------------------------------ generic filler (scripts/bots.gd)

        /// <summary>bots.gd on(): the pre-match BOTS row ("on" / "off"), else the yard's BOTS box (and lab bots_off*).</summary>
        public bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>bots.gd fill: bodies right after the people at the match start, up to FILL_TO.</summary>
        void FillBots()
        {
            if (_filled)
                return;
            _filled = true;
            string lab = Lab;
            if (!BotsOn() || (lab != "" && !lab.StartsWith("bots_", StringComparison.Ordinal)))
                return;
            int want = Math.Min(Math.Max(FillTo, MetaTable.MinPlayers), MetaTable.MaxPlayers);
            int have = Players().Count;
            for (int k = 0; have < want; k++, have++)
            {
                int pid = 800 + k;
                while (Game.PlayersByPeer.ContainsKey(pid))
                    pid++;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                var (name, col) = BotRules.Filler(k);
                d["peer"] = (long)pid;
                d["name"] = name;
                d["color"] = PlayerBody.ColorData(col);
                Fillers.Add(pid);
                var p = Gs.SpawnAt("player", SpawnPoint(pid, have), Quat.Identity, d);
                if (p is IPlayer ip)
                    OnPlayerSpawned(ip);
            }
        }

        void DriveBots()
        {
            if (!_filled && Players().Count > 0)
                FillBots();
            foreach (int pid in Fillers)
                if (Game.PlayersByPeer.ContainsKey(pid) && BotInput(pid, S.T) is InputFrame f)
                    Game.Inputs[pid] = f;
        }
    }
}
