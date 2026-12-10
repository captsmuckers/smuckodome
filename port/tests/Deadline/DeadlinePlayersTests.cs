// Card P4-DL-18: games/deadline/game.gd per-player rules -> port/core/Deadline/DeadlineRules.Players.cs, against
// golden/deadline_players (tools/port_export/deadline_players.gd, card P4-DL-11). Needs cards 03, 05, 06 (Earn), 17
// (Revive, ToBalcony) first.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class SeedSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public SeedSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override void SendSeed(int pid) => _log.Add(new object?[] { "send_seed", pid });
    }

    public class DeadlinePlayersTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_players", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new SeedSeams(r, rig.Log);
            rig.Host.Lab = "";
            s.Stage = i.Str("stage");
            s.RoundNo = i.Int("round");
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                var b = rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                b.ButtonMask = row.Int("mask");
                b.Knocked = row.Double("knocked");
                if (pid < 940)
                    rig.Host.Peers.Add(pid);
                if (!row.Bool("in_pl"))
                    continue;
                var ps = r.PState(pid);
                ps.St = (DlSt)row.Int("st");
                ps.Perks = row.StrList("perks");
                foreach (var w in row.StrList("slots").Skip(1))
                    ps.Slots.Add(DeadlineRules.Weapon(w));
                if (row.Bool("stink"))
                    ps.StinkT = 0.0;
                ps.Ads = row.Bool("ads");
            }
            rig.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                object? ret = null;
                int a = op.Int(1);
                var p = rig.Host.Body(a)!;
                switch (op.Str(0))
                {
                    case "spawned": r.OnPlayerSpawned(a); break;
                    case "fell": r.OnPlayerFell(a); break;
                    case "revive_tick":
                        if (s.Pl.Has(a) && s.Pl.Has(op.Int(2)))
                        {
                            r.ReviveTick(a, op.Int(2), op.Double(3));
                            ret = true;
                        }
                        break;
                    case "near": ret = r.DownedNear(p); break;
                    case "back":
                        if (s.Pl.Has(a))
                        {
                            r.BackToWork(a);
                            ret = true;
                        }
                        break;
                    default:
                        if (s.Pl.Has(a))
                        {
                            s.Now = op.Double(3);
                            r.SpeedFx(p, s.Pl[a], op.Int(2));
                            ret = true;
                        }
                        break;
                }
                steps.Add(new Dictionary<string, object?>
                {
                    ["ret"] = ret,
                    ["players"] = s.Pl.Select(kv =>
                    {
                        var q = rig.Host.Body(kv.Key);
                        var v = kv.Value;
                        return new object?[] { kv.Key, (int)v.St, v.Money, v.Hp, v.Rev, v.RevBy, v.Revives, v.Slots.Select(x => x.W).ToList(), v.Perks.ToList(),
                            v.Nades, q?.Eliminated, q != null && rig.Host.Boosts.TryGetValue(kv.Key, out double k) ? (object)k : null };
                    }).ToList(),
                    ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps, ["after"] = rig.Rand.Randi() };
        });
    }
}
