using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using Vec2 = System.Numerics.Vector2;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// line_tower_wars.gd:4140-4380 / 4833-4932, more labs the server runs: ltw_build (its server half: a construction
    /// site blocks and doesn't fire, a cancel gives the whole price back, an upgrade lands after UP_T; the HUD's box
    /// select / group orders are the PC handoff's).
    /// </summary>
    public sealed partial class LtwMode
    {
        LtwPest? _labG;

        /// <summary>line_tower_wars.gd:4282-4287 _lab_pest: a fresh pest of kind k on lane i at local (x, z).</summary>
        LtwPest LabPest(int i, int k, Vec2 at)
        {
            var m = M!;
            LtwRules.SpawnCreep(m, i, k, 3);
            var d = m.Creeps[m.NextCid == 1 ? 65000 : m.NextCid - 1];
            d.X = at.X;
            d.Z = at.Y;
            return d;
        }

        void LabStep(int n)
        {
            _labPhase = n;
            _labX["t"] = _ltwT;
        }

        /// <summary>line_tower_wars.gd:4140-4263 _lab_build, the server half (phases 0-2): a new sprinkler is a construction
        /// site for BUILD_T (it blocks its tile, a gnome next to it takes no damage), then shoots; cancelling a construction
        /// or an upgrade gives the whole price back; an upgrade only lands after UP_T.</summary>
        void LabBuild()
        {
            var m = M!;
            int li = LtwRules.LaneOfPid(m, 1);
            if (li < 0)
            {
                if (_ltwT > 5.0)
                {
                    LabM["ok"] = false;
                    LabM["why"] = "no yard";
                    Report();
                }
                return;
            }
            var l = m.Lanes[li];
            double t = _ltwT - _labX.Get("t", 0.0);
            int c1 = 3 * G.Cols + 5;
            long[] spCost = (long[])T.Towers[TSprinkler]["cost"]!;
            long[] bbqCost = (long[])T.Towers[TBbq]["cost"]!;
            switch (_labPhase)
            {
                case 0:
                    if (_ltwT > 0.8)
                    {
                        l.Gold = 2000.0;
                        LtwRules.Build(m, li, c1, TSprinkler);
                        LabM["site_busy"] = l.Busy[c1] == 1 && LtwRules.BusyOf(l, c1) && l.Kinds[c1] == TSprinkler;
                        _labG = LabPest(li, T.CGnome, G.CellCenter(c1 + 1));
                        _labG.Hop = 0.0;
                        _labX["hp0"] = _labG.Hp;
                        // Cancel a construction: all back.
                        LtwRules.Build(m, li, c1 + 3, TBbq);
                        double g0 = l.Gold;
                        LtwRules.Sell(m, li, c1 + 3);
                        LabM["cancel_build_refund"] = (long)(l.Gold - g0);
                        LabM["cancel_build_gone"] = l.Kinds[c1 + 3] == 0 && !l.Towers.ContainsKey(c1 + 3);
                        LabStep(1);
                    }
                    break;
                case 1:
                {
                    var g = _labG!;
                    if (m.Creeps.Has(g.Id))
                    {
                        var cc = G.CellCenter(c1 + 1);   // (hold the gnome next to the site)
                        g.X = cc.X;
                        g.Z = cc.Y;
                    }
                    if (t > T.BuildT - 0.4 && !_labX.ContainsKey("mid"))
                    {
                        _labX["mid"] = 1.0;
                        LabM["no_fire_while_building"] = m.Creeps.Has(g.Id) && g.Hp >= _labX["hp0"];
                    }
                    if (t > T.BuildT + 0.8)
                    {
                        LabM["built_then_fires"] = l.Busy[c1] == 0 && (!m.Creeps.Has(g.Id) || g.Hp < _labX["hp0"]);
                        if (m.Creeps.Has(g.Id))
                        {
                            m.Creeps.Remove(g.Id);
                            l.Count -= 1;
                        }
                        // Upgrade, cancel (all back, still level 1), upgrade again.
                        LabM["up_started"] = LtwRules.Upgrade(m, li, c1, 0) == "" && l.Busy[c1] == 2 && l.Lvls[c1] == 1;
                        LabM["up_twice"] = LtwRules.Upgrade(m, li, c1, 0);
                        double g0 = l.Gold;
                        LtwRules.Sell(m, li, c1);
                        LabM["cancel_up_refund"] = (long)(l.Gold - g0);
                        LabM["cancel_up_kept"] = l.Kinds[c1] == TSprinkler && l.Lvls[c1] == 1 && l.Busy[c1] == 0;
                        LtwRules.Upgrade(m, li, c1, 0);
                        LabStep(2);
                    }
                    break;
                }
                case 2:
                    if (t > 0.5 && !_labX.ContainsKey("up_mid"))
                    {
                        _labX["up_mid"] = 1.0;
                        LabM["up_level_during"] = (long)l.Lvls[c1];
                    }
                    if (t > T.UpT[2] + 0.4)
                    {
                        LabM["up_level_after"] = (long)l.Lvls[c1];
                        LabM["up_spent"] = l.Towers[c1].Spent;
                        // (the HUD half, phases 3-9: box select, group upgrade / sell, double-click: the PC handoff's)
                        LabM["ok"] = (bool)LabM["site_busy"]! && GdVar.Int(LabM["cancel_build_refund"]) == bbqCost[0] && (bool)LabM["cancel_build_gone"]!
                            && (bool)LabM["no_fire_while_building"]! && (bool)LabM["built_then_fires"]! && (bool)LabM["up_started"]!
                            && (string)LabM["up_twice"]! == "already upgrading" && GdVar.Int(LabM["cancel_up_refund"]) == spCost[1]
                            && (bool)LabM["cancel_up_kept"]! && GdVar.Int(LabM["up_level_during"]) == 1 && GdVar.Int(LabM["up_level_after"]) == 2
                            && GdVar.Int(LabM["up_spent"]) == spCost[0] + spCost[1];
                        Report();
                    }
                    break;
            }
        }
        /// <summary>line_tower_wars.gd:4308-4380 _lab_branch: a level-3 gadget can't branch before its research; research
        /// takes gold and time (through the card's request); then both branches work: a BUG ZAPPER's zap jumps to 3 pests
        /// (a drone too), a BOUNCE HOUSE bounces every pest in range, a SNOW CONE MACHINE chills.</summary>
        void LabBranch()
        {
            var m = M!;
            int li = LtwRules.LaneOfPid(m, 1);
            if (li < 0)
                return;
            var l = m.Lanes[li];
            int cz = 10 * G.Cols + 5;   // zapper
            int ct = 3 * G.Cols + 5;    // bounce house
            int cs = 16 * G.Cols + 1;   // snow cone machine
            if (_labPhase == 0)
            {
                _labPhase = 1;
                l.Gold = 9000.0;
                foreach (int c in new[] { cz, ct, cs })
                {
                    int k = c == cz ? TBbq : (c == ct ? TTramp : TSprinkler);
                    LtwRules.Build(m, li, c, k);
                    LtwRules.Upgrade(m, li, c, 0);
                    LtwRules.Upgrade(m, li, c, 0);
                }
                LabM["before_research"] = LtwRules.Upgrade(m, li, cz, 1);
                LabM["research"] = SrvReq(1, AResearch + TBbq, 0);
                LabM["again"] = LtwRules.Research(m, li, TBbq);
                LabM["during"] = LtwRules.Upgrade(m, li, cz, 1);
                LtwRules.Research(m, li, TTramp);
                LtwRules.Research(m, li, TSprinkler);
                for (int k = 0; k < T.Towers.Count; k++)
                    if (l.Res[k] == 1)
                        l.ResT[k] = 0.2;
                _labX["t0"] = m.Clock;
            }
            else if (_labPhase == 1 && m.Clock - _labX["t0"] > 0.5)
            {
                _labPhase = 2;
                LabM["researched"] = new List<object?> { l.Res[TBbq], l.Res[TTramp], l.Res[TSprinkler] };
                LabM["branch_req"] = SrvReq(1, AUpgrade, cz + G.Cols * G.Rows);
                LtwRules.Upgrade(m, li, ct, 0);
                LtwRules.Upgrade(m, li, cs, 1);
                LabM["levels"] = new List<object?> { (long)l.Lvls[cz], (long)l.Lvls[ct], (long)l.Lvls[cs] };
                LabM["names"] = new List<object?> { LtwRules.Stat(TBbq, l.Lvls[cz])["name"], LtwRules.Stat(TTramp, l.Lvls[ct])["name"], LtwRules.Stat(TSprinkler, l.Lvls[cs])["name"] };
                LabM["maxed"] = LtwRules.Upgrade(m, li, cz, 0);
                LabM["sell_back"] = (long)Math.Floor(l.Towers[cz].Spent * T.SellBack);
                // Zapper: 2 raccoons + a drone right by it, one shot.
                var at = G.CellCenter(cz);
                var ps = new[] { LabPest(li, T.CRaccoon, at + new Vec2(1.3f, 0f)), LabPest(li, T.CRaccoon, at + new Vec2(-1.3f, 0f)), LabPest(li, T.CDrone, at + new Vec2(0f, 1.3f)) };
                foreach (var tw in l.Towers.Values())
                    tw.Cd = 9.0;
                l.Towers[cz].Cd = 0.0;
                LtwRules.TowersTick(m, 0.016);
                int hurt = 0;
                foreach (var d in ps)
                    if (!m.Creeps.Has(d.Id) || d.Hp < d.Max)
                        hurt++;
                LabM["zapped"] = (long)hurt;
                foreach (var d in ps)
                    m.Creeps.Remove(d.Id);
                // Bounce house: two gnomes in range both go back up the path.
                var bt = G.CellCenter(ct);
                var g1 = LabPest(li, T.CGnome, bt + new Vec2(0f, 1.3f));
                var g2 = LabPest(li, T.CGnome, bt + new Vec2(1.3f, 1.3f));
                l.Towers[ct].Cd = 0.0;
                LtwRules.TowersTick(m, 0.016);
                LabM["bounced"] = (long)((g1.Hop > 0.0 ? 1 : 0) + (g2.Hop > 0.0 ? 1 : 0));
                m.Creeps.Remove(g1.Id);
                m.Creeps.Remove(g2.Id);
                // Snow cone: a mower gets chilled.
                var sc = G.CellCenter(cs);
                var mw = LabPest(li, T.CMower, sc + new Vec2(1.3f, 0f));
                l.Towers[cs].Cd = 0.0;
                LtwRules.TowersTick(m, 0.016);
                LabM["chilled"] = mw.SlowT > 0.0 && mw.Slow > 0.3;
                m.Creeps.Remove(mw.Id);
                l.Count = 0;
                var lv = (List<object?>)LabM["levels"]!;
                var rs = (List<object?>)LabM["researched"]!;
                LabM["ok"] = (string)LabM["before_research"]! == "research it first" && (string)LabM["research"]! == "" && (string)LabM["again"]! != ""
                    && (string)LabM["during"]! != "" && GdVar.Int(rs[0]) == 2 && GdVar.Int(rs[1]) == 2 && GdVar.Int(rs[2]) == 2
                    && (string)LabM["branch_req"]! == "" && GdVar.Int(lv[0]) == 5 && GdVar.Int(lv[1]) == 4 && GdVar.Int(lv[2]) == 5
                    && (string)LabM["maxed"]! == "already maxed" && GdVar.Int(LabM["zapped"]) == 3 && GdVar.Int(LabM["bounced"]) == 2 && (bool)LabM["chilled"]!;
                Report();
            }
        }
    }
}
