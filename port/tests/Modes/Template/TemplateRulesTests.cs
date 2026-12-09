// games/_template/game.gd (pure parts) -> port/core/Modes/Template/TemplateRules.cs,
// against golden/template (tools/port_export/template.gd).
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Template;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.Template
{
    public class TemplateRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("template", "consts", item => new
        {
            pool = ModeJson.V3(TemplateRules.Pool),
            pool_r = TemplateRules.PoolR,
            arena = TemplateRules.Arena,
            round_time = TemplateRules.RoundTime,
        });

        [Test]
        public void Spawn() => Golden.Run("template", "spawn", item => new
        {
            pos = ModeJson.V3(TemplateRules.RoundSpawn(item.In.Int("i"), item.In.Int("n"))),
        }, Tol.Float32);

        [Test]
        public void Tick() => Golden.Run("template", "tick", item =>
        {
            var bodies = new List<(int, Vector3)>();
            foreach (var b in item.In.List("bodies"))
                bodies.Add((b[0].GetInt32(), ModeJson.Vec(b[1])));
            var added = new List<object>();
            TemplateRules.RoundTick(bodies, item.In.Double("dt"), (pid, n) => added.Add(new object[] { pid, n }));
            return new { added };
        }, Tol.Exact);

        [Test]
        public void Lines() => Golden.Run("template", "lines", item =>
        {
            var pts = new GdDict<int, double>();
            foreach (var p in item.In.List("points"))
                pts[p[0].GetInt32()] = p[1].GetDouble();
            var names = new Dictionary<int, string>();
            foreach (var n in item.In.List("names"))
                if (n[1].GetInt32() != 2)
                    names[n[0].GetInt32()] = n[2].GetString()!;
            return new { lines = TemplateRules.RoundLines(pts, pid => names.TryGetValue(pid, out var s) ? s : "someone") };
        });

        [Test]
        public void Bots() => Golden.Run("template", "bots", item =>
        {
            Vector3? pos = item.In.Bool("has") ? ModeJson.Vec(item.In.Get("pos")) : (Vector3?)null;
            return new { frame = ModeJson.Frame(TemplateRules.BotInput(item.In.Int("pid"), item.In.Double("t"), pos)) };
        }, Tol.Float32);
    }
}
