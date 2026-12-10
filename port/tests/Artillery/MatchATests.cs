// games/artillery/game.gd:164-189, 384-565 -> port/core/Artillery/Match.cs (card P4-ART-02), against
// golden/artillery_match/{opt,start}.json (tools/port_export/artillery_match.gd).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class MatchATests
    {
        static float[] Col(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        [Test]
        public void Opt() => Golden.Run("artillery_match", "opt", item =>
        {
            var m = new Match(new FakeMatchHost());
            m.LabCfg = MatchFakes.Cfg(item.In.Get("cfg"));
            var opts = new Dictionary<string, object?>();
            foreach (string id in new[] { "map", "turn_time", "units", "hp", "sd_rotations", "retreat", "hazards", "wind" })
                opts[id] = m.Opt(id);
            var ups = new List<int>();
            for (int n = 1; n <= 7; n++)
                ups.Add(m.UnitsPerSquad(n));
            return new { opt = opts, units_per_squad = ups };
        }, Tol.Exact);

        [Test]
        public void Start() => Golden.Run("artillery_match", "start", item =>
        {
            var host = new FakeMatchHost();
            var pids = item.In.IntList("pids");
            var m = MatchFakes.Make(item.In.Get("cfg"), pids, item.In.IntList("bots"), item.In.Str("lab"), true, host);
            m.ShotMode = item.In.Str("shot_mode");
            if (pids.Count > 0)
            {
                host.Players[pids[0]]["squad"] = new GdDict<string, object?>
                {
                    ["name"] = "Saved Crew", ["units"] = new List<object?> { "Alpha", "", "Charlie" },
                };
            }
            m.StartMatch();
            var sqs = m.Squads.Select(sq => new
            {
                pid = sq.Pid, name = sq.Name, color = Col(sq.Color), units = sq.Units, next = sq.Next,
                locker = sq.Locker.Select(kv => new[] { kv.Key, kv.Value }).ToList(), @out = sq.Out, look = sq.Look,
            }).ToList();
            var us = m.Units.Select(u => new { id = u.Id, squad = u.Squad, slot = u.Slot, name = u.Name, x = u.X, y = u.Y, hp = u.Hp, facing = u.Facing }).ToList();
            var ps = m.Props.Select(p => new object?[] { p.Id, p.Kind, p.X, p.Y }).ToList();
            var roster = m.Roster().Select(r => new
            {
                pid = r.Pid, name = r.Name, color = Col(r.Color), look = r.Look, units = r.Units.Select(x => new object?[] { x.Id, x.Name }).ToList(),
            }).ToList();
            return new
            {
                watching = m.Watching, squads = sqs, units = us, props = ps, roster, active_sq = m.ActiveSq, tphase = m.TPhase,
                settle_t = m.SettleT, rng_next = (long)m.MatchRng.Randi(), seq = m.Terrain.Seq, hash = m.Terrain.FullHash(),
                events = host.Events, say = host.Says, log = host.Logs, lab = ((FakeMatchLab)m.Lab!).Log, end = host.Ends, started = m.Started,
            };
        });
    }
}
