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
        public static Vector3 PN(int k) => throw new NotImplementedException();

        /// <summary>game.gd:182-183 p_r: the panel's right (UP x n).</summary>
        public static Vector3 PR(int k) => throw new NotImplementedException();

        /// <summary>game.gd:186-188 p_yaw (degrees).</summary>
        public static double PYaw(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:192-194 lever_pos: the knob of lever i of n on panel k, up.</summary>
        public static Vector3 LeverPos(int k, int i, int n) => throw new NotImplementedException();

        /// <summary>game.gd:396-398 bleacher_spot</summary>
        public static Vector3 BleacherSpot(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:402-403 stand_spot: where the active player stands for panel k.</summary>
        public static Vector3 StandSpot(int k) => throw new NotImplementedException();

        /// <summary>game.gd:406-407 in_pit</summary>
        public static bool InPit(Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:410-418 panels_needed (labs left out).</summary>
        public static int PanelsNeeded(int alive)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:777-782 _sw_of: "sw.k.i" -&gt; (k, i); anything else (-1, -1). Godot int(String) parsing.</summary>
        public static (int K, int I) SwOf(string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:499-504 alive_ids: everyone not zapped, with a body.</summary>
        public static List<int> AliveIds(FbState s, FbRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:421-432 sw_count: switches on a fresh panel (per player it serves + 2, 4..7; at most 5 with
        /// three panels; POWER SURGE: 2 fewer, at least 3; overtime OT_SW).</summary>
        public static int SwCount(FbState s, FbRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:519-525 turn_len</summary>
        public static double TurnLen(FbState s, FbRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:945-950 _nm: roster name, else the body's pname (even ""), else "someone".</summary>
        public static string NameOf(FbRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:740-746 _unflipped</summary>
        public static List<int> Unflipped(FbState s, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:896-901 _turn_panel: where pid is mid-turn (choosing or waiting for the click), or -1.</summary>
        public static int TurnPanel(FbState s, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:785-790 button_enabled: only on your own turn at that panel, a switch still up.</summary>
        public static bool ButtonEnabled(FbState s, int pid, string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:538-548 overtime_pick: the most safe flips this round (strict &gt;), with a body.</summary>
        public static List<int> OvertimePick(FbState s, FbRoster r, List<int> tied)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1630-1635 unstuck_allowed</summary>
        public static string UnstuckAllowed(FbState s, int pid)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 95 (B)

        /// <summary>game.gd:435-479 setup_round without the labs: the round's bookkeeping, everyone back in, the turn
        /// queue (everyone(), Array.shuffle), the panels (on for the players there are) and their first reset.</summary>
        public static void SetupRound(FbState s, FbRoster r, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:482-496 _reset_panel: a fresh row of SwCount switches, one of them bad (randi() % n).</summary>
        public static void ResetPanel(FbState s, FbRoster r, int k, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:514-516 timeout_winners: whoever is still in (the round length is noted).</summary>
        public static List<int> TimeoutWinners(FbState s, FbRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:528-535 overtime_begin: waiting panels come back with OT_SW switches. Always true.</summary>
        public static bool OvertimeBegin(FbState s, FbRoster r, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:611-631 round_tick without the labs: the panels, then the round's end (the last ones zapped
        /// in one tick share it).</summary>
        public static void RoundTick(FbState s, FbRoster r, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:634-698 _panel_tick: WAIT (shut off when not needed; the next player's turn: TurnLen, the
        /// bot think time draw, sent to the panel), TURN (too slow: a random switch is flipped for you), RESOLVE (the
        /// bad one zaps; else a safe flip), ZAP (then a reset).</summary>
        public static void PanelTick(FbState s, FbRoster r, int k, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:701-715 _wake_panels: more panels when more players are in.</summary>
        public static void WakePanels(FbState s, FbRoster r, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:720-737 _next_player: late joiners join the back of the queue; the first in the rotation who
        /// is in, here and not busy at another panel goes to the back and is returned (0 = nobody).</summary>
        public static int NextPlayer(FbState s, FbRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:750-761 _flip: the active player's lever goes down; RESOLVE_T of suspense.</summary>
        public static void Flip(FbState s, int k, int i, int by)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:793-797 on_button: a press that ButtonEnabled allows flips the switch.</summary>
        public static void OnButton(FbState s, int pid, string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:854-860 _send_to_panel: onto the panel's stripe, facing it.</summary>
        public static void SendToPanel(FbState s, FbRoster r, int k, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:865-887 _fence_tick: zap flights end; a mid-turn player outside the pit goes back to their
        /// panel; anyone else in the pit (or fallen) goes back to the bleachers (Fenced counts real slips).</summary>
        public static void FenceTick(FbState s, FbRoster r, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:890-892 _bleacher_for: your bleacher spot, jittered (two randf_range draws, x then z).</summary>
        public static Vector3 BleacherFor(FbRoster r, int pid, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:904-942 _zap: the panel zaps; the victim is out (fried, first out), flung away from the
        /// lever ("knock" 2.2, "imp"), held ZAP_HOLD, named on the panel; their turn elsewhere ends.</summary>
        public static void Zap(FbState s, FbRoster r, int k, int victim)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:957-959 on_player_fell: back to your panel mid-turn, else the bleachers.</summary>
        public static void OnPlayerFell(FbState s, FbRoster r, FbBody p, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:962-965 on_player_spawned: joined mid-round = out until the next round.</summary>
        public static void OnPlayerSpawned(FbState s, FbBody p)
        {
            throw new NotImplementedException();
        }
    }
}
