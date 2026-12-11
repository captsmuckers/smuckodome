using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// More team_line_tower_wars.gd labs (the server halves): tltw_work (:4420-4527: a construction site that doesn't
    /// fire, cancel refunds, upgrades after UP_T, group orders through the many-request; the HUD's drag box and
    /// double-click are the PC handoff's), tltw_branch (:4582-4646: research before a branch, the
    /// BUG ZAPPER / BOUNCE HOUSE / SOAKER CANNON specials), tltw_send (:4650-4713: sends across from the yard
    /// you stand in, the BLOCK PARTY chip), tltw_races (:5034-5127: every race's specials land),
    /// tltw_6v6 (:4135-4146: 16 yards, perf and packet sizes).
    /// </summary>
    public sealed partial class TltwMode
    {
        TltwCreep? _labG;

        /// <summary>team_line_tower_wars.gd:4410-4417 _lab_pest: a tough pest (x10 hp, a wave's) placed at a point.</summary>
        TltwCreep? LabPest(int L, int k, Vec2 at)
        {
            var m = M!;
            TltwRules.SpawnCreep(m, L, k, 2, 0, 10.0);
            int id = m.NextId > 1 ? m.NextId - 1 : 65000;
            if (!m.Creeps.TryGetValue(id, out var cr))
                return null;
            cr.X = at.X;
            cr.Z = at.Y;
            cr.Wx = at.X;
            cr.Wz = at.Y;
            return cr;
        }

        /// <summary>The busy byte a client sees on the tower prop at key (its "tw" spawn data [L, ci, k, lvl, owner, busy];
        /// team_line_tower_wars.gd:2544 _busy reads the same from _occ).</summary>
        int SeenBusy(int key)
        {
            if (!M!.Towers.TryGetValue(key, out var tw) || !_eids.TryGetValue(tw.Eid, out var eid))
                return 0;
            if (!Game.Entities.TryGetValue(eid, out var e) || !(e is PropBody pb) || !pb.Data.TryGetValue("tw", out var v) || !(v is List<object?> l) || l.Count < 6)
                return 0;
            return (int)GdVar.Int(l[5]);
        }

        double _labT0;
        void Step(int n)
        {
            _labPhase = n;
            _labT0 = _labClk;
        }

        static long Cost(int k, int i) => ((long[])T.Towers[k]["cost"]!)[i];

        /// <summary>team_line_tower_wars.gd:4423-4527 _lab_work. Unity: phases 0-2 as Godot; the HUD's drag box (box_selected,
        /// box_kind), key 1 / 2 2 and the double-click (dbl_selected, still_selected) are the PC handoff's, so the group
        /// upgrade and sell go in as the one many-request the HUD sends (SrvReqMany).</summary>
        void LabWork()
        {
            var m = M!;
            var s = HostSlot();
            if (s == null)
            {
                if (_labClk > 6.0)
                {
                    LabM["ok"] = false;
                    LabM["why"] = "no slot";
                    Finish();
                }
                return;
            }
            int L = s.L;
            double t = _labClk - _labT0;
            int c1 = 3 * G.Cols + 3;
            int k1 = L * G.N + c1;
            const int row = 9;
            var hoses = new int[6];
            for (int col = 1; col <= 6; col++)
                hoses[col - 1] = L * G.N + row * G.Cols + col;
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.8)
                    {
                        s.Gold = 3000.0;
                        TltwRules.Build(m, s, L, c1, 2);
                        Drain();
                        var tw = m.Towers[k1];
                        LabM["site_busy"] = TltwRules.IsBusy(tw) && tw.Busy == 1 && m.Grid[L][c1] == 3;
                        _labG = LabPest(L, 0, G.CellXz(L, c1 + 1));
                        _labX["hp0"] = _labG!.Hp;
                        _labG.Spd = 0.0;   // (it stands next to the site)
                        TltwRules.Build(m, s, L, c1 + 2, 1);
                        double g0 = s.Gold;
                        TltwRules.Sell(m, s, L * G.N + c1 + 2);
                        Drain();
                        LabM["cancel_build_refund"] = (long)(s.Gold - g0);
                        LabM["cancel_build_gone"] = m.Grid[L][c1 + 2] == 0 && !m.Towers.ContainsKey(L * G.N + c1 + 2);
                        Step(1);
                    }
                    break;
                case 1:
                {
                    var g = _labG!;
                    if (t > 0.6 && !_labX.ContainsKey("seen"))
                    {
                        _labX["seen"] = 1;
                        LabM["client_sees_busy"] = SeenBusy(k1) == 1;
                    }
                    if (t > T.BuildT - 0.4 && !_labX.ContainsKey("mid"))
                    {
                        _labX["mid"] = 1;
                        LabM["no_fire_while_building"] = m.Creeps.ContainsKey(g.Id) && g.Hp >= _labX["hp0"];
                    }
                    if (t > T.BuildT + 1.0)
                    {
                        LabM["built_then_fires"] = !TltwRules.IsBusy(m.Towers[k1]) && (!m.Creeps.ContainsKey(g.Id) || g.Hp < _labX["hp0"]);
                        if (m.Creeps.ContainsKey(g.Id))
                            TltwRules.RemoveCreep(m, g, false);
                        LabM["up_started"] = TltwRules.Upgrade(m, s, k1, 0) == "" && m.Towers[k1].Busy == 2 && m.Towers[k1].Lvl == 1;
                        LabM["up_twice"] = TltwRules.Upgrade(m, s, k1, 0);
                        double g0 = s.Gold;
                        SrvReq(1, ASell, k1);
                        LabM["cancel_up_refund"] = (long)(s.Gold - g0);
                        LabM["cancel_up_kept"] = m.Towers.ContainsKey(k1) && m.Towers[k1].Lvl == 1 && !TltwRules.IsBusy(m.Towers[k1]);
                        TltwRules.Upgrade(m, s, k1, 0);
                        Drain();
                        Step(2);
                    }
                    break;
                }
                case 2:
                    if (t > 0.5 && !_labX.ContainsKey("up_mid"))
                    {
                        _labX["up_mid"] = 1;
                        LabM["up_level_during"] = (long)m.Towers[k1].Lvl;
                    }
                    if (t > T.UpT[2] + 0.4)
                    {
                        LabM["up_level_after"] = (long)m.Towers[k1].Lvl;
                        LabM["up_spent"] = m.Towers[k1].Spent;
                        m.BuildNow = true;
                        for (int col = 1; col <= 6; col++)
                            TltwRules.Build(m, s, L, row * G.Cols + col, 0);
                        m.BuildNow = false;
                        Drain();
                        Step(3);
                    }
                    break;
                case 3:
                    if (t > 0.4)
                    {
                        // (Godot: a drag box over the wall selects the 6 hoses, then 1: one many-request)
                        _labX["g1"] = s.Gold;
                        SrvReqMany(1, AUpgrade, hoses);
                        Step(4);
                    }
                    break;
                case 4:
                    if (t > 0.3)
                    {
                        int n = 0;
                        foreach (int key in hoses)
                            if (m.Towers.TryGetValue(key, out var tw) && tw.Busy == 2)
                                n++;
                        LabM["group_upgrading"] = (long)n;
                        LabM["group_paid"] = (long)(_labX["g1"] - s.Gold);
                        Step(5);
                    }
                    break;
                case 5:
                    if (t > T.UpT[2] + 0.6)
                    {
                        int n = 0;
                        foreach (int key in hoses)
                            if (m.Towers.TryGetValue(key, out var tw) && tw.Lvl == 2)
                                n++;
                        LabM["group_level2"] = (long)n;
                        SrvReqMany(1, ASell, hoses);   // (Godot: 2 2 on the selection)
                        Step(6);
                    }
                    break;
                case 6:
                    if (t > 0.5)
                    {
                        int n = 0;
                        for (int col = 1; col <= 6; col++)
                            if (m.Grid[L][row * G.Cols + col] != 0)
                                n++;
                        LabM["group_left_after_sell"] = (long)n;
                        LabM["ok"] = (bool)LabM["site_busy"]! && GdVar.Int(LabM["cancel_build_refund"]) == Cost(1, 0) && (bool)LabM["cancel_build_gone"]!
                            && (bool)LabM["client_sees_busy"]! && (bool)LabM["no_fire_while_building"]! && (bool)LabM["built_then_fires"]! && (bool)LabM["up_started"]!
                            && (string)LabM["up_twice"]! == "already upgrading" && GdVar.Int(LabM["cancel_up_refund"]) == Cost(2, 1) && (bool)LabM["cancel_up_kept"]!
                            && GdVar.Int(LabM["up_level_during"]) == 1 && GdVar.Int(LabM["up_level_after"]) == 2 && GdVar.Int(LabM["up_spent"]) == Cost(2, 0) + Cost(2, 1)
                            && GdVar.Int(LabM["group_upgrading"]) == 6 && GdVar.Int(LabM["group_paid"]) == 6 * Cost(0, 1) && GdVar.Int(LabM["group_level2"]) == 6
                            && GdVar.Int(LabM["group_left_after_sell"]) == 0;
                        Finish();
                    }
                    break;
            }
        }

        void RemoveIf(TltwCreep? cr)
        {
            if (cr != null && M!.Creeps.ContainsKey(cr.Id))
                TltwRules.RemoveCreep(M, cr, false);
        }

        static string NameOf(int k, int lvl) => (string)TltwRules.Ts(k, lvl)["name"]!;

        /// <summary>team_line_tower_wars.gd:4582-4646 _lab_branch: no branch before the research (through the card's
        /// requests), then a BUG ZAPPER chains 3 pests, a BOUNCE HOUSE throws back 2 gnomes, a SOAKER CANNON chills a
        /// mower.</summary>
        void LabBranch()
        {
            var m = M!;
            var s = HostSlot();
            if (s == null)
                return;
            int L = s.L;
            int kz = L * G.N + 8 * G.Cols + 3, kt = L * G.N + 3 * G.Cols + 3, kh = L * G.N + 13 * G.Cols + 3;
            if (_labPhase == 0 && _labClk > 0.5)
            {
                _labPhase = 1;
                s.Gold = 9999.0;
                foreach (var (key, k) in new[] { (kz, 2), (kt, 3), (kh, 0) })
                {
                    TltwRules.Build(m, s, L, key % G.N, k);
                    TltwRules.Upgrade(m, s, key, 0);
                    TltwRules.Upgrade(m, s, key, 0);
                }
                LabM["before_research"] = TltwRules.Upgrade(m, s, kz, 1);
                LabM["research"] = SrvReq(1, AResearch + 2, 0);
                LabM["again"] = TltwRules.Research(m, s, 2);
                TltwRules.Research(m, s, 3);
                TltwRules.Research(m, s, 0);
                for (int k = 0; k < T.Towers.Count; k++)
                    if (s.Res![k] == 1)
                        s.ResT![k] = 0.1;
                Drain();
                _labX["clk"] = _labClk;
            }
            else if (_labPhase == 1 && _labClk - _labX["clk"] > 0.6)
            {
                _labPhase = 2;
                LabM["researched"] = new List<object?> { s.Res![2], s.Res[3], s.Res[0] };
                LabM["branch_req"] = SrvReq(1, AUpgrade, kz + 2 * G.MaxLanes * G.N);
                TltwRules.Upgrade(m, s, kt, 0);
                TltwRules.Upgrade(m, s, kh, 1);
                int lz = m.Towers[kz].Lvl, lt = m.Towers[kt].Lvl, lh = m.Towers[kh].Lvl;
                LabM["levels"] = new List<object?> { (long)lz, (long)lt, (long)lh };
                LabM["names"] = new List<object?> { NameOf(2, lz), NameOf(3, lt), NameOf(0, lh) };
                LabM["maxed"] = TltwRules.Upgrade(m, s, kz, 0);
                foreach (var tw in m.Towers.Values())
                    tw.Cd = 9.0;
                // Zapper: 2 raccoons + a drone next to it, one shot.
                var at = m.Towers[kz].Pos;
                var ps = new[] { LabPest(L, 1, at + new Vec2(1.2f, 0)), LabPest(L, 1, at + new Vec2(-1.2f, 0)), LabPest(L, 3, at + new Vec2(0, 1.2f)) };
                m.Towers[kz].Cd = 0.0;
                TltwRules.TowersTick(m, 0.016);
                int hurt = 0;
                foreach (var cr in ps)
                {
                    if (cr != null && (!m.Creeps.ContainsKey(cr.Id) || cr.Hp < cr.Mx))
                        hurt++;
                    RemoveIf(cr);
                }
                LabM["zapped"] = (long)hurt;
                m.Towers[kz].Cd = 9.0;
                // Bounce house: two gnomes in range both fly back.
                var bt = m.Towers[kt].Pos;
                var g1 = LabPest(L, 0, bt + new Vec2(0, 1.0f));
                var g2 = LabPest(L, 0, bt + new Vec2(0.8f, 1.0f));
                m.Towers[kt].Cd = 0.0;
                TltwRules.TowersTick(m, 0.016);
                LabM["bounced"] = (long)((g1?.B != null ? 1 : 0) + (g2?.B != null ? 1 : 0));
                RemoveIf(g1);
                RemoveIf(g2);
                m.Towers[kt].Cd = 9.0;
                // Soaker cannon: a mower gets chilled.
                var mw = LabPest(L, 2, m.Towers[kh].Pos + new Vec2(1.2f, 0));
                m.Towers[kh].Cd = 0.0;
                TltwRules.TowersTick(m, 0.016);
                LabM["chilled"] = mw != null && mw.SlowT > 0.0 && mw.SlowF > 0.3;
                RemoveIf(mw);
                Drain();
                var rs = (List<object?>)LabM["researched"]!;
                var lv = (List<object?>)LabM["levels"]!;
                LabM["ok"] = (string)LabM["before_research"]! == "research it first" && (string)LabM["research"]! == "" && (string)LabM["again"]! != ""
                    && GdVar.Int(rs[0]) == 2 && GdVar.Int(rs[1]) == 2 && GdVar.Int(rs[2]) == 2 && (string)LabM["branch_req"]! == ""
                    && lz == 5 && lt == 4 && lh == 5 && (string)LabM["maxed"]! == "maxed" && hurt == 3 && GdVar.Int(LabM["bounced"]) == 2 && (bool)LabM["chilled"]!;
                Finish();
            }
        }
        /// <summary>team_line_tower_wars.gd:4653-4713 _lab_send: a send from your own patio lands in the yard across; standing
        /// in a teammate's yard it lands across from THAT yard; a BLOCK PARTY chip from the card fills every enemy yard once
        /// teammates cover the rest; HOA prices scale with team size.</summary>
        void LabSend()
        {
            var m = M!;
            var s = HostSlot();
            Game.PlayersByPeer.TryGetValue(1, out var host);
            if (s == null || host == null)
            {
                if (_labClk > 6.0)
                {
                    LabM["ok"] = false;
                    LabM["why"] = "no host slot / body";
                    Finish();
                }
                return;
            }
            int L = s.L;
            int t = L / G.MaxLanes;
            int e = (1 - t) * G.MaxLanes + L % G.MaxLanes;
            int mate = L + 1 < m.Slots.Length && m.Slots[L + 1] != null && (L + 1) / G.MaxLanes == t ? L + 1 : L - 1;
            int me2 = (1 - t) * G.MaxLanes + mate % G.MaxLanes;
            double dt = _labClk - _labT0;
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.6)
                    {
                        s.Gold = 500.0;
                        _labX["inc0"] = s.Inc;
                        Respawn(host, new System.Numerics.Vector3((float)G.LaneX(L), 1.2f, (float)(PatioZ + 1.4)));
                        Step(1);
                    }
                    break;
                case 1:
                    if (dt > 0.5)
                    {
                        SrvReq(1, ASend + 1, 0);
                        LabM["income_up"] = (long)(s.Inc - _labX["inc0"]);
                        LabM["across"] = (long)(m.LaneQ[e].Count + m.LaneN[e]);
                        Respawn(host, new System.Numerics.Vector3((float)G.LaneX(mate), 1.2f, (float)(G.GridTop + 6.0)));
                        Step(2);
                    }
                    break;
                case 2:
                    if (dt > 0.5)
                    {
                        _labPhase = 3;
                        SrvReq(1, ASend + 0, 0);
                        LabM["across_mate"] = (long)(m.LaneQ[me2].Count + m.LaneN[me2]);
                        LabM["log"] = new List<object?>(m.LaneLog[me2]);
                        // Block party: the host chips in from the card (anywhere), teammates cover the rest.
                        m.Clock = Math.Max(m.Clock, T.PartyAtUnlock + 1.0);
                        _labX["inc1"] = s.Inc;
                        LabM["chip"] = SrvReq(1, AHoa + 2, 0);
                        LabM["party_chip"] = m.HoaFund[t][2];
                        foreach (var x in m.Slots)
                            if (x != null && x != s && x.L / G.MaxLanes == t)
                            {
                                x.Gold = 500.0;
                                while (m.HoaFund[t][2] > 0 && TltwRules.Hoa(m, x, t, 2) == "")
                                {
                                }
                            }
                        Drain();
                        int filled = 0;
                        for (int i = 0; i < G.MaxLanes; i++)
                        {
                            int EL = (1 - t) * G.MaxLanes + i;
                            if (m.Slots[EL] != null && m.LaneQ[EL].Count + m.LaneN[EL] >= 7)
                                filled++;
                        }
                        LabM["party_yards"] = (long)filled;
                        LabM["host_income_party"] = (long)(s.Inc - _labX["inc1"]);
                        LabM["price_3"] = TltwRules.HoaPrice(T.PartyCost, 3);
                        LabM["price_6"] = TltwRules.HoaPrice(T.PartyCost, 6);
                        LabM["price_1"] = TltwRules.HoaPrice(T.PartyCost, 1);
                        LabM["ok"] = GdVar.Int(LabM["income_up"]) == T.Creeps[1].Inc && GdVar.Int(LabM["across"]) == T.Creeps[1].N && GdVar.Int(LabM["across_mate"]) == T.Creeps[0].N
                            && (string)LabM["chip"]! == "" && GdVar.Int(LabM["party_chip"]) == T.Chip
                            && filled == m.TeamSize && GdVar.Int(LabM["host_income_party"]) >= 1
                            && GdVar.Int(LabM["price_3"]) == T.PartyCost && GdVar.Int(LabM["price_6"]) == T.PartyCost * 2 && GdVar.Int(LabM["price_1"]) == 60;
                        Finish();
                    }
                    break;
            }
        }
        readonly HashSet<string> _labSp = new HashSet<string>();
        static readonly string[] HitKeys = { "chill", "dot", "amp", "stun", "slow" };

        static double NumOr0(object? v) => v is long l ? l : v is int i ? i : v is double d ? d : v is float f ? f : 0.0;

        /// <summary>team_line_tower_wars.gd:5130-5137 _ts_gold: gold per payout from yard L's economy towers.</summary>
        int TsGold(int L)
        {
            int g = 0;
            foreach (var tw in M!.Towers.Values())
                if (tw.L == L && tw.K >= 4 && !TltwRules.IsBusy(tw))
                    g += (int)NumOr0(TltwRules.Ts(tw.K, tw.Lvl).Get("gold", 0L));
            return g;
        }

        /// <summary>team_line_tower_wars.gd:5037-5127 _lab_races: five RED yards, one per race, build a maze (every role and
        /// gadget), go to level 3, research, take both branches, every tower fires once, then they kill a mixed wave; every
        /// special shows up. Godot counts the specials in _on_hit (:1387-1391, a lab block the Core leaves out); here the
        /// one forced shot per tower counts its level's on-hit keys when it hit (every path but the bounce calls _on_hit).</summary>
        void LabRaces()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                if (_labClk < 0.5)
                    return;
                _labPhase = 1;
                var plan = TltwSetup.Plan();
                for (int L = 0; L < 5; L++)
                {
                    var s = m.Slots[L];
                    if (s == null)
                        continue;
                    s.Race = L % Races.N;
                    s.Gold = 99999.0;
                    int built = 0;
                    for (int i = 0; i < Math.Min(30, plan.Count); i++)
                        if (TltwRules.Build(m, s, L, plan[i].Row * G.Cols + plan[i].Col, TltwRules.RoleKind(s.Race, plan[i].Role)) == "")
                            built++;
                    for (int j = 0; j < TltwRules.RaceSlots(s.Race); j++)
                    {
                        int kj = TltwRules.KindFor(s.Race, j);
                        bool has = false;
                        foreach (var tw in m.Towers.Values())
                            has = has || (tw.L == L && tw.K == kj);
                        if (!has)
                            foreach (int ci in new[] { 15 * G.Cols + 1, 15 * G.Cols + 5, 0 * G.Cols + 1, 0 * G.Cols + 5 })
                                if (m.Grid[L][ci] == 0 && TltwRules.Build(m, s, L, ci, kj) == "")
                                {
                                    built++;
                                    break;
                                }
                    }
                    var mine = new List<int>();
                    foreach (var kv in m.Towers)
                        if (kv.Value.L == L)
                            mine.Add(kv.Key);
                    foreach (int key in mine)
                    {
                        TltwRules.Upgrade(m, s, key, 0);
                        TltwRules.Upgrade(m, s, key, 0);
                    }
                    TltwRules.ResInit(s);
                    for (int j = 0; j < TltwRules.RaceSlots(s.Race); j++)
                        s.Res![TltwRules.KindFor(s.Race, j)] = 2;
                    int branched = 0, n = 0;
                    foreach (int key in mine)
                    {
                        if (TltwRules.Upgrade(m, s, key, n % 2) == "")
                            branched++;
                        n++;
                    }
                    _labX["built" + L] = built;
                    _labX["branched" + L] = branched;
                    _labX["towers" + L] = mine.Count;
                    s.Gold = 0.0;
                    // Every tower fires once at a raccoon beside it (its specials get counted).
                    foreach (int key in mine)
                    {
                        foreach (var tw2 in m.Towers.Values())
                            tw2.Cd = 9.0;
                        var tw = m.Towers[key];
                        tw.Cd = 0.0;
                        var cr = LabPest(L, 1, tw.Pos + new Vec2(0.0f, 1.0f));
                        TltwRules.TowersTick(m, 0.016);
                        var u = TltwRules.Ts(tw.K, tw.Lvl);
                        bool hit = cr != null && (!m.Creeps.ContainsKey(cr.Id) || cr.Hp < cr.Mx);
                        if (hit && NumOr0(u.Get("back", 0L)) <= 0.0)
                        {
                            int r = m.Slots[tw.Os]?.Race ?? s.Race;
                            foreach (var hk in HitKeys)
                                if (NumOr0(u.Get(hk, 0.0)) > 0.0)
                                    _labSp.Add(hk + r);
                        }
                        RemoveIf(cr);
                    }
                    foreach (var tw2 in m.Towers.Values())
                        tw2.Cd = 0.5;
                }
                Drain();
                m.RaceKills.Clear();
                _labX["lives"] = m.Tlives[0];
                for (int L = 0; L < 5; L++)
                    foreach (int k in new[] { 0, 1, 3, 2, 0, 5, 6, 8, 7, 1, 3 })
                        for (int q = 0; q < T.Creeps[k].N; q++)
                            TltwRules.Queue(m, L, k, 1, 0, 1.5);
                _labX["t0"] = _labClk;
                return;
            }
            if (_labPhase != 1)
                return;
            int left = 0;
            for (int L = 0; L < 5; L++)
                left += m.LaneQ[L].Count + m.LaneN[L];
            for (int L = 0; L < 5; L++)
                if (m.Slots[L] != null && TsGold(L) > 0)
                    _labSp.Add("gold" + m.Slots[L]!.Race);
            foreach (var kv in m.Aura)
                if (m.Towers.TryGetValue(kv.Key, out var tw) && tw.L < 5 && m.Slots[tw.L] != null)
                    _labSp.Add("aura" + m.Slots[tw.L]!.Race);
            if ((left == 0 && _labClk - _labX["t0"] > 5.0) || _labClk - _labX["t0"] > 150.0)
            {
                _labPhase = 2;
                var rows = new List<object?>();
                bool ok = true;
                for (int L = 0; L < 5; L++)
                {
                    int r = m.Slots[L]?.Race ?? 0;
                    long kl = m.RaceKills.Get(r, 0);
                    rows.Add(GdFormat.F("%s built %d branched %d kills %d", Races.RaceInfos[r].Id, (long)_labX["built" + L], (long)_labX["branched" + L], kl));
                    ok = ok && _labX["built" + L] >= 26 && _labX["branched" + L] == _labX["towers" + L] && kl >= 12;
                }
                LabM["races"] = rows;
                LabM["lost"] = (long)(_labX["lives"] - m.Tlives[0]);
                var sp = new GdDict<string, object?>();
                var have = new Dictionary<string, List<string>>();
                foreach (var key in new[] { "dot", "stun", "amp", "aura", "gold", "slow", "chill" })
                {
                    var h = new List<string>();
                    for (int r = 0; r < Races.N; r++)
                        if (_labSp.Contains(key + r))
                            h.Add(Races.RaceInfos[r].Id);
                    have[key] = h;
                    sp[key] = new List<object?>(h);
                }
                LabM["specials"] = sp;
                ok = ok && have["dot"].Contains("garden") && have["gold"].Contains("garden") && have["amp"].Contains("garage") && have["aura"].Contains("garage")
                    && have["dot"].Contains("kitchen") && have["stun"].Contains("kitchen") && have["aura"].Contains("pool") && have["slow"].Count >= 4;
                LabM["ok"] = ok;
                Finish();
            }
        }
        /// <summary>team_line_tower_wars.gd:4135-4146 tltw_6v6: 16 yards of bots for 90 s; the mode's server tick averages
        /// under 8 ms, over 50 pests at the peak, the per-peer state and pest packets under STATE_MAX. Godot runs it at pace 4
        /// (6 game minutes); PlayMode labs run at pace 1, so like tltw_net: 5:00 in with 1,500 gold a yard at 1 s (the bots
        /// build mazes and send tier II), then 90 s of real game time.</summary>
        void Lab6v6()
        {
            var m = M!;
            LabTicks++;
            if (_labClk > 1.0 && _labPhase == 0)
            {
                _labPhase = 1;
                m.Clock = 300.0;
                foreach (var sl in m.Slots)
                    if (sl != null)
                        sl.Gold = 1500.0;
            }
            if (_labClk >= 90.0)
            {
                int yards = 0;
                foreach (var sl in m.Slots)
                    if (sl != null)
                        yards++;
                double avg = LabTickMs / Math.Max(1.0, LabTicks);
                LabM["avg_ms"] = Math.Round(avg, 2);
                LabM["max_ms"] = Math.Round(LabMaxMs, 2);
                LabM["yards"] = (long)yards;
                LabM["peak_pests"] = (long)m.PeakCreeps;
                LabM["ents"] = (long)Game.Entities.Count;
                LabM["towers"] = (long)m.Towers.Count;
                LabM["snap_bytes"] = (long)(m.Creeps.Count * 10);
                LabM["state_max"] = (long)StateMaxSeen;
                LabM["snap_max"] = (long)SnapMax;
                LabM["ok"] = yards == 2 * G.MaxLanes && m.PeakCreeps > 50 && avg < 8.0 && StateMaxSeen > 0 && StateMaxSeen < StateMax && SnapMax < StateMax;
                Finish();
            }
        }
    }
}
