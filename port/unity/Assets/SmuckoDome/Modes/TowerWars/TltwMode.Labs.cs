using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// team_line_tower_wars.gd:4030-4410 (P4-TW-45 / 49, the labs the server runs): tltw_path (a full wall refused, a maze
    /// over 40 steps, walling a pest in refused, 5 tough gnomes walk it), tltw_build (own and a mate's lot ok, the enemy's
    /// refused, a mate may upgrade but not sell, the lot's new owner may sell), tltw_towers (a bot maze kills >= 80% of the
    /// sends; drones: grills 0, hoses >= 3), tltw_econ (stock 15, a leak steals a flamingo back, fire vs fur / ceramic),
    /// tltw_net (bytes a second to one client, the state and pest packets under STATE_MAX), tltw_3v3 (a whole bot match at
    /// pace 1, Slow: a winner by flamingos). The UI labs are the PC handoff's.
    /// </summary>
    public sealed partial class TltwMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        double _labClk;
        int _labPhase;
        readonly GdDict<string, double> _labX = new GdDict<string, double>();

        void LabSetup()
        {
            if (!Lab.StartsWith("tltw", StringComparison.Ordinal))
                return;
            var m = M!;
            switch (Lab)
            {
                case "tltw_3v3":
                case "tltw_net":
                case "tltw_6v6":
                    m.Autopilot = true;   // (pace stays 1: no simulation speed-up in PlayMode labs)
                    Instant = Lab != "tltw_3v3";
                    if (Lab == "tltw_net")
                        m.WaveT = 5.0;
                    if (Lab == "tltw_6v6")
                        m.WaveT = 2.0;
                    break;
                case "tltw_work":
                    m.Quiet = true;   // (build times on: the lab watches a construction site)
                    break;
                default:
                    m.Quiet = true;
                    m.BuildNow = true;
                    break;
            }
        }

        void Finish()
        {
            LabDone = true;
            UnityEngine.Debug.Log("LAB " + Lab + " " + GdJson.Stringify(LabM));
        }

        TltwSlot? HostSlot() => TltwRules.SlotOfPid(M!, 1);
        int TowersIn(int L)
        {
            int n = 0;
            foreach (var tw in M!.Towers.Values())
                if (tw.L == L)
                    n++;
            return n;
        }

        void LabTick(double dt)
        {
            if (LabDone)
                return;
            _labClk += dt;
            var m = M!;
            switch (Lab)
            {
                case "tltw_show": LabShow(); break;
                case "tltw_path": LabPath(); break;
                case "tltw_build": LabBuild(); break;
                case "tltw_towers": LabTowers(); break;
                case "tltw_econ": LabEcon(); break;
                case "tltw_work": LabWork(); break;
                case "tltw_branch": LabBranch(); break;
                case "tltw_send": LabSend(); break;
                case "tltw_races": LabRaces(); break;
                case "tltw_sfx": LabSfx(); break;   // (P4-TW-29, TltwMode.LabsSfx.cs)
                case "tltw_6v6": Lab6v6(); break;
                case "tltw_3v3":
                    if (m.Winner >= 0 || m.Clock * m.Pace > 3600.0)
                    {
                        var tw = new long[2];
                        var lv = new long[2];
                        foreach (var x in m.Towers.Values())
                        {
                            tw[x.L / G.MaxLanes]++;
                            lv[x.L / G.MaxLanes] += x.Lvl;
                        }
                        LabM["winner"] = (long)TltwRules.FinalWinner(m);
                        LabM["by"] = m.Winner >= 0 ? "lives" : "time";
                        LabM["lives"] = new List<object?> { m.Tlives[0], m.Tlives[1] };
                        LabM["towers"] = new List<object?> { tw[0], tw[1] };
                        LabM["tower_levels"] = new List<object?> { lv[0], lv[1] };
                        LabM["kills"] = new List<object?> { m.TeamKills[0], m.TeamKills[1] };
                        LabM["leaks"] = new List<object?> { m.TeamLeaks[0], m.TeamLeaks[1] };
                        LabM["waves"] = (long)m.WaveN;
                        LabM["peak_pests"] = (long)m.PeakCreeps;
                        LabM["game_min"] = Math.Round(m.Clock * m.Pace / 60.0, 1);
                        LabM["ok"] = m.Winner >= 0 && m.Winner < 2 && tw[0] > 10 && tw[1] > 10 && m.TeamKills[0] + m.TeamKills[1] > 50 && m.Clock * m.Pace <= 40.0 * 60.0;
                        Finish();
                    }
                    break;
                case "tltw_net":
                    if (_labClk > 1.0 && _labPhase == 0)
                    {
                        // (Godot runs this lab at pace 2; PlayMode labs run at pace 1, so like ltw_net: 5:00 in, money to send)
                        _labPhase = 1;
                        m.Clock = 300.0;
                        foreach (var sl in m.Slots)
                            if (sl != null)
                                sl.Gold = 1500.0;
                    }
                    if (_labClk < 20.0)
                        NetBytes = 0;
                    else if (_labClk >= 80.0)
                    {
                        LabM["bytes_s"] = (long)(NetBytes / (_labClk - 20.0));
                        LabM["pests"] = (long)m.Creeps.Count;
                        LabM["towers"] = (long)m.Towers.Count;
                        LabM["state_max"] = (long)StateMaxSeen;
                        LabM["snap_max"] = (long)SnapMax;
                        LabM["peak_pests"] = (long)m.PeakCreeps;
                        // (Godot: pests alive at the end > 10, at pace 2; at pace 1 the bots' mazes clear them, so the peak)
                        LabM["ok"] = m.PeakCreeps > 10 && GdVar.Int(LabM["bytes_s"]) < 11000 && StateMaxSeen > 0 && StateMaxSeen < StateMax && SnapMax < StateMax;
                        Finish();
                    }
                    break;
            }
        }

        void LabPath()
        {
            var m = M!;
            if (_labPhase == 0 && _labClk > 0.5)
            {
                _labPhase = 1;
                var s = HostSlot()!;
                s.Gold = 99999.0;
                int L = s.L;
                int refused = 0, ok = 0;
                for (int c = 0; c < G.Cols; c++)
                {
                    if (TltwRules.Build(m, s, L, 8 * G.Cols + c, 0) == "")
                        ok++;
                    else
                        refused++;
                }
                LabM["wall_built"] = (long)ok;
                LabM["wall_refused"] = (long)refused;
                for (int c = 0; c < G.Cols; c++)
                {
                    int key = L * G.N + 8 * G.Cols + c;
                    if (m.Towers.ContainsKey(key))
                        TltwRules.Sell(m, s, key);
                }
                foreach (var it in TltwSetup.Plan())
                    TltwRules.Build(m, s, L, it.Row * G.Cols + it.Col, 0);
                int longest = 0;
                for (int c = 0; c < G.Cols; c++)
                    longest = Math.Max(longest, m.Dist[L][c]);
                LabM["maze_steps"] = (long)longest;
                LabM["towers"] = (long)TowersIn(L);
                for (int n = 0; n < 5; n++)
                    TltwRules.Queue(m, L, 0, 1, 0, 1000.0);
                _labX["L"] = L;
                _labX["t0"] = _labClk;
            }
            if (_labPhase == 1)
            {
                int L = (int)_labX["L"];
                if (!LabM.ContainsKey("trap") && m.LaneN[L] > 0)
                    foreach (var cr in m.Creeps.Values())
                        if (cr.L == L && cr.Wc >= 0 && cr.Wc / G.Cols > 3)
                        {
                            LabM["trap"] = TltwRules.Build(m, HostSlot()!, L, cr.Wc, 0);
                            break;
                        }
                if (m.TeamLeaks[0] >= 5 || _labClk - _labX["t0"] > 120.0)
                {
                    LabM["leaked"] = m.TeamLeaks[0];
                    LabM["walk_s"] = Math.Round(_labClk - _labX["t0"], 1);
                    LabM["trap_refused"] = LabM.Get("trap", "none");
                    LabM.Remove("trap");
                    LabM["ok"] = GdVar.Int(LabM["wall_refused"]) >= 1 && GdVar.Int(LabM["wall_built"]) == G.Cols - 1 && m.TeamLeaks[0] == 5
                        && GdVar.Int(LabM["maze_steps"]) > 40 && (string)LabM["trap_refused"]! != "" && GdVar.Float(LabM["walk_s"]) > 25.0;
                    Finish();
                }
            }
        }

        void LabBuild()
        {
            var m = M!;
            if (_labPhase != 0 || _labClk < 0.8 || HostSlot() == null)
                return;
            _labPhase = 1;
            var s = HostSlot()!;
            s.Gold = 1000.0;
            int L = s.L;
            int mate = m.Slots[L + 1] != null && (L + 1) / G.MaxLanes == L / G.MaxLanes ? L + 1 : L - 1;
            int enemy = (1 - L / G.MaxLanes) * G.MaxLanes + L % G.MaxLanes;
            LabM["own"] = SrvReq(1, ABuild + 0, L * G.N + 8 * G.Cols + 1);
            LabM["mate"] = SrvReq(1, ABuild + 1, mate * G.N + 8 * G.Cols + 2);
            LabM["enemy"] = SrvReq(1, ABuild + 0, enemy * G.N + 8 * G.Cols + 1);
            var ms = m.Slots[mate]!;
            ms.Gold = 1000.0;
            int key = L * G.N + 8 * G.Cols + 1;
            LabM["mate_upgrades_mine"] = TltwRules.Upgrade(m, ms, key, 0);
            bool before = m.Towers.ContainsKey(key);
            SellWhy(ms, key);
            LabM["mate_cant_sell"] = m.Towers.ContainsKey(key) && before;
            LabM["level"] = m.Towers.TryGetValue(key, out var tw) ? (long)tw.Lvl : 0L;
            long old = s.Pid;
            s.Pid = -77;
            SellWhy(s, key);
            LabM["new_owner_sells"] = !m.Towers.ContainsKey(key);
            s.Pid = old;
            Drain();
            LabM["ok"] = (string)LabM["own"]! == "" && (string)LabM["mate"]! == "" && (string)LabM["enemy"]! != "" && (string)LabM["mate_upgrades_mine"]! == ""
                && (bool)LabM["mate_cant_sell"]! && GdVar.Int(LabM["level"]) == 2 && (bool)LabM["new_owner_sells"]!;
            Finish();
        }

        void LabTowers()
        {
            var m = M!;
            if (_labPhase == 0 && _labClk > 0.5)
            {
                _labPhase = 1;
                var s = HostSlot()!;
                s.Gold = 99999.0;
                int L = s.L;
                foreach (var it in TltwSetup.Plan())
                    TltwRules.Build(m, s, L, it.Row * G.Cols + it.Col, it.Role);
                foreach (var key in new List<int>(m.Towers.Keys()))
                    if (m.Towers[key].K == 2)
                        TltwRules.Upgrade(m, s, key, 0);
                s.Gold = 0.0;
                int e = (1 - L / G.MaxLanes) * G.MaxLanes + L % G.MaxLanes;
                var sb = m.Slots[e]!;
                sb.Gold = 99999.0;
                foreach (int k in new[] { 0, 0, 0, 1, 1, 0, 1 })
                    TltwRules.Send(m, sb, e, k);
                _labX["L"] = L;
                _labX["sent_n"] = m.LaneQ[L].Count;
                _labX["t0"] = _labClk;
            }
            if (_labPhase == 1)
            {
                int L = (int)_labX["L"];
                if ((m.LaneN[L] == 0 && m.LaneQ[L].Count == 0) || _labClk - _labX["t0"] > 100.0)
                {
                    LabM["sent"] = (long)_labX["sent_n"];
                    LabM["killed"] = m.TeamKills[0];
                    LabM["leaked"] = m.TeamLeaks[0];
                    LabM["bounty"] = (long)HostSlot()!.Gold;
                    LabM["towers"] = (long)TowersIn(L);
                    _labPhase = 2;
                    var s2 = m.Slots[1];
                    var s3 = m.Slots[2];
                    if (s2 == null || s3 == null)
                    {
                        LabM["ok"] = false;
                        Finish();
                        return;
                    }
                    s2.Gold = 99999.0;
                    s3.Gold = 99999.0;
                    for (int c = 0; c < G.Cols; c++)
                        if (c != 3)
                        {
                            TltwRules.Build(m, s2, 1, 8 * G.Cols + c, 2);
                            TltwRules.Build(m, s3, 2, 8 * G.Cols + c, 0);
                            TltwRules.Upgrade(m, s3, 2 * G.N + 8 * G.Cols + c, 0);
                        }
                    for (int n = 0; n < 4; n++)
                    {
                        TltwRules.Queue(m, 1, 3, 1, 0, 0.4);
                        TltwRules.Queue(m, 2, 3, 1, 0, 0.4);
                    }
                    _labX["t1"] = _labClk;
                    _labX["l0"] = m.TeamLeaks[0];
                }
            }
            if (_labPhase == 2)
            {
                if ((m.LaneN[1] + m.LaneN[2] == 0 && m.LaneQ[1].Count == 0 && m.LaneQ[2].Count == 0) || _labClk - _labX["t1"] > 60.0)
                {
                    LabM["drone_kills_hoses"] = m.Kills.Get(m.Slots[2]!.Pid, 0);
                    LabM["drone_kills_grills"] = m.Kills.Get(m.Slots[1]!.Pid, 0);
                    LabM["drones_leaked"] = (long)(m.TeamLeaks[0] - _labX["l0"]);
                    LabM["ok"] = GdVar.Int(LabM["killed"]) >= GdVar.Int(LabM["sent"]) * 0.8 && GdVar.Int(LabM["leaked"]) <= GdVar.Int(LabM["sent"]) * 0.2
                        && GdVar.Int(LabM["drone_kills_grills"]) == 0 && GdVar.Int(LabM["drone_kills_hoses"]) >= 3;
                    Finish();
                }
            }
        }

        void LabEcon()
        {
            var m = M!;
            if (_labPhase == 0 && _labClk > 0.5)
            {
                _labPhase = 1;
                var s = HostSlot()!;
                int L = s.L;
                int t = L / G.MaxLanes;
                int e = (1 - t) * G.MaxLanes + L % G.MaxLanes;
                s.Gold = 9999.0;
                int n = 0;
                for (int i = 0; i < 16; i++)
                    if (TltwRules.Send(m, s, L, 0) == "")
                        n++;
                LabM["gnome_sends"] = (long)n;
                LabM["refused"] = TltwRules.Send(m, s, L, 0);
                m.LaneQ[e].Clear();
                m.Tlives[t] = m.MaxLives[t] - 3;
                _labX["t0a"] = m.Tlives[0];
                _labX["t0b"] = m.Tlives[1];
                TltwRules.SpawnCreep(m, e, 1, t, s.Pid, 1.0);
                var cr = m.Creeps[m.NextId - 1];
                cr.Exit = true;
                cr.Wx = cr.X;
                cr.Z = G.GridBot + 0.5;
                cr.Wz = G.GridBot + 0.6;
                _labX["t"] = t;
                _labX["clk"] = _labClk;
                TltwRules.SpawnCreep(m, L, 1, 2, 0, 10.0);
                var rc = m.Creeps[m.NextId - 1];
                TltwRules.Hurt(m, rc, 100.0, 0, "fire");
                LabM["fire_vs_fur"] = (long)(rc.Mx - rc.Hp);
                TltwRules.SpawnCreep(m, L, 0, 2, 0, 10.0);
                var gn = m.Creeps[m.NextId - 1];
                TltwRules.Hurt(m, gn, 100.0, 0, "fire");
                LabM["fire_vs_ceramic"] = (long)(gn.Mx - gn.Hp);
            }
            else if (_labPhase == 1 && _labClk - _labX["clk"] > 2.0)
            {
                int t = (int)_labX["t"];
                double t0 = t == 0 ? _labX["t0a"] : _labX["t0b"], t1 = t == 0 ? _labX["t0b"] : _labX["t0a"];
                LabM["stock_refilled"] = HostSlot()!.Stock![0];
                LabM["my_team"] = (long)(m.Tlives[t] - t0);
                LabM["their_team"] = (long)(m.Tlives[1 - t] - t1);
                LabM["ok"] = GdVar.Int(LabM["gnome_sends"]) == 15 && ((string)LabM["refused"]!).StartsWith("out of stock", StringComparison.Ordinal) && GdVar.Int(LabM["stock_refilled"]) >= 1
                    && GdVar.Int(LabM["my_team"]) == 1 && GdVar.Int(LabM["their_team"]) == -1 && GdVar.Int(LabM["fire_vs_fur"]) == 160 && GdVar.Int(LabM["fire_vs_ceramic"]) == 70;
                Finish();
            }
        }
    }
}
