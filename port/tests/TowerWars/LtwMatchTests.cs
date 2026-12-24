// scripts/modes/line_tower_wars.gd:1938-1995 _sim / _check_end / _last_out / _best_of -> port/core/TowerWars/LtwRules.Match.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-10b. Every rule of the match runs here.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwMatchTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "sim", item =>
        {
            var m = LtwBuildData.Match(item.In);
            m.RushN = item.In.Int("rush_n");
            m.RushT = item.In.Double("rush_t");
            m.IncomeT = item.In.Double("income_t");
            m.Winner = item.In.Int("winner");
            m.HadHumans = item.In.Bool("had_humans");
            m.Autopilot = item.In.Bool("autopilot");
            m.Quiet = item.In.Bool("quiet");
            m.TimeLeft = item.In.Double("time_left");
            m.Rand = new GodotGlobalRandom(item.In.Long("seed"));
            var steps = new List<object>();
            foreach (var dt in item.In.DoubleList("ops"))
            {
                LtwRules.Sim(m, dt);
                LtwRules.CheckEnd(m);
                var out_ = LtwBuildData.MatchOut(m);
                out_["winner"] = m.Winner;
                out_["over_why"] = m.OverWhy;
                out_["clock"] = m.Clock;
                out_["time_left"] = m.TimeLeft;
                out_["rush"] = new List<object> { m.RushN, m.RushT, m.IncomeT };
                steps.Add(out_);
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
