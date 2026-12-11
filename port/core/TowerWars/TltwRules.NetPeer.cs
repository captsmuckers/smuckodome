using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3825-3829 (the start of _send_state): the text part: names, send logs, feed.</summary>
        public static TltwText TextPart(TltwClientState cs)
        {
            var text = new TltwText { Feed = cs.Feed! };
            foreach (var kv in cs.Lanes!)
            {
                text.Names[kv.Key] = kv.Value.Name;
                text.Logs[kv.Key] = kv.Value.Log;
            }
            return text;
        }

        /// <summary>team_line_tower_wars.gd:3864-3884 _peer_state: the state packed for one peer.</summary>
        public static TltwClientState PeerState(TltwClientState cs, long pid)
        {
            var d = new TltwClientState
            {
                Ts = cs.Ts,
                IncT = cs.IncT,
                Unl = cs.Unl,
                Pace = cs.Pace,
                PartyUnl = cs.PartyUnl,
                WaveT = cs.WaveT,
                WaveN = cs.WaveN,
                Party = cs.Party,
                El = cs.El,
                Pick = cs.Pick,
            };   // (d.erase("feed") / d.erase("lanes"): Lanes, Team and Feed stay null; "team" becomes the packed ints)
            if (cs.Me.Has(pid))
            {
                var r = cs.Me[pid];
                d.Me[pid] = new TltwMeRow
                {
                    Gold = r.Gold,
                    Inc = r.Inc,
                    Kit = r.Kit,
                    L = r.L,
                    Stock = r.Stock,
                    Refill = r.Refill,
                    Res = new List<long>(r.Res),
                    ResLeft = new List<long>(r.ResLeft),
                    Race = r.Race,
                };
            }
            var ln = new int[cs.Lanes!.Count * 5];
            int i = 0;
            foreach (var kv in cs.Lanes)
            {
                var row = kv.Value;
                ln[i++] = kv.Key;
                ln[i++] = (int)row.Pid;
                ln[i++] = (int)row.N;
                ln[i++] = (int)row.Q | ((row.Race + 1) << 20);   // (the race rides in the queue count's high bits)
                ln[i++] = (int)row.Inc;
            }
            d.Ln = ln;
            var tm = new int[cs.Team!.Count * 9];
            int j = 0;
            foreach (var row in cs.Team)
            {
                tm[j++] = (int)row.Lives;
                tm[j++] = (int)row.Max;
                tm[j++] = (int)row.Pressure;
                tm[j++] = (int)row.Flamingos;
                tm[j++] = (int)row.Fund[0];
                tm[j++] = (int)row.Fund[1];
                tm[j++] = (int)row.Fund[2];
                tm[j++] = (int)row.Inc;
                tm[j++] = (int)row.N;
            }
            d.TeamPacked = tm;
            return d;
        }
    }
}