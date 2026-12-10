// Card P4-DL-26: games/deadline/game.gd world buttons, server side -> port/core/Deadline/DeadlineRules.Buttons.cs, against
// golden/deadline_buttons (tools/port_export/deadline_buttons.gd). What a press does elsewhere (doors, perks, wall guns, the
// power: card 27; box, copier, safe: 24; traps: 25) is logged through DlSeams like the exporter's shims. Needs cards 03 / 04
// (Floor tables, window_geo), 05 (_pstate, in_cab) and 06 (_earn) first.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class ButtonSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public ButtonSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override void Flash(int pid, string zone, string bid, string text, double t, Rgba col) =>
            _log.Add(new object?[] { "flash", pid, zone, bid, text, t, new[] { col.R, col.G, col.B, col.A } });
        public override void PayDoor(int pid, int d) => _log.Add(new object?[] { "pay_door", pid, d });
        public override void BuyWall(int pid, int i) => _log.Add(new object?[] { "buy_wall", pid, i });
        public override void BuyPerk(int pid, int i) => _log.Add(new object?[] { "buy_perk", pid, i });
        public override void PowerOn(int by) => _log.Add(new object?[] { "power_on", by });
        public override void UseBox(int pid, int spot) => _log.Add(new object?[] { "use_box", pid, spot });
        public override void UseCopier(int pid) => _log.Add(new object?[] { "use_copier", pid });
        public override void OpenSafe(int pid) => _log.Add(new object?[] { "open_safe", pid });
        public override void UseTrap(int pid, int i) => _log.Add(new object?[] { "use_trap", pid, i });
    }

    public class DeadlineButtonsTests
    {
        internal static Dictionary<string, object?> Box(DlBox b)
        {
            var o = new Dictionary<string, object?> { ["spot"] = b.Spot, ["state"] = b.State, ["t"] = b.T, ["owner"] = b.Owner, ["item"] = b.Item,
                ["uses"] = b.Uses, ["limit"] = b.Limit };
            if (b.Paid.HasValue)
                o["paid"] = b.Paid.Value;
            return o;
        }

        internal static DlBox BoxIn(JsonElement d) => new DlBox
        {
            Spot = d.Int("spot"), State = d.Str("state"), T = d.Double("t"), Owner = d.Int("owner"), Item = d.Str("item"), Uses = d.Int("uses"),
            Limit = d.Int("limit"), Paid = d.Has("paid") ? d.Int("paid") : (int?)null,
        };

        [Test]
        public void Sessions() => Golden.Run("deadline_buttons", "sessions", item =>
        {
            var init = item.In.Get("init");
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new ButtonSeams(r, rig.Log);
            rig.Host.Lab = "";
            s.Stage = init.Str("stage");
            s.ElevatorT = init.Double("elevator_t");
            s.Power = init.Bool("power");
            s.DoubleT = init.Double("double_t");
            s.Boards = init.IntList("boards").ToList();
            s.DoorPaid = init.IntList("door_paid").ToList();
            s.Box = BoxIn(init.Get("box"));
            foreach (var sb in init.Get("sale").EnumerateArray())
            {
                var b = BoxIn(sb);
                s.Sale[b.Spot] = b;
            }
            s.Copier.State = init.Get("copier").Str(0);
            s.Copier.Owner = init.Get("copier").Int(1);
            foreach (var row in init.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                var ps = r.PState(pid);
                ps.Money = row.Long("money");
                ps.St = (DlSt)row.Int("st");
                ps.BoardCash = row.Int("board_cash");
            }
            var steps = new List<object>();
            foreach (var op in item.In.Get("ops").EnumerateArray())
            {
                object? ret = null;
                s.Now += 0.5;
                switch (op.Str(0))
                {
                    case "press": r.OnButton(op.Int(1), op.Str(2)); break;
                    case "enabled": ret = r.ButtonEnabled(op.Int(1), op.Str(2)); break;
                    case "refused": r.ButtonRefused(op.Int(1), op.Str(2), op.Str(3)); break;
                    case "hold":
                        for (int n = 0; n < op.Int(4); n++)
                        {
                            s.Now += op.Double(3);
                            r.OnHold(op.Int(1), op.Str(2), op.Double(3));
                        }
                        break;
                    case "step":
                        for (int n = 0; n < op.Int(2); n++)
                            r.BoxStep(s.Box, op.Double(1));
                        break;
                    case "take": ret = r.TakeBoxOn(op.Int(1), op.Str(2)); break;
                    case "near": ret = r.WindowNear(new Vector3((float)op.Double(1), 1.0f, (float)op.Double(2))); break;
                    default:
                        ret = new object[] { DlJson.V3(DeadlineRules.YawN(op.Double(1))), DlJson.V2(DeadlineRules.FaceOff(op.Double(1))) };
                        break;
                }
                steps.Add(new Dictionary<string, object?>
                {
                    ["ret"] = ret,
                    ["players"] = s.Pl.Select(kv => new object[] { kv.Key, kv.Value.Money, kv.Value.Earn, kv.Value.BoardT, kv.Value.BoardW,
                        kv.Value.BoardAt, kv.Value.BoardCash, kv.Value.PaT }).ToList(),
                    ["boards"] = s.Boards.ToList(), ["stat_boards"] = s.StatBoards, ["elevator_t"] = s.ElevatorT, ["el_warned"] = r.ElWarned,
                    ["now"] = s.Now, ["box"] = Box(s.Box), ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps };
        });
    }
}
