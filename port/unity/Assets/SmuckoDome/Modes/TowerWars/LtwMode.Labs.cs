using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// line_tower_wars.gd:3837-4135 (P4-TW-40 / 44, the labs the server runs): ltw_path (a full row refused, the bot maze
    /// is > 2.5x the straight walk, a gnome walks it), ltw_kill (29 pests into an upgraded maze: all killed, no lives
    /// lost), ltw_send (gold, income, the next yard's queue, the payout, the new target when a yard is knocked out),
    /// ltw_econ (stock, the steal, the steal cap, catch-up gold), ltw_net (bytes a second to one client with > 30 pests),
    /// ltw_load (16 yards: entities and the biggest pest packet), ltw_bots / ltw_bots8 (a whole bot match: a winner by
    /// elimination in 8-35 minutes, no clock). The UI labs (keys, ghost, tips, build's HUD half, tiers, race pick) are the
    /// PC handoff's.
    /// </summary>
    public sealed partial class LtwMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        double _ltwT;
        int _labPhase;
        readonly GdDict<string, double> _labX = new GdDict<string, double>();

        /// <summary>line_tower_wars.gd:3837-3861 _lab_setup.</summary>
        void LabSetup()
        {
            if (!Lab.StartsWith("ltw", StringComparison.Ordinal))
                return;
            var m = M!;
            switch (Lab)
            {
                case "ltw_bots":
                case "ltw_bots8":
                    m.Autopilot = true;
                    Instant = true;
                    SimMult = 1;   // (no simulation speed-up: the Godot lab ran 6x; this one runs the match at 1x, Slow)
                    break;
                case "ltw_load":
                case "ltw_net":
                    m.Autopilot = true;
                    Instant = true;
                    break;
                case "ltw_build":
                    m.Quiet = true;   // (real construction times: no BuildNow)
                    break;
                default:
                    m.Quiet = true;
                    m.BuildNow = true;
                    break;
            }
        }

        void Report()
        {
            LabDone = true;
            UnityEngine.Debug.Log("LAB " + Lab + " " + GdJson.Stringify(LabM));
        }

        /// <summary>line_tower_wars.gd:3864-3970 _lab_tick.</summary>
        void LabTick(double dt)
        {
            if (LabDone)
                return;
            _ltwT += dt;
            var m = M!;
            switch (Lab)
            {
                case "ltw_show": LabShow(); break;
                case "ltw_path": LabPath(); break;
                case "ltw_kill": LabKill(); break;
                case "ltw_send": LabSend(); break;
                case "ltw_econ": LabEcon(); break;
                case "ltw_build": LabBuild(); break;
                case "ltw_branch": LabBranch(); break;
                case "ltw_races": LabRaces(); break;
                case "ltw_sfx": LabSfx(); break;   // (P4-TW-29, LtwMode.LabsSfx.cs)
                case "ltw_bots":
                case "ltw_bots8":
                    foreach (var l in m.Lanes)
                        if (!l.Alive && !_labX.ContainsKey("out" + l.I))
                            _labX["out" + l.I] = Math.Round(m.Clock / 60.0, 1);
                    if (m.Winner >= 0)
                    {
                        LabM["winner"] = m.Lanes[m.Winner].Name;
                        LabM["why"] = m.OverWhy;
                        LabM["sim_min"] = Math.Round(m.Clock / 60.0, 1);
                        LabM["outs"] = (long)m.OutOrder.Count;
                        var incs = new List<object?>();
                        var tws = new List<object?>();
                        var outsAt = new List<object?>();
                        var rs = new List<object?>();
                        foreach (var l in m.Lanes)
                        {
                            incs.Add((long)(T.BaseIncome + l.Inc));
                            tws.Add((long)l.Towers.Count);
                            outsAt.Add(_labX.Get("out" + l.I, -1.0));
                            rs.Add(Races.RaceInfos[Math.Max(0, l.Race)].Id);
                        }
                        LabM["income"] = incs;
                        LabM["towers"] = tws;
                        LabM["out_min"] = outsAt;
                        LabM["tier_sends"] = new List<object?> { m.TierSent[0], m.TierSent[1], m.TierSent[2] };
                        LabM["races"] = rs;
                        LabM["clock"] = m.TimeLeft;
                        LabM["ok"] = m.Winner >= 0 && m.Clock >= 8.0 * 60.0 && m.Clock <= 35.0 * 60.0 && m.TimeLeft < 0.0
                            && m.OverWhy == "last alley standing" && m.OutOrder.Count == NLanes - 1 && m.TierSent[1] > 0;
                        Report();
                    }
                    break;
                case "ltw_net":
                    if (_ltwT > 1.0 && _labPhase == 0)
                    {
                        _labPhase = 1;
                        m.Clock = 300.0;
                        foreach (var l in m.Lanes)
                            l.Gold = 1500.0;
                    }
                    LabM["peak_pests"] = (long)Math.Max(GdVar.Int(LabM.Get("peak_pests", 0L)), m.Creeps.Count);
                    if (_ltwT < 20.0)
                        NetBytes = 0;
                    else if (_ltwT >= 80.0)
                    {
                        LabM["bytes_s"] = (long)(NetBytes / (_ltwT - 20.0));
                        LabM["ok"] = GdVar.Int(LabM["peak_pests"]) > 30 && GdVar.Int(LabM["bytes_s"]) < 16000;
                        Report();
                    }
                    break;
                case "ltw_load":
                    LabM["peak_creeps"] = (long)Math.Max(GdVar.Int(LabM.Get("peak_creeps", 0L)), m.Creeps.Count);
                    LabM["peak_bytes"] = (long)Math.Max(GdVar.Int(LabM.Get("peak_bytes", 0L)), LastPacket);
                    if (_ltwT > 1.0 && _labPhase == 0)
                    {
                        _labPhase = 1;
                        m.Clock = 600.0;
                        foreach (var l in m.Lanes)
                            l.Gold = 3000.0;
                    }
                    if (_ltwT > 40.0)
                    {
                        LabM["lanes"] = (long)NLanes;
                        LabM["ents"] = (long)Game.Entities.Count;
                        LabM["kbps_per_client"] = Math.Round(GdVar.Int(LabM["peak_bytes"]) * 10.0 / 1024.0, 1);
                        LabM["ok"] = Game.Entities.Count < 40 && GdVar.Int(LabM["peak_bytes"]) < 12000;
                        Report();
                    }
                    break;
            }
        }

        string B(int li, int c, int k) => LtwRules.Build(M!, li, c, k);

        /// <summary>line_tower_wars.gd:3979-4022 _lab_path.</summary>
        void LabPath()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                _labPhase = 1;
                var l = m.Lanes[0];
                l.Gold = 10000.0;
                int refused = 0, built = 0;
                for (int col = 0; col < G.Cols; col++)
                {
                    if (B(0, 6 * G.Cols + col, TSprinkler) == "")
                        built++;
                    else
                        refused++;
                }
                LabM["row_built"] = (long)built;
                LabM["row_refused"] = (long)refused;
                LabM["straight"] = Math.Round(G.PathLen(G.ComputeDist(new byte[G.Cols * G.Rows])), 1);
                foreach (var e in BotPlan(0))
                    B(0, e.Cell, e.Kind);
                LabM["maze_len"] = Math.Round(G.PathLen(l.Dist), 1);
                LabM["path_open"] = !float.IsInfinity(l.Dist[G.Entry]);
                LabM["towers"] = (long)l.Towers.Count;
                foreach (var t in l.Towers.Values())
                    t.Cd = 1e9;
                m.Lanes[3].Gold = 100.0;
                LtwRules.Send(m, 3, T.CGnome);
                _labX["t0"] = m.Clock;
            }
            else if (_labPhase == 1)
            {
                if (m.Lanes[0].Lives < StartLives)
                {
                    LabM["gnome_walk_s"] = Math.Round(m.Clock - _labX["t0"], 1);
                    LabM["lives"] = m.Lanes[0].Lives;
                    LabM["ok"] = GdVar.Int(LabM["row_refused"]) >= 1 && (bool)LabM["path_open"]! && GdVar.Float(LabM["maze_len"]) > GdVar.Float(LabM["straight"]) * 2.5;
                    Report();
                }
                else if (m.Clock - _labX["t0"] > 120.0)
                {
                    LabM["ok"] = false;
                    LabM["stuck"] = true;
                    Report();
                }
            }
        }

        /// <summary>line_tower_wars.gd:4025-4055 _lab_kill.</summary>
        void LabKill()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                _labPhase = 1;
                var l = m.Lanes[0];
                l.Gold = 10000.0;
                foreach (var e in BotPlan(0))
                    B(0, e.Cell, e.Kind);
                int n = 0;
                foreach (var c in new List<int>(l.Towers.Keys()))
                    if (n < 12)
                    {
                        LtwRules.Upgrade(m, 0, c, 0);
                        n++;
                    }
                l.Gold = 0.0;
                m.Clock = 200.0;
                m.Lanes[3].Gold = 10000.0;
                for (int k = 0; k < 20; k++)
                    LtwRules.Send(m, 3, T.CGnome);
                for (int k = 0; k < 6; k++)
                    LtwRules.Send(m, 3, T.CRaccoon);
                for (int k = 0; k < 3; k++)
                    LtwRules.Send(m, 3, T.CMower);
                _labX["t0"] = m.Clock;
            }
            else if (_labPhase == 1)
            {
                var l = m.Lanes[0];
                if ((l.Queue.Count == 0 && l.Count == 0) || m.Clock - _labX["t0"] > 150.0)
                {
                    LabM["killed"] = m.Kills.Get(l.Pid, 0);
                    LabM["lives"] = l.Lives;
                    LabM["bounty"] = (long)l.Gold;
                    LabM["ok"] = l.Lives == StartLives && m.Kills.Get(l.Pid, 0) == 29;
                    Report();
                }
            }
        }

        /// <summary>line_tower_wars.gd:4058-4088 _lab_send.</summary>
        void LabSend()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                _labPhase = 1;
                var l = m.Lanes[0];
                l.Gold = 100.0;
                bool ok1 = LtwRules.Send(m, 0, T.CGnome) == "" && LtwRules.Send(m, 0, T.CGnome) == "";
                m.Clock = 50.0;
                bool ok2 = LtwRules.Send(m, 0, T.CRaccoon) == "";
                LabM["sent_ok"] = ok1 && ok2;
                LabM["locked_refused"] = LtwRules.Send(m, 0, T.CTruck) != "";
                LabM["gold_after"] = (long)l.Gold;
                LabM["income"] = (long)(T.BaseIncome + l.Inc);
                LabM["queued_next"] = (long)m.Lanes[1].Queue.Count;
                LabM["queued_self"] = (long)l.Queue.Count;
                m.IncomeT = 0.01;
                _labX["g"] = l.Gold;
            }
            else if (_labPhase == 1 && _ltwT > 0.5)
            {
                _labPhase = 2;
                LabM["payout"] = (long)(m.Lanes[0].Gold - _labX["g"]);
                m.Lanes[1].Lives = 1;
                LtwRules.SpawnCreep(m, 1, T.CGnome, 3);
                m.Creeps[m.NextCid - 1].Z = T.DoorZ - 0.05;
            }
            else if (_labPhase == 2 && _ltwT > 1.5)
            {
                LabM["lane1_out"] = !m.Lanes[1].Alive;
                LabM["new_target"] = (long)LtwRules.TargetOf(m, 0);
                LabM["ok"] = (bool)LabM["sent_ok"]! && (bool)LabM["locked_refused"]! && GdVar.Int(LabM["income"]) == (long)T.BaseIncome + 4
                    && GdVar.Int(LabM["queued_next"]) == 3 && GdVar.Int(LabM["payout"]) == GdVar.Int(LabM["income"]) && (bool)LabM["lane1_out"]! && GdVar.Int(LabM["new_target"]) == 2;
                Report();
            }
        }

        /// <summary>line_tower_wars.gd:4091-4135 _lab_econ.</summary>
        void LabEcon()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                _labPhase = 1;
                var l = m.Lanes[0];
                l.Gold = 1000.0;
                int sent = 0;
                for (int n = 0; n < 21; n++)
                    if (LtwRules.Send(m, 0, T.CGnome) == "")
                        sent++;
                LabM["gnomes_sent"] = (long)sent;
                LabM["stock_left"] = l.Stock[T.CGnome];
                LabM["refused"] = LtwRules.Send(m, 0, T.CGnome);
                m.Lanes[1].Queue.Clear();
                LtwRules.SpawnCreep(m, 1, T.CMower, 0);
                m.Creeps[m.NextCid - 1].Z = T.DoorZ - 0.05;
                _labX["t0"] = m.Clock;
            }
            else if (_labPhase == 1 && m.Clock - _labX["t0"] > 1.3)
            {
                _labPhase = 2;
                LabM["stock_refilled"] = m.Lanes[0].Stock[T.CGnome];
                LabM["victim_lives"] = m.Lanes[1].Lives;
                LabM["sender_lives"] = m.Lanes[0].Lives;
                m.Lanes[0].Inc = 30.0;
                m.Lanes[1].Inc = 5.0;
                m.Lanes[2].Gold = 0.0;
                m.Lanes[1].Lives = 1;
                LtwRules.SpawnCreep(m, 1, T.CGnome, -1);
                m.Creeps[m.NextCid - 1].Z = T.DoorZ - 0.05;
                m.Lanes[3].Lives = T.MaxLives;
                LtwRules.SpawnCreep(m, 0, T.CGnome, 3);
                m.Creeps[m.NextCid - 1].Z = T.DoorZ - 0.05;
            }
            else if (_labPhase == 2 && m.Clock - _labX["t0"] > 2.0)
            {
                LabM["lane1_out"] = !m.Lanes[1].Alive;
                LabM["catchup_gold"] = (long)m.Lanes[2].Gold;
                LabM["capped"] = m.Lanes[3].Lives;
                LabM["ok"] = GdVar.Int(LabM["gnomes_sent"]) == 20 && ((string)LabM["refused"]!).StartsWith("out of stock", StringComparison.Ordinal)
                    && GdVar.Int(LabM["stock_refilled"]) >= 1 && GdVar.Int(LabM["victim_lives"]) == StartLives - 2 && GdVar.Int(LabM["sender_lives"]) == StartLives + 2
                    && (bool)LabM["lane1_out"]! && GdVar.Int(LabM["catchup_gold"]) == 25 && GdVar.Int(LabM["capped"]) == T.MaxLives;
                Report();
            }
        }
    }
}
