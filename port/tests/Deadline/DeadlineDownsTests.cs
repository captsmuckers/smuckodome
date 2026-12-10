// Card P4-DL-17: games/deadline/game.gd downs -> port/core/Deadline/DeadlineRules.Downs.cs, against golden/deadline_downs
// (tools/port_export/deadline_downs.gd, card P4-DL-11). Needs cards 05 (PState, Weapon, ShiftN) and 06 (Earn) first.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineDownsTests
    {
        static object[] W(DlWeapon w) => new object[] { w.W, w.Ammo, w.Res, w.Up };

        static Dictionary<string, object?> State(DlPlayer s, bool revived) => new Dictionary<string, object?>
        {
            ["$"] = s.Money, ["hp"] = s.Hp, ["st"] = (int)s.St, ["bleed"] = s.Bleed, ["hit_t"] = s.HitT, ["rev"] = s.Rev, ["rev_by"] = s.RevBy,
            ["downs"] = s.Downs, ["revives"] = s.Revives, ["perks"] = s.Perks, ["cur"] = s.Cur, ["self_rev"] = s.SelfRev, ["earn"] = s.Earn,
            ["slots"] = s.Slots.Select(W).ToList(), ["loaner"] = s.Loaner == null ? null : W(s.Loaner), ["up_cur"] = s.UpCur,
            // (hb / down_t exist once the player went down, rl once down or revived: before that the golden has null)
            ["hb"] = s.Downs == 0 ? (object?)null : s.Hb, ["down_t"] = s.Downs == 0 ? (object?)null : s.DownT, ["rl"] = s.Downs == 0 && !revived ? (object?)null : s.Rl,
            ["ads"] = s.Ads,
        };

        [Test]
        public void Sessions() => Golden.Run("deadline_downs", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            rig.Host.Lab = i.Str("lab");
            rig.Host.Dedicated = i.Bool("dedicated");
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                if (row.Bool("body"))
                {
                    var b = rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                    b.Grabbing = row.Bool("grabbing");
                }
                if (pid < 940)
                    rig.Host.Peers.Add(pid);
                var s = r.PState(pid);
                foreach (var w in row.Get("slots").EnumerateArray().Skip(1))
                    s.Slots.Add(new DlWeapon { W = w.Str(0), Ammo = w.Int(1), Res = w.Int(2), Up = w[3].GetBoolean() });
                s.Cur = row.Int("cur");
                s.Perks = row.StrList("perks");
                s.Money = row.Long("money");
                s.SelfRev = row.Int("self_rev");
            }
            rig.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            var revived = new HashSet<int>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                switch (op.Str(0))
                {
                    case "hurt":
                        r.Hurt(op.Int(1), op.Int(2), DlJson.ToV2(op[3]), op.Double(4), op.Double(5));
                        break;
                    case "down":
                        r.GoDown(op.Int(1));
                        break;
                    case "revive":
                        r.Revive(op.Int(1), op.Int(2));
                        revived.Add(op.Int(1));
                        break;
                    case "bench":
                        r.Bench(op.Int(1));
                        break;
                    default:
                        foreach (var kv in rig.S.Pl)
                            kv.Value.HitT += op.Double(1);
                        break;
                }
                steps.Add(new Dictionary<string, object>
                {
                    ["players"] = rig.S.Pl.Select(kv => new object[] { kv.Key, State(kv.Value, revived.Contains(kv.Key)) }).ToList(),
                    ["log"] = rig.Log.ToList(), ["last_down"] = rig.S.LastDown, ["downs"] = rig.S.StatDowns,
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps, ["after"] = rig.Rand.Randi() };
        });
    }
}
