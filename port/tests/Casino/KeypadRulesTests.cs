// scripts/lobby/casino/keypad.gd:73-93 apply / valid and buttons.gd:311-316 place_of -> port/core/Casino/Keypad.Rules.cs,
// ButtonRules.cs, against golden/casino_keypad (tools/port_export/casino_keypad.gd). Card P4-CAS-08a.
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class KeypadRulesTests
    {
        [Test]
        public void Apply() => Golden.Run("casino_keypad", "apply", item =>
        {
            long lo = item.In.Long("lo"), hi = item.In.Long("hi"), chips = item.In.Long("chips"), v0 = item.In.Long("v");
            long v = Keypad.Apply(v0, item.In.Str("k"), lo, hi, chips);
            return new { v, valid = Keypad.Valid(v, lo, hi, chips), valid_in = Keypad.Valid(v0, lo, hi, chips) };
        });

        [Test]
        public void PlaceOf() => Golden.Run("casino_keypad", "place_of", item => ButtonRules.PlaceOf(item.In.Str("bid")));
    }
}
