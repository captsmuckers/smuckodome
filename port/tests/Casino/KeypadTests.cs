// scripts/lobby/casino/keypad.gd:58-62, 100-123 handles / value / ok / on_key / used -> port/core/Casino/Keypad.cs,
// against golden/casino_keypad (tools/port_export/casino_keypad.gd). Card P4-CAS-08b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class KeypadTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_keypad", "session", item =>
        {
            var kp = new Keypad(item.In.Str("pre"), item.In.Long("lo"), item.In.Long("hi"), item.In.Long("start"));
            int mirrored = 0;
            kp.Mirror = _ => mirrored++;
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "key":
                        int before = mirrored;
                        kp.OnKey(op.Long(1), op.Str(2), op.Long(3));
                        Assert.That(mirrored, Is.EqualTo(before + 1), "on_key mirrors the player's LED once (btn.mirror)");
                        break;
                    case "used": kp.Used(op.Long(1)); break;
                    case "ok": res = new List<object> { kp.Value(op.Long(1)), kp.Ok(op.Long(1), op.Long(2)) }; break;
                    default: res = kp.Handles(op.Str(1)); break;
                }
                steps.Add(new
                {
                    res,
                    pend = kp.Pend.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
                    typing = kp.Typing.Keys(),
                });
            }
            return steps;
        });
    }
}
