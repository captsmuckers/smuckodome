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
    /// select / group orders are the PC handoff's), ltw_branch (the research gate, both branches work), ltw_races (each
    /// race's specials land).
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
        static readonly string[] SpecialKeys = { "chill", "dot", "amp", "stun", "slow" };

        /// <summary>line_tower_wars.gd:1349-1351 (_on_hit under the ltw_races lab: which specials each race's hits carried).
        /// Core's OnHit has no lab hook, so the lab reads it off the pest: after one gadget fired at it alone, a pest that
        /// was hit (gone, hurt, or left chilled / poisoned / painted / stunned / slowed) took an OnHit with the gadget's
        /// stats, so the stats' special keys count. A bounce gadget (back > 0) never calls OnHit.</summary>
        void LabSpecialsOf(LtwLane l, int c, LtwPest d)
        {
            var m = M!;
            var s = LtwRules.Stat(l.Towers[c].K, l.Lvls[c]);
            if (!(T.Num(s.Get("dmg", 0.0)) > 0.0) || T.Num(s.Get("back", 0L)) > 0)
                return;
            bool hit = !m.Creeps.Has(d.Id) || d.Hp < d.Max || d.SlowT > 0.0 || d.DotT > 0.0 || d.AmpT > 0.0 || d.StunT > 0.0;
            if (!hit)
                return;
            foreach (var key in SpecialKeys)
                if (T.Num(s.Get(key, 0.0)) > 0.0)
                    _labX[key + l.Race] = 1.0;
        }

        /// <summary>line_tower_wars.gd:4833-4932 _lab_races: one yard per race, each builds 44 gadgets (every slot at least
        /// once), upgrades and branches all of them, every gadget fires once at a raccoon, then a mixed wave of tier I-III
        /// pests: every race kills >= 18 and loses <= 12, and the races' specials land (garden poisons + pays gold, garage
        /// paints + aura, kitchen burns + stuns, pool hastes; all slow). The sfx tally (client side, ltw_sfx.gd) is left out.</summary>
        void LabRaces()
        {
            var m = M!;
            switch (_labPhase)
            {
                case 0:
                    if (_ltwT < 0.5)
                        return;
                    _labPhase = 1;
                    foreach (var l in m.Lanes)
                    {
                        l.Race = l.I % Races.N;
                        l.Gold = 99999.0;
                        var plan = BotPlan(l.I);
                        int built = 0;
                        for (int j = 0; j < Math.Min(plan.Count, 44); j++)
                            if (LtwRules.Build(m, l.I, plan[j].Cell, plan[j].Kind) == "")
                                built++;
                        // Every role at least once (the plan has the special late in some yards).
                        for (int s = 0; s < Races.Slots; s++)
                        {
                            int ks = LtwRules.KindFor(l.Race, s);
                            bool has = false;
                            foreach (var tw in l.Towers.Values())
                                has = has || tw.K == ks;
                            if (!has)
                                foreach (int c in new[] { 17 * G.Cols + 2, 17 * G.Cols + 8, 1 * G.Cols + 2, 1 * G.Cols + 8, 17 * G.Cols + 1 })
                                    if (l.Kinds[c] == 0 && LtwRules.Build(m, l.I, c, ks) == "")
                                    {
                                        built++;
                                        break;
                                    }
                        }
                        foreach (int c in l.Towers.Keys())
                        {
                            LtwRules.Upgrade(m, l.I, c, 0);
                            LtwRules.Upgrade(m, l.I, c, 0);
                        }
                        for (int s = 0; s < Races.Slots; s++)
                        {
                            int ks = LtwRules.KindFor(l.Race, s);
                            LtwRules.Research(m, l.I, ks);
                            l.Res[ks] = 2;
                        }
                        int n = 0, branched = 0;
                        foreach (int c in l.Towers.Keys())
                        {
                            if (LtwRules.Upgrade(m, l.I, c, n % 2) == "")
                                branched++;
                            n++;
                        }
                        _labX["built" + l.I] = built;
                        _labX["branched" + l.I] = branched;
                        _labX["towers" + l.I] = l.Towers.Count;
                        _labX["lives0_" + l.I] = l.Lives;
                        l.Gold = 0.0;
                        // Every gadget fires once at a raccoon right next to it (its specials get counted).
                        foreach (int c in l.Towers.Keys())
                        {
                            foreach (var tw2 in l.Towers.Values())
                                tw2.Cd = 9.0;
                            l.Towers[c].Cd = 0.0;
                            var d = LabPest(l.I, T.CRaccoon, G.CellCenter(c) + new Vec2(0f, 1.2f));
                            LtwRules.TowersTick(m, 0.016);
                            LabSpecialsOf(l, c, d);
                            if (m.Creeps.Has(d.Id))
                            {
                                m.Creeps.Remove(d.Id);
                                l.Count -= 1;
                            }
                        }
                        foreach (var tw2 in l.Towers.Values())
                            tw2.Cd = 0.5;
                    }
                    m.Clock = 420.0;
                    _labX["t0"] = _ltwT;
                    int tn = T.TierN;
                    int[] wave = { T.CGnome, T.CRaccoon, T.CDrone, T.CMower, T.CFlamingo, tn + T.CGnome, tn + T.CRaccoon, tn + T.CMower, tn + T.CDrone,
                        tn + T.CGnome, tn + T.CFlamingo, tn + T.CMower, 2 * tn + T.CGnome, 2 * tn + T.CRaccoon, tn + T.CDrone, tn + T.CMower };
                    foreach (var l in m.Lanes)
                        foreach (int k in wave)
                            for (long q = 0; q < T.Creeps[k].N; q++)
                                l.Queue.Add((k, -1));
                    break;
                case 1:
                {
                    foreach (var l in m.Lanes)
                    {
                        if (l.Aura.Count > 0)
                            _labX["aura" + l.Race] = 1.0;
                        if (l.Tgold > 0)
                            _labX["gold" + l.Race] = 1.0;
                    }
                    int left = 0;
                    foreach (var l in m.Lanes)
                        left += l.Queue.Count + l.Count;
                    double el = _ltwT - _labX["t0"];
                    if ((left == 0 && el > 5.0) || el > 150.0)
                    {
                        _labPhase = 2;
                        var rows = new List<object?>();
                        bool ok = true;
                        foreach (var l in m.Lanes)
                        {
                            int r = l.Race;
                            long lost = (long)_labX["lives0_" + l.I] - l.Lives;
                            long kl = m.RaceKills.Get(r, 0);
                            long built = (long)_labX["built" + l.I], branched = (long)_labX["branched" + l.I], towers = (long)_labX["towers" + l.I];
                            rows.Add(Races.RaceInfos[r].Id + " built " + built + " branched " + branched + " kills " + kl + " lost " + lost);
                            ok = ok && built >= 40 && branched == towers && kl >= 18 && lost <= 12;
                        }
                        LabM["races"] = rows;
                        LabM["wave_s"] = Math.Round(el, 1);
                        var sp = new GdDict<string, object?>();
                        var have = new GdDict<string, List<string>>();
                        foreach (var key in new[] { "dot", "stun", "amp", "aura", "gold", "slow", "chill" })
                        {
                            var h = new List<string>();
                            for (int r = 0; r < Races.N; r++)
                                if (_labX.ContainsKey(key + r))
                                    h.Add(Races.RaceInfos[r].Id);
                            have[key] = h;
                            sp[key] = new List<object?>(h);
                        }
                        LabM["specials"] = sp;
                        // garden poisons + pays gold, garage paints + aura, kitchen burns + stuns, pool hastes; all slow.
                        ok = ok && have["dot"].Contains("garden") && have["gold"].Contains("garden") && have["amp"].Contains("garage") && have["aura"].Contains("garage")
                            && have["dot"].Contains("kitchen") && have["stun"].Contains("kitchen") && have["aura"].Contains("pool") && have["slow"].Count == Races.N;
                        LabM["ok"] = ok;
                        Report();
                    }
                    break;
                }
            }
        }
    }
}
