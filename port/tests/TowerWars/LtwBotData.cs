// Readers / writers for the ltw_bots golden data (tools/port_export/ltw_bots.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class LtwBotData
    {
        public static LtwBotAct? Act(JsonElement a) => a.GetArrayLength() == 0 ? null : new LtwBotAct
        {
            Do = a.Str(0), Cell = a.Int(1), Kind = a.Int(2), At = new Vector2((float)a.Double(3), (float)a.Double(4)), B = a.Int(5),
        };

        public static LtwBrain? Brain(JsonElement b)
        {
            if (!b.EnumerateObject().Any())
                return null;
            return new LtwBrain
            {
                Think = b.Double("think"), Plan = b.List("plan").Select(p => (p.Int(0), p.Int(1))).ToList(), Pi = b.Int("pi"),
                Skill = b.Double("skill"), Act = Act(b.Get("act")), Walk = b.Double("walk"),
                Fav = b.Has("fav") ? b.IntList("fav") : null,
            };
        }

        public static List<object> ActOut(LtwBotAct? a) => a == null ? new List<object>()
            : new List<object> { a.Do, a.Cell, a.Kind, (double)a.At.X, (double)a.At.Y, a.B };

        public static List<object?> BrainOut(LtwBrain? b) => b == null ? new List<object?>() : new List<object?>
        {
            b.Think, b.Pi, b.Skill, b.Walk, ActOut(b.Act), b.Fav?.ToList(), b.Plan.Count,
            b.Plan.Take(3).Select(p => (object)new List<int> { p.Cell, p.Kind }).ToList(),
        };

        /// <summary>The bots (LtwBots, no bodies) with each yard's brain from the input lanes.</summary>
        public static LtwBots Bots(LtwMatch m, JsonElement inp, bool botsOn = true)
        {
            var bots = new LtwBots(m, null, botsOn);
            int i = 0;
            foreach (var e in inp.List("lanes"))
            {
                if (e.Has("brain"))
                {
                    var b = Brain(e.Get("brain"));
                    if (b != null)
                        bots.Brains[i] = b;
                }
                i++;
            }
            return bots;
        }

        /// <summary>A match from ltw_bots.gd _match (LtwBuildData.Match + sent_gold + seed).</summary>
        public static LtwMatch Match(JsonElement inp)
        {
            var m = LtwBuildData.Match(inp);
            if (inp.Has("sent_gold"))
                foreach (var p in inp.List("sent_gold"))
                    m.SentGold[p.Long(0)] = p.Long(1);
            if (inp.Has("seed"))
                m.Rand = new GodotGlobalRandom(inp.Long("seed"));
            return m;
        }
    }
}
