using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 2697-2830 (P4-LW-20): PINGS (GO / DEFEND / HERE / ON MY WAY), 3 a kid every 6 s, and the
    /// bots answering a person's ping (the two nearest go there for 15 s).</summary>
    public sealed partial class LunchRules
    {
        public const int PING_RATE = 3;
        public const double PING_WINDOW = 6.0;
        public const double PING_BOT_T = 15.0;
        public static readonly string[] PING_KINDS = { "go", "defend", "here", "omw" };

        /// <summary>A kid pings `at`. Returns the kind, or why not ("team", "rate").</summary>
        public string Ping(int pid, Vector3 at)
        {
            int t = Teams.Get(pid, -1);
            if (t < 0 || E.PlayerByPeer(pid) == null)
                return "team";
            var log = PingLog.Get(pid, new List<double>()).FindAll(c => Clock - c < PING_WINDOW);
            if (log.Count >= PING_RATE)
            {
                PingLog[pid] = log;
                return "rate";
            }
            log.Add(Clock);
            PingLog[pid] = log;
            at = new Vector3((float)GdMath.Clamp(at.X, -55.0, 55.0), 0.0f, (float)GdMath.Clamp(at.Z, -21.0, 15.0));
            string kind = PingKind(t, at);
            SendPing(t, kind, at, pid);
            var s = SlotOf(pid);
            if (!(s != null && s.Bot) && !E.IsBot(pid) && !(pid == 1 && Autopilot))
                BotsAnswer(t, kind, at);
            return kind;
        }

        public string PingKind(int t, Vector3 at)
        {
            int e = 1 - t;
            foreach (var q in E.Players())
                if (Teams.Get(q.PeerId, -1) == e && q.Knocked <= 0.0 && Near2(q.Position, at, 2.5) && CanSee(t, q))
                    return "go";
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T != t && o.B.Valid && Near2(o.B.Position, at, 2.0))
                    return "go";
            }
            foreach (int side in new[] { e, t })
            {
                for (int i = 0; i < TOWERS.Length; i++)
                {
                    if (Towers[side][i] != null)
                    {
                        var b = E.Entity(Towers[side][i]!.Eid);
                        if (b != null && Near2(b.Position, at, 3.0))
                            return side == e ? "go" : "defend";
                    }
                }
                if (Near2(At(side, HOME), at, CLUB + 3.0))
                    return side == e ? "go" : "defend";
            }
            return "here";
        }

        public void SendPing(int t, string kind, Vector3 at, int pid)
        {
            PingsSent.Add((t, kind, pid));
            int k = Array.IndexOf(PING_KINDS, kind);
            foreach (var q in E.Players())
            {
                if (Teams.Get(q.PeerId, -1) != t)
                    continue;
                if (q.PeerId == E.MyId)
                    E.ShowPingLocal(k, at, pid);
                else if (q.PeerId > 1 && !E.IsBot(q.PeerId) && !(SlotOf(q.PeerId)?.Bot ?? false))
                    E.PingRpc(q.PeerId, k, at, pid);
            }
        }

        /// <summary>The two nearest awake bots of team t go to a person's ping (the first answers ON MY WAY).</summary>
        public void BotsAnswer(int t, string kind, Vector3 at)
        {
            var cands = new List<(double D, LunchSlot S)>();
            foreach (var sl in Slots[t])
            {
                if (!(sl.Bot || E.IsBot(sl.Pid)) || Napping(sl.Pid))
                    continue;
                var q = E.PlayerByPeer(sl.Pid);
                if (q == null || !q.Valid || CarryingLunch(q))
                    continue;
                cands.Add((q.Position.DistanceTo(at), sl));
            }
            GdSort.Custom(cands, (a, b) => a.D < b.D);
            for (int i = 0; i < Math.Min(2, cands.Count); i++)
            {
                var sl = cands[i].S;
                sl.Brain.HasPing = true;
                sl.Brain.Ping = new LunchPing { At = at, Kind = kind, Until = Clock + PING_BOT_T, Arrived = -1.0 };
                if (sl.Brain.Think != null)
                    sl.Brain.Think = Math.Min(sl.Brain.Think.Value, Rng.RandfRange(0.3, 0.8));
                if (i == 0)
                    Later(Rng.RandfRange(0.6, 1.2), () => SendPing(t, "omw", at, sl.Pid));
            }
        }

        /// <summary>A bot answering a ping: walk there and fight what's on it. True when it set the job.</summary>
        public bool BotPingPlan(int t, LunchSlot s, ILunchBody p, LunchBrain br)
        {
            var pg = br.Ping;
            if (pg == null)
                return false;
            Vector3 pos = p.Position;
            Vector3 at = pg.At;
            if (Clock > pg.Until || (pg.Arrived > 0.0 && Clock - pg.Arrived > 5.0))
            {
                br.HasPing = true;
                br.Ping = null;
                return false;
            }
            if (Near2(pos, at, 7.0) && pg.Arrived < 0.0)
                pg.Arrived = Clock;
            var foe = NearestEnemy(t, at, 9.0);
            if (foe != null && Near2(pos, at, 16.0))
            {
                br.Do = "fight";
                br.SetTgt(foe);
                br.SetFoe(foe);
                pg.Arrived = !Near2(pos, at, 7.0) ? -1.0 : Clock;
                return true;
            }
            if (pg.Kind == "go")
            {
                for (int i = 0; i < TOWERS.Length; i++)
                {
                    var tw = Towers[1 - t][i];
                    if (tw != null && TowerOpen(1 - t, i))
                    {
                        var b = E.Entity(tw.Eid);
                        if (b != null && Near2(b.Position, at, 4.0) && Near2(pos, at, 16.0))
                        {
                            br.Do = "fight";
                            br.SetTgt(b);
                            return true;
                        }
                    }
                }
            }
            br.Do = "lane";
            br.Goal = at;
            br.SetTgt(BotLaneTarget(t, s, pos));
            return true;
        }
    }
}
