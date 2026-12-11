using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3887-3908 _c_state: a peer's packed state back into the client state, with the last text part. Changes and returns d. Leave out _cs / _state_sounds.</summary>
        public static TltwClientState UnpackState(TltwClientState d, TltwText text)
        {
            // (for pid in d.me: r[6] = Array(r[6]); r[7] = Array(r[7]): the me rows stay as they are;
            //  Stock / Refill / Res / ResLeft already are the arrays they were packed from)
            var lanes = new GdDict<int, TltwLaneRow>();
            var ln = d.Ln!;
            for (int i = 0; i < ln.Length - 4; i += 5)   // range(0, ln.size() - 4, 5)
            {
                int L = ln[i];
                lanes[L] = new TltwLaneRow
                {
                    Name = text.Names.Get(L, ""),
                    Pid = ln[i + 1],
                    N = ln[i + 2],
                    Q = ln[i + 3] & 0xFFFFF,
                    Log = text.Logs.Get(L, new List<string>()),
                    Inc = ln[i + 4],
                    Race = (ln[i + 3] >> 20) - 1,
                };
            }
            d.Ln = null;   // d.erase("ln")
            d.Lanes = lanes;
            var tm = new List<TltwTeamRow>();
            var tp = d.TeamPacked!;
            for (int i = 0; i < tp.Length - 8; i += 9)   // range(0, tp.size() - 8, 9)
            {
                tm.Add(new TltwTeamRow
                {
                    Lives = tp[i],
                    Max = tp[i + 1],
                    Pressure = tp[i + 2],
                    Flamingos = tp[i + 3],
                    Fund = new long[] { tp[i + 4], tp[i + 5], tp[i + 6] },
                    Inc = tp[i + 7],
                    N = tp[i + 8],
                });
            }
            d.TeamPacked = null;
            d.Team = tm;
            d.Feed = text.Feed;   // d.feed = _text.get("feed", [])
            return d;
        }
    }
}
