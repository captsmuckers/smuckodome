using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>pegdrop.gd:259-357 what sim() returns.</summary>
    public sealed class PegdropSim
    {
        /// <summary>The slot (0..6) the ball ends in.</summary>
        public int Slot;
        /// <summary>Seconds from the top to landed.</summary>
        public double T;
        /// <summary>A point every SAMPLE sim steps (30 a second), plus the end (only when wantPath).</summary>
        public List<Vector2> Path = new List<Vector2>();
        /// <summary>Peg-hit times (PackedFloat32Array: float32).</summary>
        public List<float> Hits = new List<float>();
        public Vector2 End;
    }

    /// <summary>
    /// scripts/lobby/casino/pegdrop.gd: the Peg Drop, the rules only (card L1-39 pegdrop). The server rolls the slot at
    /// fixed ODDS (roll_slot) and pays stake * PAYS[slot] when the ball lands; the ball's path is a deterministic sim
    /// every peer runs (sim, pegs, _lcg).
    /// Left out: the launch cache (_warm_one, _cache_ready, _launch_for: which simulated path shows the dealt slot),
    /// ball_at / ride_t (client drawing), the stand and board geometry, networking.
    /// </summary>
    public static class PegdropRules
    {
        /// <summary>pegdrop.gd:19 x stake per slot.</summary>
        public static readonly int[] Pays = { 0, 1, 3, 10, 3, 1, 0 };
        /// <summary>pegdrop.gd:20 the chance of each slot.</summary>
        public static readonly double[] Odds = { 0.285, 0.14, 0.06, 0.03, 0.06, 0.14, 0.285 };
        /// <summary>pegdrop.gd:21</summary>
        public const int MinBet = 25;
        /// <summary>pegdrop.gd:22</summary>
        public const int MaxBet = 100;
        /// <summary>pegdrop.gd:23 the keypad's starting bet.</summary>
        public const int Cost = 50;
        /// <summary>pegdrop.gd:24 the DROP AT buttons (metres from the board's left edge).</summary>
        public static readonly double[] PosU = { 0.6, 1.8, 3.0, 4.2, 5.4 };
        /// <summary>pegdrop.gd:25 between your own drops.</summary>
        public const double Cooldown = 0.8;
        /// <summary>pegdrop.gd:26 board width.</summary>
        public const double W = 6.0;
        /// <summary>pegdrop.gd:27</summary>
        public const double H = 9.0;
        /// <summary>pegdrop.gd:29</summary>
        public const double SlotH = 1.0;
        /// <summary>pegdrop.gd:32</summary>
        public const double BallR = 0.32;
        /// <summary>pegdrop.gd:33</summary>
        public const double PegR = 0.12;
        /// <summary>pegdrop.gd:34 slot dividers: segments with round tops.</summary>
        public const double DivR = 0.04;
        /// <summary>pegdrop.gd:35</summary>
        public const double EntryV = H - 0.55;
        /// <summary>pegdrop.gd:36</summary>
        public const double G = 9.0;
        /// <summary>pegdrop.gd:37</summary>
        public const double Rest = 0.5;
        /// <summary>pegdrop.gd:38</summary>
        public const double SimDt = 1.0 / 120.0;
        /// <summary>pegdrop.gd:39</summary>
        public const int Sample = 4;
        /// <summary>pegdrop.gd:40</summary>
        public const double MaxT = 14.0;
        /// <summary>pegdrop.gd:41 seconds rolled about in the slot before the ball counts as landed.</summary>
        public const double Settle = 0.6;
        /// <summary>pegdrop.gd:42</summary>
        public const double DropT = 0.35;
        /// <summary>pegdrop.gd:43</summary>
        public const int Bins = 12;
        /// <summary>pegdrop.gd:72 limit.</summary>
        public const int Limit = 400;
        /// <summary>pegdrop.gd:227</summary>
        public const double RowTop = 7.9;
        /// <summary>pegdrop.gd:228</summary>
        public const double RowGap = 0.8;
        /// <summary>pegdrop.gd:229</summary>
        public const int Rows = 9;

        /// <summary>pegdrop.gd:199-200 slot_of: board u -&gt; slot.</summary>
        public static int SlotOf(double u)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:209-216 roll_slot: one randf() against the cumulative ODDS (0 if past them all).</summary>
        public static int RollSlot(GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:536 the pay of a ball that lands in slot: stake * PAYS[slot].</summary>
        public static int PayOf(int stake, int slot)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:507-514 on_bet's roll: the drop point wobbles (randf_range(-1, 1) * (1.3 drunk, else 0.15)),
        /// then the slot is rolled. Returns the launch lu and the slot.</summary>
        public static (int Lu, int Slot) RollBet(GodotRng rng, double u, bool drunk)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:596-606 lab_rtp: n rolls from seed 2025 (it reseeds the table's rng).</summary>
        public static (double Rtp, List<int> Slots, bool Ok) LabRtp(int n)
        {
            throw new NotImplementedException();
        }

        static List<Vector2> _pegs = new List<Vector2>();
        static List<(double V, List<int> Pegs)> _rows = new List<(double V, List<int> Pegs)>();

        /// <summary>pegdrop.gd:230-241 pegs: 9 staggered rows (cached, like the GDScript statics).</summary>
        public static List<Vector2> Pegs()
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:222 _rows_c: [row v, peg indices] (built by Pegs()).</summary>
        public static List<(double V, List<int> Pegs)> PegRows()
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:244-245 _lcg: (s * 1103515245 + 12345) &amp; 0x7fffffff in 64-bit (wrapping) ints.</summary>
        public static long Lcg(long s)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:248-249 lu_to_u.</summary>
        public static double LuToU(int lu)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:252-253 u_to_lu.</summary>
        public static int UToLu(double u)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:368-369 bin_of: the launch cache's start bin.</summary>
        public static int BinOf(int lu)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:259-357 sim: one ball dropped in at lu, sideways speed lv, rattle seed; simulated at 120 Hz
        /// until it has rolled about in a slot for SETTLE s (or MAX_T).</summary>
        public static PegdropSim Sim(int lu, int lv, int seedV, bool wantPath = true)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:360-361 pack: one ball as one int (slot, lane, lu, lv, seed, age in 1/20 s, 0..31).</summary>
        public static long Pack(int slot, int lane, int lu, int lv, int seedV, double age)
        {
            throw new NotImplementedException();
        }

        /// <summary>pegdrop.gd:364-365 unpack: [slot, lane, lu, lv, seed, age].</summary>
        public static List<object> Unpack(long code)
        {
            throw new NotImplementedException();
        }
    }
}
