// Readers / writers for golden tltw_more/net (tools/port_export/tltw_more.gd _net, _cs_json, _text_json).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class TltwNetData
    {
        static List<int> B(byte[] b) => b.Select(x => (int)x).ToList();

        public static Dictionary<string, object?> CsJson(TltwClientState cs)
        {
            var d = new Dictionary<string, object?>
            {
                ["ts"] = cs.Ts, ["inc_t"] = cs.IncT, ["unl"] = cs.Unl.ToList(), ["pace"] = cs.Pace, ["party_unl"] = cs.PartyUnl, ["wave_t"] = cs.WaveT,
                ["wave_n"] = cs.WaveN, ["party"] = cs.Party, ["el"] = cs.El,
                ["me"] = cs.Me.Select(kv => (object)new List<object>
                {
                    kv.Key, new List<object> { kv.Value.Gold, kv.Value.Inc, kv.Value.Kit, kv.Value.L, B(kv.Value.Stock), B(kv.Value.Refill),
                        kv.Value.Res.ToList(), kv.Value.ResLeft.ToList(), kv.Value.Race },
                }).ToList(),
            };
            if (cs.Team != null)
                d["team"] = cs.Team.Select(r => (object)new List<object> { r.Lives, r.Max, r.Pressure, r.Flamingos, r.Fund.ToList(), r.Inc, r.N }).ToList();
            if (cs.TeamPacked != null)
                d["team"] = cs.TeamPacked.ToList();
            if (cs.Ln != null)
                d["ln"] = cs.Ln.ToList();
            if (cs.Lanes != null)
                d["lanes"] = cs.Lanes.Select(kv => (object)new List<object>
                {
                    kv.Key, new List<object> { kv.Value.Name, kv.Value.Pid, kv.Value.N, kv.Value.Q, kv.Value.Log.ToList(), kv.Value.Inc, kv.Value.Race },
                }).ToList();
            if (cs.Feed != null)
                d["feed"] = cs.Feed.Select(f => (object)new List<object> { f.T, f.Line }).ToList();
            if (cs.Pick != null)
                d["pick"] = cs.Pick.Value;
            return d;
        }

        public static Dictionary<string, object?> TextJson(TltwText t) => new Dictionary<string, object?>
        {
            ["names"] = t.Names.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["logs"] = t.Logs.Select(kv => (object)new List<object> { kv.Key, kv.Value.ToList() }).ToList(),
            ["feed"] = t.Feed.Select(f => (object)new List<object> { f.T, f.Line }).ToList(),
        };

        public static TltwMatch Match(GoldenItem item)
        {
            var m = TltwMoreData.Match(item.In);
            m.Shots = item.In.IntList("shots_in");
            return m;
        }
    }
}
