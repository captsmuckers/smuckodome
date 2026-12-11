using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3769-3804 _client_state: everything the HUD reads (it also runs _stock_init / _res_init on every slot).</summary>
        public static TltwClientState ClientState(TltwMatch m)
        {
            var cs = new TltwClientState
            {
                Lanes = new GdDict<int, TltwLaneRow>(),
                Team = new List<TltwTeamRow>(),
                Feed = new List<(int T, string Line)>(m.Feed),   // feed.duplicate(true)
            };
            for (int L = 0; L < m.Slots.Length; L++)
            {
                var s = m.Slots[L];
                if (s == null)
                    continue;
                StockInit(s);
                var stT = s.StT!;
                var refill = new byte[TltwTables.Creeps.Length];   // PackedByteArray(rf): keeps the low 8 bits
                for (int k = 0; k < TltwTables.Creeps.Length; k++)
                    refill[k] = (byte)(int)(stT[k] / TltwTables.Creeps[k].Rs * 100.0);
                ResInit(s);
                var res = s.Res!;
                var resT = s.ResT!;
                var resLeft = new List<long>();
                for (int j = 0; j < Races.Slots; j++)   // (your race's towers, by card slot)
                {
                    int k = KindFor(Math.Max(0, s.Race), j);
                    resLeft.Add(k >= 0 && res[k] == 1 ? (long)Math.Ceiling(resT[k] / m.Pace) : 0);
                }
                var rs = new List<long>();
                for (int j = 0; j < Races.Slots; j++)
                {
                    int kk = KindFor(Math.Max(0, s.Race), j);
                    rs.Add(kk >= 0 ? res[kk] : 0);
                }
                var stockList = s.Stock!;
                var stock = new byte[stockList.Count];
                for (int k = 0; k < stockList.Count; k++)
                    stock[k] = (byte)stockList[k];
                var me = new TltwMeRow
                {
                    Gold = (long)s.Gold,
                    Inc = (long)(s.Inc * (m.Party ? 1.5 : 1.0)),
                    Kit = s.Kit,
                    L = L,
                    Stock = stock,
                    Refill = refill,
                    Res = rs,
                    ResLeft = resLeft,
                    Race = s.Race,
                };
                cs.Me[s.Pid] = me;
                cs.Lanes[L] = new TltwLaneRow
                {
                    Name = OwnerName(m, L),
                    Pid = s.Pid,
                    N = m.LaneN[L],
                    Q = m.LaneQ[L].Count,
                    Log = new List<string>(m.LaneLog[L]),   // lane_log[L].duplicate()
                    Inc = me.Inc,
                    Race = RaceShown(m, s),
                };
            }
            for (int t = 0; t < 2; t++)
            {
                long inc = 0;
                long cn = 0;
                for (int L = t * TltwGrid.MaxLanes; L < (t + 1) * TltwGrid.MaxLanes; L++)
                {
                    var s = m.Slots[L];
                    if (s != null)
                    {
                        inc += s.Inc;
                        cn += m.LaneN[L];
                    }
                }
                cs.Team.Add(new TltwTeamRow
                {
                    Lives = m.Tlives[t],
                    Max = m.MaxLives[t],
                    Pressure = m.Pressure[t],
                    Flamingos = m.FlamingosBought[t],
                    Fund = (long[])m.HoaFund[t].Clone(),   // hoa_fund[t].duplicate()
                    Inc = inc,
                    N = cn,
                });
            }
            var unl = new int[TltwTables.Creeps.Length];   // (packed: 15 kinds, tltw_net budget)
            for (int k = 0; k < TltwTables.Creeps.Length; k++)
                unl[k] = (int)Math.Max(0, Math.Ceiling(UnlockAt(m, k) - m.Clock));
            cs.Unl = unl;
            cs.Ts = m.TeamSize;
            cs.IncT = (long)Math.Ceiling(m.IncT);
            cs.Pace = m.Pace;
            cs.PartyUnl = (long)Math.Max(0, Math.Ceiling(TltwTables.PartyAtUnlock / m.Pace - m.Clock));
            cs.WaveT = (long)Math.Ceiling(m.WaveT);
            cs.WaveN = m.WaveN + 1;
            cs.Party = m.Party;
            cs.El = (long)(m.Clock * m.Pace);
            if (m.Picking)
                cs.Pick = (long)Math.Ceiling(m.PickT);
            return cs;
        }
    }
}