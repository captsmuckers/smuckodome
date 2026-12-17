using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:809-813 pname_of (a person's name: m.Names, as mode.pname_of).</summary>
        public static string PnameOf(TltwMatch m, long pid)
        {
            if (pid < 0)
            {
                var s = SlotOfPid(m, pid);
                return s != null ? "Bot " + s.Name : "a bot";
            }
            return m.Names.Get(pid, "someone");
        }

        /// <summary>team_line_tower_wars.gd:1669-1686 _income_tick.</summary>
        public static void IncomeTick(TltwMatch m, double dt)
        {
            m.IncT -= dt;
            if (m.IncT > 0.0)
                return;
            m.IncT = TltwTables.IncomeT / m.Pace;
            double mul = m.Party ? 1.5 : 1.0;
            foreach (var s in m.Slots)
            {
                if (s != null)
                    s.Gold += s.Inc * mul;
            }
            // Economy towers (sunflowers, the snack bar) pay whoever built them.
            foreach (var kv in m.Towers)
            {
                var tw = kv.Value;
                if (tw.K >= 4 && !IsBusy(tw))
                {
                    long g = (long)TltwTables.Num(Ts(tw.K, tw.Lvl).Get("gold", 0L));
                    if (g > 0)
                    {
                        var o = tw.Os >= 0 && tw.Os < m.Slots.Length ? m.Slots[tw.Os] : null;
                        if (o != null)
                            o.Gold += g;
                    }
                }
            }
        }

        /// <summary>team_line_tower_wars.gd:1689-1723 _waves_tick: the neighborhood's waves into every yard.</summary>
        public static void WavesTick(TltwMatch m, double dt)
        {
            m.WaveT -= dt;
            if (m.WaveT > 0.0)
                return;
            m.WaveT = (m.Party ? TltwTables.WaveTParty : TltwTables.WaveT) / m.Pace;
            m.WaveN += 1;
            int w = m.WaveN;
            double hpm = (1.0 + 0.12 * w) * HpMul(m);
            var pack = new List<(int Kind, long Count)>();
            if (w % 7 == 0)
                pack.Add((3, 2 + w / 14));
            else if (w % 5 == 0)
                pack.Add((2, 1 + w / 10));
            else if (w % 3 == 0)
                pack.Add((1, 2 + w / 4));
            else
                pack.Add((0, 3 + w / 2));
            if (w >= 16 && w % 4 == 0)
                pack.Add((4, 1));
            // No clock (owner, 2026-12-03): past OVERTIME_AT the waves bring tier-II pests, and tier III later.
            double t = m.Clock * m.Pace;
            if (t >= TltwTables.OvertimeAt)
                pack.Add((TltwTables.TierN + new[] { 2, 0, 3 }[w % 3], 1 + (long)((t - TltwTables.OvertimeAt) / 300.0)));
            if (t >= TltwTables.OvertimeAt + 300.0 && w % 2 == 0)
                pack.Add((2 * TltwTables.TierN + new[] { 2, 0, 1 }[w % 3], 1));
            for (int L = 0; L < m.Slots.Length; L++)
            {
                if (m.Slots[L] == null)
                    continue;
                foreach (var pk in pack)
                {
                    for (long n = 0; n < pk.Count; n++)
                        Queue(m, L, pk.Kind, 2, 0, pk.Kind != 4 ? hpm : HpMul(m));
                }
            }
            var names = new List<string>();
            foreach (var pk in pack)
                names.Add(GdFormat.F("%d %s", pk.Count, TltwTables.Creeps[pk.Kind].Name));
            m.Said.Add(GdFormat.F("NEIGHBORHOOD WAVE %d: %s in every yard", w, string.Join(", ", names)));
        }

        /// <summary>team_line_tower_wars.gd:1727-1755 _hoa: HOA board item k for team t. game.sfx is left out.</summary>
        public static string Hoa(TltwMatch m, TltwSlot s, int t, int k)
        {
            switch (k)
            {
                case 0:
                    if (m.Pressure[t] >= 3)
                        return "maxed";
                    return Chip(m, s, t, 0, HoaPrice(TltwTables.PressureCost[(int)m.Pressure[t]], m.TeamSize));
                case 1:
                    if (m.FlamingosBought[t] >= TltwTables.FlamingoMax)
                        return "no room on the lawn";
                    return Chip(m, s, t, 1, HoaPrice(TltwTables.FlamingoCost, m.TeamSize));
                case 2:
                    if (m.Clock < TltwTables.PartyAtUnlock / m.Pace)
                        return "unlocks at 3:00";
                    return Chip(m, s, t, 2, HoaPrice(TltwTables.PartyCost, m.TeamSize));
                case 3:
                    TltwSlot? poor = null;
                    foreach (var x in m.Slots)
                    {
                        if (x != null && x != s && x.L / TltwGrid.MaxLanes == t && (poor == null || x.Gold < poor.Gold))
                            poor = x;
                    }
                    if (poor == null || s.Gold < 1.0)
                        return "nobody to help";
                    double g = Math.Min((double)TltwTables.Gift, Math.Floor(s.Gold));
                    s.Gold -= g;
                    poor.Gold += g;
                    m.Chipped[s.Pid] = m.Chipped.Get(s.Pid, 0) + (long)g;
                    foreach (long q in new[] { s.Pid, poor.Pid })
                        m.SfxTo?.Invoke("cash", q);   // the gift: both hear the till (:1752-1753)
                    m.Said.Add(GdFormat.F("%s gave $%d to %s", PnameOf(m, s.Pid), (long)g, OwnerName(m, poor.L)));
                    break;
            }
            return "";
        }

        /// <summary>team_line_tower_wars.gd:1759-1760 hoa_price.</summary>
        public static long HoaPrice(long baseCost, long ts)
        {
            return Math.Max(20, (long)Math.Round(baseCost * Math.Max(1.0, (double)ts) / 3.0 / 10.0, MidpointRounding.AwayFromZero) * 10);
        }

        /// <summary>team_line_tower_wars.gd:1763-1803 _chip: s chips in for HOA item k.</summary>
        public static string Chip(TltwMatch m, TltwSlot s, int t, int k, long cost)
        {
            long need = cost - m.HoaFund[t][k];
            long give = Math.Min(need, Math.Min(TltwTables.Chip, (long)s.Gold));
            if (give < 1)
                return "no gold";
            s.Gold -= give;
            m.HoaFund[t][k] += give;
            m.Chipped[s.Pid] = m.Chipped.Get(s.Pid, 0) + give;
            if (k == 2)
                s.Inc += Math.Max(1, give / 25);   // a team send raises the income of whoever paid for it
            if (m.HoaFund[t][k] < cost)
                return "";
            m.HoaFund[t][k] = 0;
            switch (k)
            {
                case 0:
                    m.Pressure[t] += 1;
                    m.Said.Add(GdFormat.F("%s: WATER PRESSURE %d! All their towers hit %d%% harder", TltwTables.TeamNames[t], m.Pressure[t], (long)(TltwTables.PressureBonus * 100 * m.Pressure[t])));
                    break;
                case 1:
                    m.FlamingosBought[t] += 1;
                    m.Tlives[t] += TltwTables.FlamingoAdd;
                    m.MaxLives[t] += TltwTables.FlamingoAdd;
                    m.Said.Add(GdFormat.F("%s planted %d more flamingos", TltwTables.TeamNames[t], TltwTables.FlamingoAdd));
                    break;
                case 2:
                    int e = 1 - t;
                    for (int i = 0; i < TltwGrid.MaxLanes; i++)
                    {
                        int L = e * TltwGrid.MaxLanes + i;
                        if (m.Slots[L] == null)
                            continue;
                        for (int n = 0; n < 5; n++)
                            Queue(m, L, 0, t, s.Pid, HpMul(m) * 1.5);
                        for (int n = 0; n < 2; n++)
                            Queue(m, L, 1, t, s.Pid, HpMul(m) * 1.5);
                        if (m.Clock > 360.0 / m.Pace)
                            Queue(m, L, 2, t, s.Pid, HpMul(m));
                        m.LaneLog[L].Insert(0, GdFormat.F("%s BLOCK PARTY", TltwTables.TeamNames[t]));
                    }
                    m.Feed.Insert(0, (t, GdFormat.F("%s threw a BLOCK PARTY: pests in every %s yard!", TltwTables.TeamNames[t], TltwTables.TeamNames[e])));
                    m.Said.Add(GdFormat.F("%s threw a BLOCK PARTY! Pests in every %s yard", TltwTables.TeamNames[t], TltwTables.TeamNames[e]));
                    break;
            }
            return "";
        }
    }
}