using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.FuseBox
{
    /// <summary>
    /// games/fuse_box/game.gd, the pure parts (cards 94 and 95): panel geometry, the turn rotation, switch counts,
    /// the panel state machine (turns, too slow, resolve, zaps, resets), switch buttons, the fence between the pit and
    /// the bleachers, the round end and overtime.
    /// Engine side (phase 4, on RoundModeBase): build_static / _build_glass / _build_panel (the panels, levers and
    /// their world buttons: _place_slots puts lever i of panel k at LeverPos - n * KNOB_OUT, or under the floor),
    /// _filter_inputs (b &amp; ~6 on every input), _send_state / _c_state / _broadcast_zap / _c_zap and all client
    /// drawing (lamps, rings, bolts, blackout, led_text, button_lit), sounds, voice_fx, bots (bot_input,
    /// _press_switch), extra_results (award lines), unstuck_point, labs.
    /// </summary>
    public static class FuseRules
    {
        /// <summary>game.gd:88 garage half width (x).</summary>
        public const double HalfX = 8.0;
        /// <summary>game.gd:89 garage half depth (z).</summary>
        public const double HalfZ = 7.0;
        /// <summary>game.gd:90</summary>
        public const double WallH = 3.2;
        /// <summary>game.gd:91</summary>
        public const int MaxSw = 7;
        /// <summary>game.gd:92 between levers.</summary>
        public const double Spacing = 0.6;
        /// <summary>game.gd:93 knob height (up position).</summary>
        public const double LeverY = 1.25;
        /// <summary>game.gd:94 panel box depth from the wall.</summary>
        public const double Face = 0.22;
        /// <summary>game.gd:95</summary>
        public const double PanelW = 4.8;
        /// <summary>game.gd:96 knob sticks out this far past the panel face.</summary>
        public const double KnobOut = 0.3;
        /// <summary>game.gd:97 the glass: panels behind it (z &lt; WALL_Z), bleachers in front.</summary>
        public const double WallZ = 2.4;
        /// <summary>game.gd:98 seconds to flip on your turn.</summary>
        public const double TurnT = 5.0;
        /// <summary>game.gd:99 ...with BIG_AT or more players still in.</summary>
        public const double BigTurnT = 4.0;
        /// <summary>game.gd:100</summary>
        public const int BigAt = 7;
        /// <summary>game.gd:101 overtime: every fresh panel has this many switches.</summary>
        public const int OtSw = 2;
        /// <summary>game.gd:102 overtime: seconds per turn.</summary>
        public const double OtTurnT = 3.0;
        /// <summary>game.gd:103 ...once the round clock gets low.</summary>
        public const double SurgeT = 3.5;
        /// <summary>game.gd:104 round_left below this = SURGE.</summary>
        public const double SurgeAt = 30.0;
        /// <summary>game.gd:105 lever clunks down... then we find out.</summary>
        public const double ResolveT = 0.45;
        /// <summary>game.gd:106 pause before the next turn.</summary>
        public const double SafeT = 0.25;
        /// <summary>game.gd:107 zap + blackout, then the panel resets.</summary>
        public const double ZapT = 1.5;
        /// <summary>game.gd:108 a zapped player flies this long before being walked back out.</summary>
        public const double ZapHold = 1.2;
        /// <summary>game.gd:111-115 PANELS: origin and normal (the colours and names are engine side; names BACK, LEFT, RIGHT).</summary>
        public static readonly Vector3[] PanelO = { new Vector3(0f, 0f, (float)-HalfZ), new Vector3((float)-HalfX, 0f, -0.8f), new Vector3((float)HalfX, 0f, -0.8f) };
        /// <summary>game.gd:111-115</summary>
        public static readonly Vector3[] PanelN = { new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f) };
        /// <summary>game.gd:111-115</summary>
        public static readonly string[] PanelName = { "BACK", "LEFT", "RIGHT" };
        /// <summary>game.gd:132-133</summary>
        public static readonly string[] BotNames = { "Sparky", "Volt", "Fuse", "Amp", "Ohm", "Watt", "Breaker", "Socket", "Dimmer",
            "Relay", "Coil", "Diode", "Joule", "Spark", "Tesla" };
        /// <summary>game.gd:168 _init round_time.</summary>
        public const double RoundTime = 75.0;

        // ------------------------------------------------------------------ card 94 (A)

        /// <summary>game.gd:178-179 p_n</summary>
        public static Vector3 PN(int k) => PanelN[k];

        /// <summary>game.gd:182-183 p_r: the panel's right (UP x n).</summary>
        public static Vector3 PR(int k) => GdVec.Up.Cross(PanelN[k]);

        /// <summary>game.gd:186-188 p_yaw (degrees).</summary>
        public static double PYaw(int k)
        {
            Vector3 r = PR(k);
            return GdMath.RadToDeg(Math.Atan2(-r.Z, r.X));
        }

        /// <summary>game.gd:192-194 lever_pos: the knob of lever i of n on panel k, up.</summary>
        public static Vector3 LeverPos(int k, int i, int n) => PanelO[k] + PN(k) * (float)(Face + KnobOut) + PR(k) * (float)((i - (n - 1) * 0.5) * Spacing) + GdVec.Up * (float)LeverY;

        /// <summary>game.gd:396-398 bleacher_spot</summary>
        public static Vector3 BleacherSpot(int i)
        {
            int row = (i / 8) % 2;
            return new Vector3((float)(-5.95 + (i % 8) * 1.7 + row * 0.4), 1.0f, (float)(3.6 + row * 1.7));
        }

        /// <summary>game.gd:402-403 stand_spot: where the active player stands for panel k.</summary>
        public static Vector3 StandSpot(int k) => PanelO[k] + PN(k) * (float)(Face + 0.75) + GdVec.Up * 1.0f;

        /// <summary>game.gd:406-407 in_pit</summary>
        public static bool InPit(Vector3 pos) => pos.Z < WallZ;

        /// <summary>game.gd:410-418 panels_needed (labs left out).</summary>
        public static int PanelsNeeded(int alive)
        {
            if (alive >= 7)
                return 3;
            if (alive >= 5)
                return 2;
            return 1;
        }

        /// <summary>game.gd:777-782 _sw_of: "sw.k.i" -&gt; (k, i); anything else (-1, -1). Godot int(String) parsing.</summary>
        public static (int K, int I) SwOf(string bid)
        {
            var parts = bid.Split('.');
            if (parts.Length != 3 || parts[0] != "sw")
                return (-1, -1);
            return ((int)GdVar.Int(parts[1]), (int)GdVar.Int(parts[2]));
        }

        /// <summary>game.gd:499-504 alive_ids: everyone not zapped, with a body.</summary>
        public static List<int> AliveIds(FbState s, FbRoster r)
        {
            var o = new List<int>();
            foreach (int pid in r.Everyone)
                if (!s.Out.Has(pid) && r.Bodies.Has(pid))
                    o.Add(pid);
            return o;
        }

        /// <summary>game.gd:421-432 sw_count: switches on a fresh panel (per player it serves + 2, 4..7; at most 5 with
        /// three panels; POWER SURGE: 2 fewer, at least 3; overtime OT_SW).</summary>
        public static int SwCount(FbState s, FbRoster r)
        {
            int on = 0;
            foreach (var P in s.Panels)
                if (P.On)
                    on += 1;
            int per = (int)Math.Ceiling((double)AliveIds(s, r).Count / Math.Max(on, 1));
            if (s.M.Overtime)
                return OtSw;
            int sw = (int)GdMath.ClampI(per + 2, 4, on >= 3 ? 5 : MaxSw);
            if (s.M.Phase == "play" && s.M.RoundLeft < SurgeAt)
                sw = Math.Max(sw - 2, 3);
            return sw;
        }

        /// <summary>game.gd:519-525 turn_len</summary>
        public static double TurnLen(FbState s, FbRoster r)
        {
            if (s.M.Overtime)
                return OtTurnT;
            double t = AliveIds(s, r).Count >= BigAt ? BigTurnT : TurnT;
            return s.M.RoundLeft < SurgeAt ? Math.Min(t, SurgeT) : t;
        }

        /// <summary>game.gd:945-950 _nm: roster name, else the body's pname (even ""), else "someone".</summary>
        public static string NameOf(FbRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            if (r.Bodies.TryGetValue(pid, out var p))
                return p.PName;
            return "someone";
        }

        /// <summary>game.gd:740-746 _unflipped</summary>
        public static List<int> Unflipped(FbState s, int k)
        {
            var l = new List<int>();
            var P = s.Panels[k];
            for (int i = 0; i < P.N; i++)
                if (!P.Flipped[i])
                    l.Add(i);
            return l;
        }

        /// <summary>game.gd:896-901 _turn_panel: where pid is mid-turn (choosing or waiting for the click), or -1.</summary>
        public static int TurnPanel(FbState s, int pid)
        {
            for (int k = 0; k < s.Panels.Count; k++)
            {
                var P = s.Panels[k];
                if (P.On && P.Pid == pid && (P.Stage == FbStage.Turn || P.Stage == FbStage.Resolve))
                    return k;
            }
            return -1;
        }

        /// <summary>game.gd:785-790 button_enabled: only on your own turn at that panel, a switch still up.</summary>
        public static bool ButtonEnabled(FbState s, int pid, string bid)
        {
            var sw = SwOf(bid);
            if (sw.K < 0 || sw.K >= s.Panels.Count || s.M.Phase != "play" || s.Out.Has(pid))
                return false;
            var P = s.Panels[sw.K];
            if (!(P.On && P.Stage == FbStage.Turn && P.Pid == pid && sw.I < P.N))
                return false;
            int i = sw.I < 0 ? sw.I + P.Flipped.Count : sw.I;   // (GDScript arrays take negative indexes from the end)
            return !P.Flipped[i];
        }

        /// <summary>game.gd:538-548 overtime_pick: the most safe flips this round (strict &gt;), with a body.</summary>
        public static List<int> OvertimePick(FbState s, FbRoster r, List<int> tied)
        {
            int best = 0;
            long bs = -1;
            foreach (int pid in tied)
            {
                if (!r.Bodies.Has(pid))
                    continue;
                long sc = s.RoundSafe.Get(pid, 0);
                if (sc > bs)
                {
                    bs = sc;
                    best = pid;
                }
            }
            return best != 0 ? new List<int> { best } : new List<int>();
        }

        /// <summary>game.gd:1630-1635 unstuck_allowed</summary>
        public static string UnstuckAllowed(FbState s, int pid)
        {
            if (s.M.Phase == "play" && TurnPanel(s, pid) >= 0)
                return "It's your turn: pick a switch first!";
            if (s.Hold.Has(pid))
                return "Zap! Wait until you land.";
            return "";
        }

        // ------------------------------------------------------------------ card 95 (B)

        static void Respawn(FbState s, FbBody p, Vector3 at)
        {
            s.Log.Add(new FbCall("respawn", p.Pid, at));
            p.Pos = at;
        }

        /// <summary>game.gd:435-479 setup_round without the labs: the round's bookkeeping, everyone back in, the turn
        /// queue (everyone(), Array.shuffle), the panels (on for the players there are) and their first reset.</summary>
        public static void SetupRound(FbState s, FbRoster r, GodotGlobalRandom g)
        {
            s.Clock = 0.0;
            s.Out.Clear();
            s.Hold.Clear();
            s.FirstZapDone = false;
            s.RoundSafe.Clear();
            foreach (int pid in r.Everyone)
                if (r.Bodies.TryGetValue(pid, out var p))
                    p.Eliminated = false;
            s.Queue = new List<int>(r.Everyone);
            g.Shuffle(s.Queue);
            s.Panels.Clear();
            int need = PanelsNeeded(s.Queue.Count);
            for (int k = 0; k < PanelO.Length; k++)
                s.Panels.Add(new FbPanel { On = k < need, Stage = k < need ? FbStage.Wait : FbStage.Off, St = 0.2 + k * 0.5 });
            for (int k = 0; k < PanelO.Length; k++)
            {
                if (s.Panels[k].On)
                {
                    ResetPanel(s, r, k, g);
                    s.Panels[k].St = 0.1 + k * 0.6;
                }
            }
        }

        /// <summary>game.gd:482-496 _reset_panel: a fresh row of SwCount switches, one of them bad (randi() % n).</summary>
        public static void ResetPanel(FbState s, FbRoster r, int k, GodotGlobalRandom g)
        {
            var P = s.Panels[k];
            P.N = SwCount(s, r);
            P.Flipped = new List<bool>();
            for (int i = 0; i < P.N; i++)
                P.Flipped.Add(false);
            P.Bad = (int)(g.Randi() % (uint)P.N);
            P.Pid = 0;
            P.Lever = -1;
            P.By = 0;
            P.Msg = "";
            P.Stage = FbStage.Wait;
            P.St = SafeT;
        }

        /// <summary>game.gd:514-516 timeout_winners: whoever is still in (the round length is noted).</summary>
        public static List<int> TimeoutWinners(FbState s, FbRoster r)
        {
            s.RoundLens.Add(GdMath.Snapped(s.Clock, 0.1));
            return AliveIds(s, r);
        }

        /// <summary>game.gd:528-535 overtime_begin: waiting panels come back with OT_SW switches. Always true.</summary>
        public static bool OvertimeBegin(FbState s, FbRoster r, GodotGlobalRandom g)
        {
            s.OtRounds += 1;
            for (int k = 0; k < s.Panels.Count; k++)
                if (s.Panels[k].On && s.Panels[k].Stage == FbStage.Wait)
                    ResetPanel(s, r, k, g);
            return true;
        }

        /// <summary>game.gd:611-631 round_tick without the labs: the panels, then the round's end (the last ones zapped
        /// in one tick share it).</summary>
        public static void RoundTick(FbState s, FbRoster r, double dt, GodotGlobalRandom g)
        {
            s.Clock += dt;
            s.ZappedTick.Clear();
            WakePanels(s, r, g);
            for (int k = 0; k < s.Panels.Count; k++)
                PanelTick(s, r, k, dt, g);
            var alive = AliveIds(s, r);
            int n = r.Everyone.Count;
            if ((n >= 2 && alive.Count <= 1) || (n == 1 && alive.Count == 0))
            {
                s.RoundLens.Add(GdMath.Snapped(s.Clock, 0.1));
                if (alive.Count == 0 && n >= 2)
                {
                    s.Doubles += 1;
                    EndRound(s, new List<int>(s.ZappedTick));
                }
                else
                    EndRound(s, alive);
            }
            s.ZappedTick.Clear();
        }

        static void EndRound(FbState s, List<int> winners)
        {
            s.Log.Add(new FbCall("end", W: winners));
            s.M.Phase = "post";
        }

        /// <summary>game.gd:634-698 _panel_tick: WAIT (shut off when not needed; the next player's turn: TurnLen, the
        /// bot think time draw, sent to the panel), TURN (too slow: a random switch is flipped for you), RESOLVE (the
        /// bad one zaps; else a safe flip), ZAP (then a reset).</summary>
        public static void PanelTick(FbState s, FbRoster r, int k, double dt, GodotGlobalRandom g)
        {
            var P = s.Panels[k];
            switch (P.Stage)
            {
                case FbStage.Wait:
                {
                    P.St -= dt;
                    if (P.St > 0.0)
                        return;
                    int on = 0;
                    foreach (var Q in s.Panels)
                        if (Q.On)
                            on += 1;
                    if (k != 0 && on > PanelsNeeded(AliveIds(s, r).Count))
                    {
                        P.On = false;
                        P.Stage = FbStage.Off;
                        return;
                    }
                    int pid = NextPlayer(s, r);
                    if (pid == 0)
                        return;
                    P.Pid = pid;
                    P.T = TurnLen(s, r);
                    P.Tt = P.T;
                    P.Msg = "";
                    P.Stage = FbStage.Turn;
                    s.Turns += 1;
                    s.BotThink[pid] = g.Randf() > 0.08 ? g.RandfRange(0.5, 2.3) : 9.0;
                    SendToPanel(s, r, k, pid);
                    break;
                }
                case FbStage.Turn:
                {
                    if (s.Out.Has(P.Pid) || !r.Bodies.Has(P.Pid))
                    {
                        P.Stage = FbStage.Wait;
                        P.St = SafeT;
                        return;
                    }
                    P.T -= dt;
                    if (P.T <= 0.0)
                    {
                        var left = Unflipped(s, k);
                        if (left.Count > 0)
                        {
                            s.TooSlow[P.Pid] = s.TooSlow.Get(P.Pid, 0) + 1;
                            P.Msg = "TOO SLOW! The panel picked one";
                            Flip(s, k, left[(int)(g.Randi() % (uint)left.Count)], P.Pid);
                        }
                    }
                    break;
                }
                case FbStage.Resolve:
                {
                    P.St -= dt;
                    if (P.St > 0.0)
                        return;
                    if (P.Lever == P.Bad)
                        Zap(s, r, k, P.By);
                    else
                    {
                        ModeScoring.Bump(s.SafeFlips, P.By);
                        s.RoundSafe[P.By] = s.RoundSafe.Get(P.By, 0) + 1;
                        P.Stage = FbStage.Wait;
                        P.St = SafeT;
                        P.Pid = 0;
                    }
                    break;
                }
                case FbStage.Zap:
                    P.St -= dt;
                    if (P.St <= 0.0)
                        ResetPanel(s, r, k, g);
                    break;
            }
        }

        /// <summary>game.gd:701-715 _wake_panels: more panels when more players are in.</summary>
        public static void WakePanels(FbState s, FbRoster r, GodotGlobalRandom g)
        {
            int on = 0;
            foreach (var P in s.Panels)
                if (P.On)
                    on += 1;
            int need = PanelsNeeded(AliveIds(s, r).Count);
            for (int k = 0; k < s.Panels.Count; k++)
            {
                if (on >= need)
                    return;
                if (!s.Panels[k].On)
                {
                    s.Panels[k].On = true;
                    on += 1;
                    ResetPanel(s, r, k, g);
                    s.Panels[k].St = 0.4;
                }
            }
        }

        /// <summary>game.gd:720-737 _next_player: late joiners join the back of the queue; the first in the rotation who
        /// is in, here and not busy at another panel goes to the back and is returned (0 = nobody).</summary>
        public static int NextPlayer(FbState s, FbRoster r)
        {
            foreach (int pid in r.Everyone)
                if (!s.Queue.Contains(pid) && !s.Out.Has(pid))
                    s.Queue.Add(pid);
            for (int j = 0; j < s.Queue.Count; j++)
            {
                int pid = s.Queue[j];
                if (s.Out.Has(pid) || !r.Bodies.Has(pid))
                    continue;
                bool busy = false;
                foreach (var Q in s.Panels)
                    if (Q.On && Q.Pid == pid && (Q.Stage == FbStage.Turn || Q.Stage == FbStage.Resolve))
                        busy = true;
                if (busy)
                    continue;
                s.Queue.RemoveAt(j);
                s.Queue.Add(pid);
                return pid;
            }
            return 0;
        }

        /// <summary>game.gd:750-761 _flip: the active player's lever goes down; RESOLVE_T of suspense.</summary>
        public static void Flip(FbState s, int k, int i, int by)
        {
            var P = s.Panels[k];
            if (P.Stage != FbStage.Turn || by != P.Pid)
                return;
            P.Flipped[i < 0 ? i + P.Flipped.Count : i] = true;
            P.Lever = i;
            P.By = by;
            P.Stage = FbStage.Resolve;
            P.St = ResolveT;
        }

        /// <summary>game.gd:793-797 on_button: a press that ButtonEnabled allows flips the switch.</summary>
        public static void OnButton(FbState s, int pid, string bid)
        {
            var sw = SwOf(bid);
            if (sw.K >= 0 && ButtonEnabled(s, pid, bid))
            {
                s.Presses += 1;
                Flip(s, sw.K, sw.I, pid);
            }
        }

        /// <summary>game.gd:854-860 _send_to_panel: onto the panel's stripe, facing it.</summary>
        public static void SendToPanel(FbState s, FbRoster r, int k, int pid)
        {
            if (!r.Bodies.TryGetValue(pid, out var p))
                return;
            Respawn(s, p, StandSpot(k));
            p.Facing = -PN(k);
        }

        /// <summary>game.gd:865-887 _fence_tick: zap flights end; a mid-turn player outside the pit goes back to their
        /// panel; anyone else in the pit (or fallen) goes back to the bleachers (Fenced counts real slips).</summary>
        public static void FenceTick(FbState s, FbRoster r, double dt, GodotGlobalRandom g)
        {
            if (s.Panels.Count == 0)
                return;
            foreach (var p in r.Bodies.Values())
            {
                int pid = p.Pid;
                if (s.Hold.Has(pid))
                {
                    s.Hold[pid] = s.Hold[pid] - dt;
                    if (s.Hold[pid] > 0.0)
                        continue;
                    s.Hold.Remove(pid);
                    s.LastTurn[pid] = s.Clock;
                }
                Vector3 pos = p.Pos;
                int k = s.M.Phase == "play" ? TurnPanel(s, pid) : -1;
                if (k >= 0)
                {
                    s.LastTurn[pid] = s.Clock;
                    if (!InPit(pos + new Vector3(0f, 0f, 0.2f)) || pos.Y < -1.0)
                        Respawn(s, p, StandSpot(k));
                }
                else if (InPit(pos - new Vector3(0f, 0f, 0.05f)) || pos.Y < -1.0)
                {
                    if (pos.Y > -1.0 && s.Clock - s.LastTurn.Get(pid, -99.0) > 1.0)
                        s.Fenced += 1;
                    Respawn(s, p, BleacherFor(r, pid, g));
                }
            }
        }

        /// <summary>game.gd:890-892 _bleacher_for: your bleacher spot, jittered (two randf_range draws, x then z).</summary>
        public static Vector3 BleacherFor(FbRoster r, int pid, GodotGlobalRandom g)
        {
            int i = Math.Max(r.Everyone.IndexOf(pid), 0);
            float x = (float)g.RandfRange(-0.3, 0.3);
            float z = (float)g.RandfRange(-0.2, 0.2);
            return BleacherSpot(i) + new Vector3(x, 0f, z);
        }

        /// <summary>game.gd:904-942 _zap: the panel zaps; the victim is out (fried, first out), flung away from the
        /// lever ("knock" 2.2, "imp"), held ZAP_HOLD, named on the panel; their turn elsewhere ends.</summary>
        public static void Zap(FbState s, FbRoster r, int k, int victim)
        {
            var P = s.Panels[k];
            P.Stage = FbStage.Zap;
            P.St = ZapT;
            s.Zaps += 1;
            Vector3 lp = LeverPos(k, P.Lever >= 0 ? P.Lever : P.Bad, P.N);
            if (r.Bodies.TryGetValue(victim, out var p) && !s.Out.Has(victim))
            {
                s.Out[victim] = true;
                s.ZappedTick.Add(victim);
                p.Eliminated = true;
                s.Fried[victim] = s.Fried.Get(victim, 0) + 1;
                if (!s.FirstZapDone && r.Bodies.Count >= 3)
                    s.FirstOut[victim] = s.FirstOut.Get(victim, 0) + 1;
                s.FirstZapDone = true;
                Vector3 away = PN(k);
                Vector3 to = p.Pos - lp;
                to.Y = 0f;
                if (to.LengthGd() > 0.3)
                    away = (away + to.Normalized()).Normalized();
                s.Log.Add(new FbCall("knock", victim, X: 2.2));
                s.Log.Add(new FbCall("imp", victim, (away * 6.5f + GdVec.Up * 5.0f) * (float)p.Mass));
                s.Hold[victim] = ZapHold;
                int left = AliveIds(s, r).Count;
                P.Msg = GdFormat.F("%s is out%s", NameOf(r, victim), left > 1 ? GdFormat.F("  ·  %d left", left) : "");
                for (int j = 0; j < s.Panels.Count; j++)
                {
                    var Q = s.Panels[j];
                    if (j != k && Q.On && Q.Pid == victim && Q.Stage == FbStage.Turn)
                    {
                        Q.Stage = FbStage.Wait;
                        Q.St = SafeT;
                        Q.Pid = 0;
                    }
                }
            }
        }

        /// <summary>game.gd:957-959 on_player_fell: back to your panel mid-turn, else the bleachers.</summary>
        public static void OnPlayerFell(FbState s, FbRoster r, FbBody p, GodotGlobalRandom g)
        {
            int k = s.M.Phase == "play" ? TurnPanel(s, p.Pid) : -1;
            Respawn(s, p, k >= 0 ? StandSpot(k) : BleacherFor(r, p.Pid, g));
        }

        /// <summary>game.gd:962-965 on_player_spawned: joined mid-round = out until the next round.</summary>
        public static void OnPlayerSpawned(FbState s, FbBody p)
        {
            if (s.M.RoundN > 0 && s.M.Phase == "play")
            {
                s.Out[p.Pid] = true;
                p.Eliminated = true;
            }
        }
    }
}
