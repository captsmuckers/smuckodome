using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>craps.gd:37 one row of <c>bets</c>: {"pid", "kind", "amt"}; kind is "pass" or "dont".</summary>
    public sealed class CrapsBet
    {
        public int Pid;
        public string Kind = "";
        public int Amt;
    }

    /// <summary>craps.gd:595-608 what decide() returns: the new point, and how PASS / DON'T PASS resolve
    /// ("win", "lose", "push" or "" = still riding).</summary>
    public sealed class CrapsDecision
    {
        public int Point;
        public string Pass = "";
        public string Dont = "";
    }

    /// <summary>The craps table's rule state (craps.gd:35-52): the fields _rolled reads and writes.</summary>
    public sealed class CrapsTable
    {
        /// <summary>craps.gd:36 point (0 = come-out).</summary>
        public int Point;
        /// <summary>craps.gd:37 bets.</summary>
        public List<CrapsBet> Bets = new List<CrapsBet>();
        /// <summary>craps.gd:39 last_rolls (newest first, at most 8).</summary>
        public List<int> LastRolls = new List<int>();
        /// <summary>craps.gd:40 msg.</summary>
        public string Msg = "Shooter wanted: step up!";
        /// <summary>craps.gd:44 shooter (0 = anyone's).</summary>
        public int Shooter;
        /// <summary>craps.gd:47 led.</summary>
        public string Led = "COME OUT";
        /// <summary>craps.gd:51 st.rolls.</summary>
        public int Rolls;
        /// <summary>craps.gd:51 st.totals: total -&gt; how many times it was rolled.</summary>
        public GdDict<int, int> Totals = new GdDict<int, int>();
    }

    /// <summary>
    /// scripts/lobby/casino/craps.gd: BACKYARD CRAPS, the rules only (card L1-39 craps).
    /// come-out: 7 / 11 = PASS wins; 2 / 3 = DON'T wins; 12 = PASS loses, DON'T pushes; else = the POINT.
    /// point: the point again = PASS wins; a 7 first = seven out, DON'T wins. A win pays 2x the bet back, a push 1x.
    /// Left out: the dice physics (throw_dice, _tick_dice, _track, _released), geometry, consoles, drawing.
    /// </summary>
    public static class CrapsRules
    {
        /// <summary>craps.gd:17</summary>
        public const int MinBet = 10;
        /// <summary>craps.gd:18</summary>
        public const int MaxBet = 100;
        /// <summary>craps.gd:19</summary>
        public const int StartBet = 25;
        /// <summary>craps.gd:24 a point on and no ROLL for this long: Dale rolls for the shooter.</summary>
        public const double ShooterIdle = 25.0;
        /// <summary>craps.gd:29 a die with no face within this many degrees of up is cocked.</summary>
        public const double Cocked = 15.0;
        /// <summary>craps.gd:65 limit: most one player can have on the table.</summary>
        public const int Limit = 500;

        /// <summary>craps.gd:595-608 decide: the new point and how PASS / DON'T PASS bets resolve for a roll.</summary>
        public static CrapsDecision Decide(int curPoint, int tot)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:280-281 legal: the bet kinds this table takes.</summary>
        public static bool Legal(string kind)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:255-264 up_face: the die face pointing up (1-6) for a die basis (columns x, y, z,
        /// Godot float32 vectors), or 0 when no face is within COCKED degrees of up.</summary>
        public static int UpFace(Vector3 x, Vector3 y, Vector3 z)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:284-293 on_bet: add to this player's row of that kind (the first one), or append a row.</summary>
        public static void OnBet(List<CrapsBet> bets, int pid, string kind, int amount)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:641-644 the "bets" of _state: chips on PASS and on DON'T PASS ({"pass", "dont"}, in that order).</summary>
        public static GdDict<string, int> BetTotals(IReadOnlyList<CrapsBet> bets)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:653-658 my_state's craps_mine: this player's chips per kind, in bet order.</summary>
        public static GdDict<string, int> Mine(IReadOnlyList<CrapsBet> bets, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:558-592 _rolled: a counted roll of f1 + f2 by player <paramref name="by"/> (whose name is
        /// <paramref name="byName"/>, mode.pname_of). Updates the table (point, msg, led, last rolls, shooter, totals) and
        /// pays the bets when PASS / DON'T resolve. Returns every casino.settle(id, pid, amt, pay, true) as
        /// (pid, amt, pay, true), in bet order. (Sounds and flashes left out.)</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Rolled(CrapsTable t, int by, string byName, int f1, int f2)
        {
            throw new NotImplementedException();
        }

        /// <summary>craps.gd:611-626 _pay: settle every bet in order (a win pays 2x, a push 1x, a loss 0), then clear them.</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Pay(List<CrapsBet> bets, CrapsDecision res)
        {
            throw new NotImplementedException();
        }
    }
}
