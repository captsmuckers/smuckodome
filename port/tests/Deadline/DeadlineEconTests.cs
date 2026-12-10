// Cards P4-DL-24 / 25: games/deadline/game.gd gamble, drops, traps -> port/core/Deadline/DeadlineRules.Gamble.cs,
// DeadlineRules.Drops.cs, against golden/deadline_econ (tools/port_export/deadline_econ.gd, card P4-DL-21). One session
// test gates both files. Needs cards 03, 05, 06, 17 first.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class EconSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public EconSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override void Nope(int pid, string text) => _log.Add(new object?[] { "nope", pid, text });
        public override void GiveWeapon(DlPlayer s, string wname, bool up = false) => _log.Add(new object?[] { "give_weapon", s.Name, wname, up });
        public override void BackToWork(int pid) => _log.Add(new object?[] { "back_to_work", pid });
        public override void Note(int pid, string title, string kind) => _log.Add(new object?[] { "note", pid, title, kind });
    }

    public class DeadlineEconTests
    {
        static Dictionary<string, object?> Box(DlBox b)
        {
            var o = new Dictionary<string, object?> { ["spot"] = b.Spot, ["state"] = b.State, ["t"] = b.T, ["owner"] = b.Owner, ["item"] = b.Item,
                ["uses"] = b.Uses, ["limit"] = b.Limit };
            if (b.Paid.HasValue)
                o["paid"] = b.Paid.Value;
            return o;
        }

        [Test]
        public void Sessions() => Golden.Run("deadline_econ", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new EconSeams(r, rig.Log);
            rig.Host.Lab = "";
            s.RoundNo = i.Int("round");
            s.Power = i.Bool("power");
            s.Box.Spot = i.Int("box_spot");
            s.Boards = Enumerable.Repeat(i.Int("boards"), Floor.Windows.Length).ToList();
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                rig.Host.Peers.Add(pid);
                var ps = r.PState(pid);
                ps.Money = row.Long("money");
                foreach (var w in row.Get("slots").EnumerateArray().Skip(1))
                    ps.Slots.Add(DeadlineRules.Weapon(w.Str(0), w[1].GetBoolean()));
                ps.FreeSpin = row.Int("free_spin");
                ps.Perks = row.StrList("perks");
            }
            rig.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                switch (op.Str(0))
                {
                    case "box": r.UseBox(op.Int(1), op.Int(2)); break;
                    case "copier": r.UseCopier(op.Int(1)); break;
                    case "slap":
                        if (s.Copier.State == "jam")
                            r.UnjamHit();
                        break;
                    case "tick":
                        double t = 0.0;
                        while (t < op.Double(1))
                        {
                            s.Now += 1.0 / 60.0;
                            t += 1.0 / 60.0;
                            r.GambleTick(1.0 / 60.0);
                        }
                        break;
                    case "drop": r.DropEffect(op.Int(1), op.Int(2)); break;
                    case "maybe_drop": r.MaybeDrop(new DlZed { Id = 99, K = 0, X = op.Double(1), Z = op.Double(2) }); break;
                    case "trap": r.UseTrap(op.Int(1), op.Int(2)); break;
                    case "surplus":
                        s.SurplusT = 30.0;
                        r.SaleOpen();
                        break;
                    default:
                        s.Drops.Add(new DlDrop { K = 6, Pos = new System.Numerics.Vector2((float)op.Double(1), (float)op.Double(2)), T = 60.0 });
                        break;
                }
                var c = s.Copier;
                var copier = new Dictionary<string, object?> { ["state"] = c.State, ["t"] = c.T, ["owner"] = c.Owner,
                    ["w"] = c.W == null ? new Dictionary<string, object>() : DlJson.WeaponOut(c.W), ["slaps"] = c.Slaps };
                if (c.WillJam.HasValue)
                    copier["will_jam"] = c.WillJam.Value;
                if (c.JamAt.HasValue)
                    copier["jam_at"] = c.JamAt.Value;
                steps.Add(new Dictionary<string, object?>
                {
                    ["players"] = s.Pl.Select(kv => new object[] { kv.Key, kv.Value.Money, kv.Value.Spins, kv.Value.FreeSpin,
                        kv.Value.Slots.Select(w => new object[] { w.W, w.Ammo, w.Res, w.Up }).ToList(), (int)kv.Value.St, kv.Value.Hp }).ToList(),
                    ["box"] = Box(s.Box), ["sale"] = s.Sale.Values().Select(Box).ToList(), ["copier"] = copier,
                    ["traps"] = s.Traps.Select(x => new Dictionary<string, object> { ["state"] = x.State, ["t"] = x.T, ["by"] = x.By }).ToList(),
                    ["drops"] = s.Drops.Select(x => new Dictionary<string, object> { ["k"] = x.K, ["pos"] = DlJson.V2(x.Pos), ["t"] = x.T }).ToList(),
                    ["egg"] = new Dictionary<string, object> { ["cards"] = s.Egg.Cards, ["dropped"] = s.Egg.Dropped, ["safe"] = s.Egg.Safe,
                        ["upload"] = s.Egg.Upload, ["done"] = s.Egg.Done, ["radios"] = s.Egg.Radios, ["dance"] = s.Egg.Dance },
                    ["double_t"] = s.DoubleT, ["pink_t"] = s.PinkT, ["surplus_t"] = s.SurplusT, ["drops_round"] = s.DropsRound,
                    ["boards"] = s.Boards.ToList(), ["wet"] = s.Wet, ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps, ["after"] = rig.Rand.Randi() };
        });
    }
}
