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
            if (curPoint == 0)
            {
                if (tot == 7 || tot == 11)
                    return new CrapsDecision { Point = 0, Pass = "win", Dont = "lose" };
                if (tot == 2 || tot == 3)
                    return new CrapsDecision { Point = 0, Pass = "lose", Dont = "win" };
                if (tot == 12)
                    return new CrapsDecision { Point = 0, Pass = "lose", Dont = "push" };
                return new CrapsDecision { Point = tot, Pass = "", Dont = "" };
            }
            if (tot == curPoint)
                return new CrapsDecision { Point = 0, Pass = "win", Dont = "lose" };
            if (tot == 7)
                return new CrapsDecision { Point = 0, Pass = "lose", Dont = "win" };
            return new CrapsDecision { Point = curPoint, Pass = "", Dont = "" };
        }

        /// <summary>craps.gd:280-281 legal: the bet kinds this table takes.</summary>
        public static bool Legal(string kind)
        {
            return kind == "pass" || kind == "dont";
        }

        /// <summary>craps.gd:255-264 up_face: the die face pointing up (1-6) for a die basis (columns x, y, z,
        /// Godot float32 vectors), or 0 when no face is within COCKED degrees of up.</summary>
        public static int UpFace(Vector3 x, Vector3 y, Vector3 z)
        {
            // craps.gd:256: [[b.y, 1], [-b.y, 6], [b.x, 2], [-b.x, 5], [b.z, 3], [-b.z, 4]]
            var faces = new (Vector3 V, int Face)[]
            {
                (y, 1), (-y, 6), (x, 2), (-x, 5), (z, 3), (-z, 4),
            };
            int best = 0;
            double bd = -2.0;
            foreach (var f in faces)
            {
                float d = GdVec.Dot(f.V.Normalized(), GdVec.Up);
                if (d > bd)
                {
                    bd = d;
                    best = f.Face;
                }
            }
            return bd >= Math.Cos(GdMath.DegToRad(Cocked)) ? best : 0;
        }

        /// <summary>craps.gd:284-293 on_bet: add to this player's row of that kind (the first one), or append a row.</summary>
        public static void OnBet(List<CrapsBet> bets, int pid, string kind, int amount)
        {
            foreach (var b in bets)
            {
                if (b.Pid == pid && b.Kind == kind)
                {
                    b.Amt = b.Amt + amount;
                    return;
                }
            }
            bets.Add(new CrapsBet { Pid = pid, Kind = kind, Amt = amount });
        }

        /// <summary>craps.gd:641-644 the "bets" of _state: chips on PASS and on DON'T PASS ({"pass", "dont"}, in that order).</summary>
        public static GdDict<string, int> BetTotals(IReadOnlyList<CrapsBet> bets)
        {
            var bl = new GdDict<string, int> { ["pass"] = 0, ["dont"] = 0 };
            foreach (var b in bets)
                bl[b.Kind] = bl.Get(b.Kind, 0) + b.Amt;
            return bl;
        }

        /// <summary>craps.gd:653-658 my_state's craps_mine: this player's chips per kind, in bet order.</summary>
        public static GdDict<string, int> Mine(IReadOnlyList<CrapsBet> bets, int pid)
        {
            var mine = new GdDict<string, int>();
            foreach (var b in bets)
            {
                if (b.Pid == pid)
                    mine[b.Kind] = mine.Get(b.Kind, 0) + b.Amt;
            }
            return mine;
        }

        /// <summary>craps.gd:558-592 _rolled: a counted roll of f1 + f2 by player <paramref name="by"/> (whose name is
        /// <paramref name="byName"/>, mode.pname_of). Updates the table (point, msg, led, last rolls, shooter, totals) and
        /// pays the bets when PASS / DON'T resolve. Returns every casino.settle(id, pid, amt, pay, true) as
        /// (pid, amt, pay, true), in bet order. (Sounds and flashes left out.)</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Rolled(CrapsTable t, int by, string byName, int f1, int f2)
        {
            int tot = f1 + f2;
            t.Rolls += 1;
            t.Totals[tot] = t.Totals.Get(tot, 0) + 1;
            t.LastRolls.Insert(0, tot);
            if (t.LastRolls.Count > 8)
                t.LastRolls.RemoveRange(8, t.LastRolls.Count - 8);
            CrapsDecision res = Decide(t.Point, tot);   // the OLD point
            string head = GdFormat.F("%d (%d + %d) by %s", tot, f1, f2, byName);
            if (res.Pass == "")
            {
                if (t.Point == 0)
                    t.Msg = GdFormat.F("%s. POINT IS %d", head, res.Point);
                else
                    t.Msg = GdFormat.F("%s. Point is still %d", head, t.Point);
            }
            else if (res.Pass == "win")
            {
                t.Msg = GdFormat.F("%s. %s! PASS WINS", head, t.Point == 0 ? "WINNER" : "POINT MADE");
            }
            else
            {
                t.Msg = GdFormat.F("%s. %s DON'T PASS WINS", head, t.Point != 0 ? "SEVEN OUT!" : "CRAPS!");
            }
            if (res.Pass == "")
            {
                t.Led = t.Point == 0 ? GdFormat.F("%d\nPOINT IS %d", tot, res.Point) : GdFormat.F("%d\nPOINT %d", tot, t.Point);
            }
            else if (res.Pass == "win")
            {
                t.Led = GdFormat.F("%d\nPASS WINS", tot);
            }
            else
            {
                t.Led = GdFormat.F("%d\n%s", tot, t.Point != 0 ? "SEVEN OUT" : "CRAPS");
            }
            if (t.Point != 0 && res.Pass == "lose")
                t.Shooter = 0;   // seven out: the dice pass on
            t.Point = res.Point;
            if (res.Pass != "")
                return Pay(t.Bets, res);
            return new List<(int Pid, int Amt, int Pay, bool Flag)>();
        }

        /// <summary>craps.gd:611-626 _pay: settle every bet in order (a win pays 2x, a push 1x, a loss 0), then clear them.</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Pay(List<CrapsBet> bets, CrapsDecision res)
        {
            var settles = new List<(int Pid, int Amt, int Pay, bool Flag)>();
            foreach (var b in bets)
            {
                string outcome = b.Kind == "pass" ? res.Pass : res.Dont;
                int amt = b.Amt;
                int pay = outcome == "win" ? amt * 2 : (outcome == "push" ? amt : 0);
                settles.Add((b.Pid, amt, pay, true));
            }
            bets.Clear();
            return settles;
        }
    }
}
