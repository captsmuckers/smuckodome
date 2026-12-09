using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>The live TREEHOUSE CLIMB round (wing_machine.gd:36 <c>rnd</c> plus the keys climb.gd:115-119 adds).
    /// <c>null</c> stands for <c>rnd = {}</c> (no round).</summary>
    public sealed class ClimbRound
    {
        public int Pid;
        public int Bet;
        /// <summary>"mult": what you'd cash out at.</summary>
        public double Mult = 1.0;
        /// <summary>"step": rows climbed.</summary>
        public int Step;
        /// <summary>"diff": the difficulty of this round.</summary>
        public int Diff;
        /// <summary>"rot": per row, the rotten boards (secret until stepped past).</summary>
        public List<List<int>> Rot = new List<List<int>>();
        /// <summary>"path": the board stepped on at each row.</summary>
        public List<int> Path = new List<int>();
        /// <summary>"fell": stepped on a rotten board.</summary>
        public bool Fell;
    }

    /// <summary>A round ending: what wing_machine.gd passes to casino.settle(id, pid, bet, pay, true).</summary>
    public sealed class ClimbSettle
    {
        public int Pid;
        public int Bet;
        public long Pay;
        /// <summary>"cash", "top" or "fell".</summary>
        public string Why = "";
    }

    /// <summary>
    /// scripts/lobby/casino/climb.gd: TREEHOUSE CLIMB, the rules only (card L1-39 climb). 8 rows of boards; some are
    /// rotten. Every safe step multiplies the stake (EDGE / safe_p^rows); a rotten board loses it; cash out any time
    /// after the first step, the top row cashes out for you. The wing_machine.gd pay helpers it settles with
    /// (snapped_mult, pay_of, mult_s) are copied here so the class stands alone.
    /// Left out: board/plank positions (board_btn, plank_pos, _pile, _foot), the look, labels, the camera, networking.
    /// </summary>
    public static class ClimbRules
    {
        /// <summary>climb.gd:15</summary>
        public const int Rows = 8;
        /// <summary>climb.gd:16</summary>
        public const double Edge = 0.95;
        /// <summary>climb.gd:17 DIFFS[d][0]: the name.</summary>
        public static readonly string[] DiffNames = { "EASY", "MEDIUM", "HARD" };
        /// <summary>climb.gd:17 DIFFS[d][1]: boards a row.</summary>
        public static readonly int[] DiffBoards = { 4, 3, 4 };
        /// <summary>climb.gd:17 DIFFS[d][2]: rotten boards a row.</summary>
        public static readonly int[] DiffRotten = { 1, 1, 2 };

        /// <summary>climb.gd:32-33 boards.</summary>
        public static int Boards(int d)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:36-37 safe_p: the chance a board is sound.</summary>
        public static double SafeP(int d)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:40-41 mult_at: EDGE / safe_p^rows (1.0 before the first row).</summary>
        public static double MultAt(int d, int rows)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:44-57 _roll_rot (without the labs' force list): per row, DIFFS[d][2] boards popped from
        /// range(boards) with randi_range(0, pool.size() - 1).</summary>
        public static List<List<int>> RollRot(GodotRng rng, int d)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:60-86 lab_rtp: n seeded rounds (random bet, difficulty and target row).</summary>
        public static (int Rounds, double Rtp, int Tops) LabRtp(int n, long seedV = 51)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:90-100 can: may this button be pressed now? (rnd null = no round.)</summary>
        public static bool Can(ClimbRound? rnd, string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:104-106 act "d&lt;n&gt;": the difficulty picked, clampi(int(n), 0, 2).</summary>
        public static int DiffOf(string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:228-233 on_bet + climb.gd:115-119 begin: the round starts at the difficulty picked
        /// and the rotten boards are rolled.</summary>
        public static ClimbRound Begin(int pid, int bet, int diff, GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:122-136 step onto board i of the next row. Returns null while the round goes on, or the
        /// settlement when it ends (a rotten board: bust "fell"; the top row: cash_out "top"). The caller drops the round.</summary>
        public static ClimbSettle? Step(ClimbRound rnd, int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:297-302 cash_out: pays pay_of(bet, snapped_mult(mult)).</summary>
        public static ClimbSettle CashOut(ClimbRound rnd, string why = "cash")
        {
            throw new NotImplementedException();
        }

        /// <summary>climb.gd:139-151 view: what the machine shows. Returns {"diff"} with no round, else also "path",
        /// "rot" (only the rows already stepped on) and "fell".</summary>
        public static GdDict<string, object?> View(ClimbRound? rnd, int diff)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:331-332 snapped_mult: floorf(m * 100.0 + 0.0001) / 100.0.</summary>
        public static double SnappedMult(double m)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:335-336 pay_of: int(floor(bet * snapped_mult(mult) + 0.0001)).</summary>
        public static long PayOf(long bet, double mult)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:339-340 mult_s: "x%.2f" under 100, else "x%d" of int(m).</summary>
        public static string MultS(double m)
        {
            throw new NotImplementedException();
        }
    }
}
