// Shared readers / writers for the ltw_rules golden data (tools/port_export/ltw_rules.gd).
using System.Collections.Generic;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class LtwTestData
    {
        public static LtwPest Pest(JsonElement e) => new LtwPest
        {
            Id = e.Int("id"), Lane = e.Int("lane"), K = e.Int("k"), X = e.Double("x"), Z = e.Double("z"), Hp = e.Double("hp"),
            Max = e.Double("max"), Slow = e.Double("slow"), SlowT = e.Double("slow_t"), From = e.Int("from"), Hop = e.Double("hop"),
            Imm = e.Double("imm"), Dot = e.Double("dot"), DotT = e.Double("dot_t"), DotBy = e.Int("dot_by"), Amp = e.Double("amp"),
            AmpT = e.Double("amp_t"), StunT = e.Double("stun_t"), StunImm = e.Double("stun_imm"),
        };

        public static Dictionary<string, object?> PestOut(LtwPest d) => new Dictionary<string, object?>
        {
            ["id"] = d.Id, ["lane"] = d.Lane, ["k"] = d.K, ["x"] = d.X, ["z"] = d.Z, ["hp"] = d.Hp, ["max"] = d.Max, ["slow"] = d.Slow,
            ["slow_t"] = d.SlowT, ["from"] = d.From, ["hop"] = d.Hop, ["imm"] = d.Imm, ["dot"] = d.Dot, ["dot_t"] = d.DotT,
            ["dot_by"] = d.DotBy, ["amp"] = d.Amp, ["amp_t"] = d.AmpT, ["stun_t"] = d.StunT, ["stun_imm"] = d.StunImm,
        };

        /// <summary>A stat dictionary from JSON: ints -> long, floats -> double (as GDScript stores them).</summary>
        public static GdDict<string, object?> Stat(JsonElement e)
        {
            var d = new GdDict<string, object?>();
            foreach (var p in e.EnumerateObject())
                d[p.Name] = p.Value.ToObject();
            return d;
        }
    }
}
