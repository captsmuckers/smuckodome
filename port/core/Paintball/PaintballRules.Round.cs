using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// The engine-side parts server_tick calls (paintball.gd:556-653), in the order it calls them. The Unity mode
    /// implements it; the golden test logs the same calls the exporter's shims log ("fill_teams", "hedges", "stop",
    /// "begin", the problem tick counts, the sync count).
    /// </summary>
    public interface IPbRoundHooks
    {
        /// <summary>paintball.gd:478 _fill_teams (filler bots: PC).</summary>
        void FillTeams();
        /// <summary>paintball.gd:412 _respawn_hedges (props: PC).</summary>
        void RespawnHedges();
        /// <summary>paintball.gd:1363 _stop_problems (PaintballProblems.StopProblems; it empties s.Active).</summary>
        void StopProblems();
        /// <summary>paintball.gd:1338 _begin_problem.</summary>
        void BeginProblem(string pr);
        /// <summary>paintball.gd:1391 _tick_problem.</summary>
        void TickProblem(string pr, double dt);
        /// <summary>paintball.gd:654 _tick_players (PaintballRules.TickPlayers).</summary>
        void TickPlayers(double dt);
        /// <summary>paintball.gd:1276 _tick_balloons (PC).</summary>
        void TickBalloons(double dt);
        /// <summary>paintball.gd:1199 _tick_pickups (PC).</summary>
        void TickPickups(double dt);
        /// <summary>paintball.gd:789 _tick_tramps (PC).</summary>
        void TickTramps();
        /// <summary>paintball.gd:1095 _flush_tracers (PaintballCodec).</summary>
        void FlushTracers();
        /// <summary>paintball.gd:1128 _sync (PaintballCodec), every 0.1 s.</summary>
        void Sync();
    }

    /// <summary>
    /// scripts/modes/paintball.gd part B (card P4-PB-03): the round machine (444-477 _start_round, 517-537 _end_round,
    /// 556-643 server_tick: overtime, the problem order, wipes), 644-650 _record_history, 1862-1863 is_over.
    /// The golden sessions also run _eliminate (1047-1077, PaintballRules.Players.cs). Golden:
    /// port/golden/paintball_rules/rounds.json.
    /// </summary>
    public static partial class PaintballRules
    {
        /// <summary>
        /// paintball.gd:444-474 _start_round. respawn(p, at) = log ("respawn", pid, at) and set p.Pos = at (the mode
        /// teleports the body; mode.gd:207).
        /// </summary>
        public static void StartRound(PbState s, GodotGlobalRandom g, IPbRoundHooks h)
        {
            s.RoundN += 1;
            s.RoundT = 0.0;
            s.RoundWinner = -1;
            h.StopProblems();
            s.Active = new List<string> { s.ProblemOrder[(s.RoundN - 1) % s.ProblemOrder.Count] };
            s.Out.Clear();
            s.Overtime = false;
            s.OtT = 0.0;
            s.RoundDmg = new[] { 0.0, 0.0 };
            s.HeadT = new[] { 0.0, 0.0 };
            s.OutT.Clear();
            s.Soak.Clear();
            h.RespawnHedges();
            s.Log.Add(new PbCall("all", "_c_clear", new object?[0]));
            h.FillTeams();
            var n = new[] { 0, 0 };
            foreach (var p in Players(s))
            {
                int t = TeamRules.TeamOf(s.Teams, s.TeamPlan, p.Pid);
                p.Team = t;
                n[t] += 1;
                p.Eliminated = false;
                Fresh(s, p.Pid);
                var at = SpawnPoint(s, p.Pid, n[t] - 1, g);
                s.Log.Add(new PbCall("respawn", p.Pid, at));
                p.Pos = at;
                p.Facing = new Vector3(t == 0 ? 1f : -1f, 0f, 0f);
                s.Hist.Remove(p.Pid);
            }
            s.Contested = n[0] > 0 && n[1] > 0;
            s.BoardDirty = true;
            s.Log.Add(new PbCall("say", s.RoundN == 1 ? GdFormat.F("%s\nROUND 1", s.Map!.Name) : GdFormat.F("ROUND %d", (long)s.RoundN), true));
        }

        /// <summary>paintball.gd:517-535 _end_round (t -1 = a drawn round; Net.log_line is not ported).</summary>
        public static void EndRound(PbState s, int t, string why, IPbRoundHooks h)
        {
            s.RoundWinner = t;
            s.Overtime = false;
            s.Pause = PauseTime;
            h.StopProblems();
            foreach (var p in Players(s))
                if (!s.Out.Get(p.Pid, false))
                    s.Survived[p.Pid] = s.Survived.Get(p.Pid, 0) + 1;
            if (t >= 0)
                s.Points[t] += 1;
            int need = WinsNeeded(s);
            if (s.Points[0] >= need || s.Points[1] >= need)
                s.Winner = s.Points[0] > s.Points[1] ? 0 : 1;
            else if (s.RoundN >= need * 2 + 1)   // (draws: best of 3 stops after 5 rounds)
                s.Winner = s.Points[0] == s.Points[1] ? 2 : (s.Points[0] > s.Points[1] ? 0 : 1);
            s.BoardDirty = true;
            if (s.Lab.StartsWith("paintball", StringComparison.Ordinal))
            {
                var rounds = s.LabM.Get("rounds", null) is List<object?> old ? new List<object?>(old) : new List<object?>();
                rounds.Add(t);
                s.LabM["rounds"] = rounds;
            }
        }

        /// <summary>paintball.gd:556-641 server_tick (mode.gd:83-85 super: time_left; PbLab.tick and the filler bots' think are PC).</summary>
        public static void ServerTick(PbState s, double dt, GodotGlobalRandom g, IPbRoundHooks h)
        {
            if (s.TimeLeft > 0.0)
                s.TimeLeft = Math.Max(0.0, s.TimeLeft - dt);
            s.Clock += dt;
            RecordHistory(s);
            h.TickBalloons(dt);
            h.TickPickups(dt);
            h.TickPlayers(dt);
            h.TickTramps();   // (always: between rounds and in the mechanic labs too)
            h.FlushTracers();
            s.SyncT -= dt;
            if (s.SyncT <= 0.0)
            {
                s.SyncT = 0.1;
                h.Sync();
            }
            if (s.Pause > 0.0)
            {
                s.Pause -= dt;
                if (s.Pause <= 0.0 && s.Winner < 0)
                    StartRound(s, g, h);
                return;
            }
            if (s.Winner >= 0)
                return;
            s.RoundT += dt;
            for (int t = 0; t < 2; t++)
                if (s.HeadT[t] > 0.0)
                    s.HeadT[t] = Math.Max(0.0, s.HeadT[t] - dt);
            double rt = RoundTime(s);
            // (PbLab.quiet(): the mechanic labs return here; PC)
            bool lab = s.Lab.StartsWith("paintball", StringComparison.Ordinal);
            double firstAt = !lab ? 8.0 : 2.0;
            double secondAt = !lab ? 45.0 : 10.0;
            if (s.RoundT - dt < firstAt && s.RoundT >= firstAt)
                h.BeginProblem(s.Active[0]);
            if (s.RoundT - dt < secondAt && s.RoundT >= secondAt && s.ProblemOrder.Count > 1)
            {
                string nxt = s.ProblemOrder[(s.RoundN + 2) % s.ProblemOrder.Count];
                if (nxt == s.Active[0])
                    nxt = s.ProblemOrder[(s.RoundN + 3) % s.ProblemOrder.Count];
                if (nxt != s.Active[0])
                {
                    s.Active.Add(nxt);
                    h.BeginProblem(nxt);
                }
            }
            foreach (var pr in s.Active)
                if (s.RoundT >= firstAt && (pr == s.Active[0] || s.RoundT >= secondAt))
                    h.TickProblem(pr, dt);
            if (s.Contested)
            {
                int a0 = AliveOf(s, 0), a1 = AliveOf(s, 1);
                if (a0 == 0 && a1 == 0)
                {
                    // Both wiped on the same tick (the overtime drip, a trade): more damage dealt this round takes it.
                    int dw = Math.Abs(s.RoundDmg[0] - s.RoundDmg[1]) < 1.0 ? -1 : (s.RoundDmg[0] > s.RoundDmg[1] ? 0 : 1);
                    EndRound(s, dw, "everyone got painted", h);
                }
                else if (a0 == 0)
                    EndRound(s, 1, "RED wiped out", h);
                else if (a1 == 0)
                    EndRound(s, 0, "BLUE wiped out", h);
                else if (s.RoundT >= rt && !s.Overtime)
                {
                    s.Overtime = true;   // both teams still standing: OVERTIME (no win for hiding at base)
                    s.OtT = 0.0;
                    s.Log.Add(new PbCall("say", "OVERTIME", true));
                }
                else if (s.Overtime)
                {
                    s.OtT += dt;
                    foreach (var p in Players(s))
                    {
                        if (s.Out.Get(p.Pid, false))
                            continue;
                        var ps = Ps(s, p.Pid);
                        ps.Hp -= OtDrip * dt;
                        ps.Hurt = s.Clock;   // (no regen in overtime)
                        if (ps.Hp <= 0.0)
                            Eliminate(s, p, 0, false, g);
                    }
                    if (s.OtT >= OtMax)
                    {
                        // Still both standing: the team that dealt more damage this round, then more paint health left.
                        var hp = new[] { 0.0, 0.0 };
                        foreach (var p in Players(s))
                            if (!s.Out.Get(p.Pid, false))
                                hp[p.Team] += Ps(s, p.Pid).Hp;
                        int w = s.RoundDmg[0] > s.RoundDmg[1] ? 0 : 1;
                        if (Math.Abs(s.RoundDmg[0] - s.RoundDmg[1]) < 1.0)
                            w = Math.Abs(hp[0] - hp[1]) < 1.0 ? -1 : (hp[0] > hp[1] ? 0 : 1);
                        EndRound(s, w, "overtime: more damage dealt", h);
                    }
                }
            }
            else if (TeamPlayers(s, 0).Count > 0 && TeamPlayers(s, 1).Count > 0)
            {
                s.RoundN -= 1;   // people joined a round that had nobody to fight: start it properly
                StartRound(s, g, h);
            }
            else if (s.RoundT >= rt)
            {
                EndRound(s, -1, "nobody to fight", h);
                s.Winner = 2;   // nobody on the other team: one practice round is enough
            }
        }

        /// <summary>paintball.gd:644-650 _record_history (lag compensation samples per player).</summary>
        public static void RecordHistory(PbState s)
        {
            foreach (var p in Players(s))
            {
                var list = s.Hist.Has(p.Pid) ? s.Hist[p.Pid] : new List<HistSample>();
                var ps = Ps(s, p.Pid);
                Guns.HistPush(list, s.Clock, p.Pos, p.Up, ps.Crouch || ps.Slide > 0.0);
                s.Hist[p.Pid] = list;
            }
        }

        /// <summary>paintball.gd:1862-1863 is_over.</summary>
        public static bool IsOver(PbState s) => s.Winner >= 0 && s.Pause <= 1.0;
    }
}
