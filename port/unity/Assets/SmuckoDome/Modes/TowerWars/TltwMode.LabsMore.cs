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
    /// double-click are the PC handoff's).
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
    }
}
