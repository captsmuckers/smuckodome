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
            return (int)GdMath.ClampI((long)(u / (W / 7.0)), 0, 6);
        }

        /// <summary>pegdrop.gd:209-216 roll_slot: one randf() against the cumulative ODDS (0 if past them all).</summary>
        public static int RollSlot(GodotRng rng)
        {
            float r = rng.Randf();
            double acc = 0.0;
            for (int k = 0; k < 7; k++)
            {
                acc += Odds[k];
                if (r < acc)
                    return k;
            }
            return 0;
        }

        /// <summary>pegdrop.gd:536 the pay of a ball that lands in slot: stake * PAYS[slot].</summary>
        public static int PayOf(int stake, int slot)
        {
            return stake * Pays[slot];
        }

        /// <summary>pegdrop.gd:507-514 on_bet's roll: the drop point wobbles (randf_range(-1, 1) * (1.3 drunk, else 0.15)),
        /// then the slot is rolled. Returns the launch lu and the slot.</summary>
        public static (int Lu, int Slot) RollBet(GodotRng rng, double u, bool drunk)
        {
            u += rng.RandfRange(-1.0f, 1.0f) * (drunk ? 1.3 : 0.15);
            int lu = UToLu(u);
            int slot = RollSlot(rng);
            return (lu, slot);
        }

        /// <summary>pegdrop.gd:596-606 lab_rtp: n rolls from seed 2025 (it reseeds the table's rng).</summary>
        public static (double Rtp, List<int> Slots, bool Ok) LabRtp(int n)
        {
            var rng = new GodotRng(2025);
            int back = 0;
            var slots = new List<int> { 0, 0, 0, 0, 0, 0, 0 };
            for (int k = 0; k < n; k++)
            {
                int s = RollSlot(rng);
                slots[s]++;
                back += Pays[s];
            }
            double rtp = (double)back / n;
            return (GdMath.Snapped(rtp, 0.001), slots, rtp > 0.92 && rtp < 0.96);
        }

        static List<Vector2> _pegs = new List<Vector2>();
        static List<(double V, List<int> Pegs)> _rows = new List<(double V, List<int> Pegs)>();

        /// <summary>pegdrop.gd:230-241 pegs: 9 staggered rows (cached, like the GDScript statics).</summary>
        public static List<Vector2> Pegs()
        {
            if (_pegs.Count > 0)
                return _pegs;
            for (int r = 0; r < Rows; r++)
            {
                double v = RowTop - r * RowGap;
                var row = new List<int>();
                for (int k = r % 2; k < 8; k += 2)
                {
                    row.Add(_pegs.Count);
                    _pegs.Add(new Vector2((float)(k * W / 7.0), (float)v));
                }
                _rows.Add((v, row));
            }
            return _pegs;
        }

        /// <summary>pegdrop.gd:222 _rows_c: [row v, peg indices] (built by Pegs()).</summary>
        public static List<(double V, List<int> Pegs)> PegRows()
        {
            Pegs();
            return _rows;
        }

        /// <summary>pegdrop.gd:244-245 _lcg: (s * 1103515245 + 12345) &amp; 0x7fffffff in 64-bit (wrapping) ints.</summary>
        public static long Lcg(long s)
        {
            return unchecked((s * 1103515245L) + 12345L) & 0x7fffffff;
        }

        /// <summary>pegdrop.gd:248-249 lu_to_u.</summary>
        public static double LuToU(int lu)
        {
            return BallR + 0.02 + (double)lu / 1023.0 * (W - 2.0 * BallR - 0.04);
        }

        /// <summary>pegdrop.gd:252-253 u_to_lu.</summary>
        public static int UToLu(double u)
        {
            return (int)GdMath.ClampI((long)GdMath.Round((u - BallR - 0.02) / (W - 2.0 * BallR - 0.04) * 1023.0), 0, 1023);
        }

        /// <summary>pegdrop.gd:368-369 bin_of: the launch cache's start bin.</summary>
        public static int BinOf(int lu)
        {
            return (int)GdMath.ClampI((long)lu * Bins / 1024, 0, Bins - 1);
        }

        /// <summary>pegdrop.gd:259-357 sim: one ball dropped in at lu, sideways speed lv, rattle seed; simulated at 120 Hz
        /// until it has rolled about in a slot for SETTLE s (or MAX_T).</summary>
        public static PegdropSim Sim(int lu, int lv, int seedV, bool wantPath = true)
        {
            var pl = Pegs();
            double u = LuToU(lu);
            double v = EntryV;
            double vu = (lv / 255.0 - 0.5) * 1.2;
            double vv = 0.0;
            long rs = (long)seedV + 11;
            var path = new List<Vector2>();
            var hits = new List<float>();
            double t = 0.0;
            double slow = 0.0;
            double inSlot = 0.0;
            int n = 0;
            double rr = BallR + PegR;
            double rd = BallR + DivR;
            double lastHit = -1.0;
            while (t < MaxT)
            {
                vv -= G * SimDt;
                u += vu * SimDt;
                v += vv * SimDt;
                if (u < BallR)
                {
                    u = BallR;
                    vu = Math.Abs(vu) * 0.55;
                }
                else if (u > W - BallR)
                {
                    u = W - BallR;
                    vu = -Math.Abs(vu) * 0.55;
                }
                if (v < BallR)   // the slot floor
                {
                    v = BallR;
                    if (vv < 0.0)
                        vv = -vv * 0.3;
                    vu *= 0.9;
                }
                long ri = GdMath.RoundI((RowTop - v) / RowGap);   // (rows are further apart than a ball: one row at most)
                if (ri >= 0 && ri < Rows && Math.Abs(RowTop - ri * RowGap - v) < rr)
                {
                    foreach (int k in _rows[(int)ri].Pegs)
                    {
                        Vector2 p = pl[k];
                        double dx = u - p.X;
                        if (Math.Abs(dx) >= rr)
                            continue;
                        double dy = v - p.Y;
                        double d2 = dx * dx + dy * dy;
                        if (d2 >= rr * rr || d2 < 1e-10)
                            continue;
                        double d = Math.Sqrt(d2);
                        double nx = dx / d;
                        double ny = dy / d;
                        u = p.X + nx * rr;
                        v = p.Y + ny * rr;
                        double vn = vu * nx + vv * ny;
                        if (vn < 0.0)
                        {
                            vu -= (1.0 + Rest) * vn * nx;
                            vv -= (1.0 + Rest) * vn * ny;
                            vu *= 0.9;
                            vv *= 0.9;
                            rs = Lcg(rs);
                            vu += ((rs % 1000) / 1000.0 - 0.5) * 0.9;
                            if (vn < -0.6 && t - lastHit > 0.12)
                            {
                                lastHit = t;
                                hits.Add((float)t);
                            }
                        }
                    }
                }
                if (v < SlotH + BallR)   // the slot dividers (segments, round tops)
                {
                    for (int k = 1; k < 7; k++)
                    {
                        double du = u - k * W / 7.0;
                        if (Math.Abs(du) >= rd)
                            continue;
                        double dv = v - Math.Min(v, SlotH);
                        double d2 = du * du + dv * dv;
                        if (d2 >= rd * rd || d2 < 1e-10)
                            continue;
                        double d = Math.Sqrt(d2);
                        double nx = du / d;
                        double ny = dv / d;
                        u = k * W / 7.0 + nx * rd;
                        v = Math.Min(v, SlotH) + ny * rd;
                        double vn = vu * nx + vv * ny;
                        if (vn < 0.0)
                        {
                            vu -= (1.0 + Rest) * vn * nx;
                            vv -= (1.0 + Rest) * vn * ny;
                            if (Math.Abs(nx) < 0.3)   // (balanced on a divider top: roll off)
                            {
                                rs = Lcg(rs);
                                vu += rs % 2 == 0 ? 0.6 : -0.6;
                            }
                        }
                    }
                }
                t += SimDt;
                n += 1;
                if (wantPath && n % Sample == 0)
                    path.Add(new Vector2((float)u, (float)v));
                if (v < SlotH - 0.1)
                {
                    inSlot += SimDt;
                    if (inSlot > Settle)
                        break;
                }
                if (vu * vu + vv * vv < 0.01 && v > SlotH + 0.2)
                {
                    slow += SimDt;
                    if (slow > 0.4)   // resting on a peg somehow: a nudge (never stuck)
                    {
                        slow = 0.0;
                        rs = Lcg(rs);
                        vu = rs % 2 == 0 ? 0.8 : -0.8;
                    }
                }
                else
                {
                    slow = 0.0;
                }
            }
            if (wantPath)
                path.Add(new Vector2((float)u, (float)v));
            var result = new PegdropSim
            {
                Slot = SlotOf(u),
                T = t,
                Path = path,
                Hits = hits,
                End = new Vector2((float)u, (float)v),
            };
            return result;
        }

        /// <summary>pegdrop.gd:360-361 pack: one ball as one int (slot, lane, lu, lv, seed, age in 1/20 s, 0..31).</summary>
        public static long Pack(int slot, int lane, int lu, int lv, int seedV, double age)
        {
            return (long)slot | ((long)lane << 3) | ((long)lu << 5) | ((long)lv << 15) | ((long)seedV << 23) | (GdMath.ClampI((long)(age * 20.0), 0, 31) << 39);
        }

        /// <summary>pegdrop.gd:364-365 unpack: [slot, lane, lu, lv, seed, age].</summary>
        public static List<object> Unpack(long code)
        {
            return new List<object>
            {
                code & 7,
                (code >> 3) & 3,
                (code >> 5) & 1023,
                (code >> 15) & 255,
                (code >> 23) & 65535,
                (double)((code >> 39) & 31) / 20.0,
            };
        }
    }
}