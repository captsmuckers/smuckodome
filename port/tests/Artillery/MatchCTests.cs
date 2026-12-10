// games/artillery/game.gd:994-1056, 1066-1100, 1146-1190 -> port/core/Artillery/Match.Net.cs (card P4-ART-04), against
// golden/artillery_match/net_{ctl,pick,fix,state}.json (tools/port_export/artillery_match.gd): the ctl / pick / chunk
// repair requests, the packed state (_send_state's a + st) through scripted sessions, and the results.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class MatchCTests
    {
        /// <summary>The exporter's shims: is_bot_id = the bot set, Net.players has everyone, pname_of "P%d".</summary>
        sealed class Roster : IRosterView
        {
            readonly FakeMatchHost _h;
            public Roster(FakeMatchHost h) { _h = h; }
            public bool IsBotClient(int pid) => _h.Bots.Contains(pid);
            public bool InRoster(int pid) => _h.Players.ContainsKey(pid);
            public bool HasBody(int pid) => _h.HasBody(pid);
            public bool InLab => _h.Lab != "";
            public string NameOf(int pid) => _h.PNameOf(pid);
        }

        static void ToAim(Match m, int cap = 600)
        {
            for (int t = 0; t < cap; t++)
            {
                m.RoundTick(1.0 / 60.0);
                if (m.TPhase == "aim")
                    return;
            }
        }

        static float ApPart(JsonElement x)
        {
            if (x.ValueKind == JsonValueKind.String)
            {
                string s = x.GetString()!;
                return s == "nan" ? float.NaN : (s == "inf" ? float.PositiveInfinity : float.NegativeInfinity);
            }
            return (float)x.GetDouble();
        }

        static object? CtlOf(Match m, int pid)
        {
            if (!m.Ctl.TryGetValue(pid, out var c))
                return null;
            return new object?[] { c.Dir, c.B, c.Aim.HasValue ? MatchFakes.V2(c.Aim.Value) : null };
        }

        static Match Setup(JsonElement inp, FakeMatchHost host)
        {
            var m = MatchFakes.Make(inp.Get("cfg"), inp.IntList("pids"), inp.IntList("bots"), inp.Str("lab"), true, host);
            ToAim(m);
            return m;
        }

        [Test]
        public void Ctl() => Golden.Run("artillery_match", "net_ctl", item =>
        {
            var host = new FakeMatchHost();
            host.Rand.Seed(800 + item.Index);
            var m = Setup(item.In, host);
            int owner = m.Squads[m.ActiveSq].Pid;
            var outs = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "idle": m.Idle[op.Int(1)] = true; break;
                    case "away": host.Away.Add(op.Int(1)); break;
                    case "ctl": m.TakeCtl(op.Int(1), op.Int(2), op.Int(3), new Vector2(ApPart(op[4][0]), ApPart(op[4][1]))); break;
                }
                outs.Add(new object?[] { CtlOf(m, owner), m.TurnInput, m.Idle.Keys().ToList(), host.Away.ToList(), m.Ctl.Keys().ToList() });
            }
            return new { owner, tphase = m.TPhase, after = outs, log = host.Logs };
        }, Tol.Exact);

        [Test]
        public void Pick() => Golden.Run("artillery_match", "net_pick", item =>
        {
            var host = new FakeMatchHost();
            host.Rand.Seed(900 + item.Index);
            var m = Setup(item.In, host);
            int owner = m.Squads[m.ActiveSq].Pid;
            var outs = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "phase": m.TPhase = op.Str(1); break;
                    case "fired": m.Fired = op[1].GetBoolean(); break;
                    case "charge": m.Charge = op.Double(1); break;
                    case "locker": m.Squads[m.ActiveSq].Locker[op.Int(1)] = op.Int(2); break;
                    case "pick_direct": m.Pick(op.Int(1), op.Int(2)); break;
                    case "pick": m.TakePick(op.Int(1), op.Int(2), op.Int(3)); break;
                }
                outs.Add(new object?[] { m.Weapon, m.Fuse, m.TurnInput });
            }
            return new { owner, after = outs, log = host.Logs };
        }, Tol.Exact);

        [Test]
        public void Fix() => Golden.Run("artillery_match", "net_fix", item =>
        {
            var host = new FakeMatchHost();
            var m = MatchFakes.Make(item.In.Get("cfg"), item.In.IntList("pids"), new List<int>(), "", false, host);
            var outs = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                if (op.Str(0) == "turn")
                {
                    m.TurnN = op.Int(1);
                    outs.Add(null);
                }
                else
                {
                    outs.Add(m.FixList(op.Int(1), op[2].IntList()));
                }
            }
            return new { chunks = m.Terrain.ChunksX() * m.Terrain.ChunksY(), after = outs };
        }, Tol.Exact);

        static object Packed(int ticks, ArtStatePacket p) => new object?[] { ticks, p.Units, MatchFakes.Plain(p.St()) };

        static object ResultsOf(Match m, FakeMatchHost host, List<int> lastWinners, out List<Award> awarded)
        {
            var sc = new ModeScoring(new Roster(host));
            var lines = m.ExtraResults(lastWinners, sc);
            awarded = sc.Awarded.ToList();
            var rank = new Dictionary<string, object?>();
            foreach (var kv in m.ResultsRank())
                rank[GdFormat.Str(kv.Key)] = kv.Value;
            var detail = new Dictionary<string, object?>();
            foreach (var kv in sc.AwardDetail)
                detail[kv.Key] = kv.Value;
            return new
            {
                extra = lines, awarded = sc.Awarded.Select(a => new object?[] { a.Peer, a.Title, a.Kind }).ToList(), detail, rank,
                unit = m.ResultsUnit(), summary = m.DebugSummary(),
            };
        }

        [Test]
        public void State() => Golden.Run("artillery_match", "net_state", item =>
        {
            var host = new FakeMatchHost();
            host.Rand.Seed(1000 + item.Index);
            var pids = item.In.IntList("pids");
            var m = MatchFakes.Make(item.In.Get("cfg"), pids, new List<int>(), "", true, host);
            var plans = item.In.List("plans");
            int k = 0;
            var states = new List<object>();
            int ticks = 0;
            int max = item.In.Int("ticks");
            for (int t = 0; t < max; t++)
            {
                MatchFakes.Drive(m, plans, ref k);
                m.RoundTick(1.0 / 60.0);
                ticks += 1;
                if (t % 60 == 0)
                    states.Add(Packed(ticks, m.PackState()));
                if (m.TPhase == "over")
                    break;
            }
            states.Add(Packed(ticks, m.PackState()));
            var last = host.Ends.Count > 0 ? new List<int>((List<int>)host.Ends[host.Ends.Count - 1]!) : new List<int>();
            var res = new List<object> { ResultsOf(m, host, last, out var aw0) };
            host.Bots.Add(aw0.Count > 0 ? aw0[0].Peer : pids[0]);   // a bot never takes a title
            res.Add(ResultsOf(m, host, last, out _));
            m.LevelSeed = -1;
            res.Add(ResultsOf(m, host, new List<int> { pids[pids.Count - 1], 999 }, out _));
            return new { ticks, states, end = host.Ends, results = res };
        }, Tol.Exact);
    }
}
