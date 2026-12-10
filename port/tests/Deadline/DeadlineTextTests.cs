// Card P4-DL-28 (+ button_lit of card 26's range): games/deadline/game.gd client button text -> port/core/Deadline/DeadlineText.cs,
// against golden/deadline_text (tools/port_export/deadline_text.gd). The mirror comes in already decoded, so DeadlineWire's
// decoders are not needed; the text does use cards 03 / 04 (Floor tables, door_far_room), 07 (PerkList, ClBox) and 27 (PerkPrice).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineTextTests
    {
        static object Loose(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.String: return e.GetString()!;
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
                case JsonValueKind.Array: return e.EnumerateArray().Select(Loose).ToList();
                default: return e.GetRawText().Contains('.') ? (object)e.GetDouble() : e.GetInt64();
            }
        }

        static DlBoxWire Bw(JsonElement a) => new DlBoxWire(a.Int(0), a.Str(1), a.Str(2), a.Int(3), a[4].GetDouble());

        internal static DlClientView View(JsonElement inp)
        {
            var c = new DlClientView { MyId = inp.Int("me"), Perks = inp.StrList("perks") };
            var cl = inp.Get("cl");
            if (!cl.Has("s"))
                return c;
            var cp = cl.Get("cp");
            var egg = cl.Get("egg");
            var fx = cl.Get("fx");
            c.Cl = new DlStateMsg
            {
                S = cl.Str("s"), R = cl.Int("r"), T = cl.Double("t"), Q = cl.Int("q"),
                B = cl.IntList("b").Select(x => (byte)x).ToArray(), D = cl.IntList("d").ToArray(), Pw = cl.Bool("pw"), Bx = Bw(cl.Get("bx")),
                Sx = cl.Has("sx") ? cl.Get("sx").EnumerateArray().Select(Bw).ToList() : null,
                Cp = (cp.Str(0), cp.Int(1), cp[2].GetDouble(), cp.Int(3), cp.Str(4)),
                Tr = cl.Get("tr").EnumerateArray().Select(t => (t.Str(0), t[1].GetDouble())).ToList(),
                Wet = cl.Bool("wet"), El = cl.Double("el"), Se = cl.Int("se"),
                Egg = (egg.Int(0), egg[1].GetBoolean(), egg[2].GetDouble(), egg[3].GetBoolean()),
                Fx = (fx[0].GetDouble(), fx[1].GetDouble(), fx[2].GetDouble()),
            };
            foreach (var kv in cl.Get("p").EnumerateObject())
                c.P[int.Parse(kv.Name)] = kv.Value.EnumerateArray().Select(Loose).ToList();
            return c;
        }

        [Test]
        public void Buttons() => Golden.Run("deadline_text", "buttons", item =>
        {
            var c = View(item.In);
            var rows = new List<object?>();
            foreach (var r in item.Out.Get("rows").EnumerateArray())   // (the button ids: every door side, wall buy, perk, box spot, trap, window, the rest)
            {
                string bid = r.Str(0);
                bool lit = DeadlineText.ButtonLit(c, bid);
                var led = DeadlineText.LedText(c, bid);
                rows.Add(new object?[] { bid, lit, DeadlineText.ButtonLabel(c, bid), DeadlineText.ButtonChip(c, bid, lit),
                    led.HasValue ? new object[] { led.Value.Text, new[] { led.Value.Col.R, led.Value.Col.G, led.Value.Col.B, led.Value.Col.A } } : null });
            }
            return new Dictionary<string, object> { ["rows"] = rows, ["box_price"] = DeadlineText.BoxPriceCl(c) };
        });
    }
}
