using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>pachinko.gd:259-338 what sim() returns.</summary>
    public sealed class PachinkoSim
    {
        /// <summary>"out", "tulip" or "start".</summary>
        public string Pocket = "out";
        /// <summary>Seconds from the top to the pocket.</summary>
        public double T;
        /// <summary>A point every SAMPLE sim steps (30 a second), plus the end (only when wantPath).</summary>
        public List<Vector2> Path = new List<Vector2>();
        public Vector2 End;
    }

    /// <summary>
    /// scripts/lobby/casino/pachinko.gd: the pachinko cabinets, the rules only (card L1-39 pachinko). Each ball costs
    /// one chip; the server deals its pocket (drop) and pays TULIP_PAY for a tulip, FEVER_PAY for a catch in FEVER;
    /// the START pocket starts FEVER. The ball path is a deterministic sim every peer runs (sim, pins, _lcg).
    /// Left out: the launch cache (_warm_one, _launch_for, _cache_ready: which simulated path is shown for the dealt
    /// pocket), ball_at (client drawing), cabinets, geometry, button parsing, networking.
    /// </summary>
    public static class PachinkoRules
    {
        /// <summary>pachinko.gd:15</summary>
        public const int N = 3;
        /// <summary>pachinko.gd:17 at the sweet spot.</summary>
        public const double PTulip = 0.185;
        /// <summary>pachinko.gd:18</summary>
        public const double PStart = 0.012;
        /// <summary>pachinko.gd:19 a catch in FEVER (tulips wide open).</summary>
        public const double PFever = 0.06;
        /// <summary>pachinko.gd:20</summary>
        public const int TulipPay = 5;
        /// <summary>pachinko.gd:21</summary>
        public const int FeverPay = 15;
        /// <summary>pachinko.gd:22</summary>
        public const double FeverTime = 15.0;
        /// <summary>pachinko.gd:23</summary>
        public const double Sweet = 0.68;
        /// <summary>pachinko.gd:24</summary>
        public const int TiltSlaps = 3;
        /// <summary>pachinko.gd:25</summary>
        public const double TiltTime = 10.0;
        /// <summary>pachinko.gd:26 the keypad: balls a FIRE loads.</summary>
        public const int BallsMax = 40;
        /// <summary>pachinko.gd:27</summary>
        public const int BallsStart = 10;
        /// <summary>pachinko.gd:28</summary>
        public const double PowerStep = 0.05;
        /// <summary>pachinko.gd:31 the plane the balls roll on.</summary>
        public const double BoardX = 0.37;
        /// <summary>pachinko.gd:32</summary>
        public const double BallR = 0.032;
        /// <summary>pachinko.gd:33</summary>
        public const double PinR = 0.011;
        /// <summary>pachinko.gd:34</summary>
        public const double WallU = 0.47;
        /// <summary>pachinko.gd:35</summary>
        public const double EntryV = 2.2;
        /// <summary>pachinko.gd:36</summary>
        public const double OutV = 0.7;
        /// <summary>pachinko.gd:37 the board leans back: gravity along it is gentle.</summary>
        public const double G = 3.0;
        /// <summary>pachinko.gd:38</summary>
        public const double Rest = 0.45;
        /// <summary>pachinko.gd:39</summary>
        public const double SimDt = 1.0 / 120.0;
        /// <summary>pachinko.gd:40 a path point every 4 sim steps (30 a second).</summary>
        public const int Sample = 4;
        /// <summary>pachinko.gd:41</summary>
        public const double MaxT = 8.0;
        /// <summary>pachinko.gd:42 up the rail and over the top (drawn, not simulated).</summary>
        public const double LaunchT = 0.4;
        /// <summary>pachinko.gd:43</summary>
        public const double CatchW = 0.034;
        /// <summary>pachinko.gd:44 (Godot Vector2: float32).</summary>
        public static readonly Vector2[] Tulips = { new Vector2(-0.27f, 1.0f), new Vector2(0.27f, 1.0f) };
        /// <summary>pachinko.gd:45</summary>
        public static readonly Vector2 Start = new Vector2(0.0f, 0.86f);
        /// <summary>pachinko.gd:46 launch-knob bins in the launch cache.</summary>
        public const int Bins = 10;
        /// <summary>pachinko.gd:47 POCKET_CODE: out 0, tulip 1, start 2, fever 1.</summary>
        public static int PocketCode(string pocket) => throw new NotImplementedException();

        /// <summary>pachinko.gd:201-203 knob: how good the knob setting is (1 at the sweet spot, 0.55..1).</summary>
        public static double Knob(double power)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:517-519 the "pp" / "pm" buttons: clampf(snappedf(power +- POWER_STEP, 0.01), 0.0, 1.0).</summary>
        public static double PowerAfter(double power, bool up)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:207-216 drop: where one ball ends up ("out", "tulip", "start"; "fever" = a catch in FEVER).
        /// One randf() per ball.</summary>
        public static string Drop(GodotRng rng, double power, bool fever)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:570-575 what a ball dealt this pocket pays back (chips; the ball cost one).</summary>
        public static int PayOf(string pocket)
        {
            throw new NotImplementedException();
        }

        static List<Vector2> _pins = new List<Vector2>();
        static List<(double V, List<int> Pins)> _rows = new List<(double V, List<int> Pins)>();
        static List<int> _guards = new List<int>();

        /// <summary>pachinko.gd:226-245 pins: 13 staggered rows of brass pins (the pocket mouths left open), then two
        /// petals beside every pocket. Built once (cached, like the GDScript statics).</summary>
        public static List<Vector2> Pins()
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:220 _rows_c: [row v, pin indices] (built by Pins()).</summary>
        public static List<(double V, List<int> Pins)> PinRows()
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:221 _guards_c: the pocket petals' pin indices (built by Pins()).</summary>
        public static List<int> Guards()
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:252-253 _lcg: (s * 1103515245 + 12345) &amp; 0x7fffffff in 64-bit (wrapping) ints.</summary>
        public static long Lcg(long s)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:259-338 sim: one ball launched at lu (0..1023 across), lv (0..255 sideways), seed
        /// (0..65535 for the rattles), simulated at 120 Hz until a pocket, the out hole or MAX_T.</summary>
        public static PachinkoSim Sim(int lu, int lv, int seedV, bool wantPath = true)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:341-342 pack: one ball as one int (cabinet, pocket, lu, lv, seed, age in 1/20 s, 0..31).</summary>
        public static long Pack(int cab, int pocket, int lu, int lv, int seedV, double age)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:345-346 unpack: [cab, pocket, lu, lv, seed, age].</summary>
        public static List<object> Unpack(long code)
        {
            throw new NotImplementedException();
        }

        /// <summary>pachinko.gd:658-674 nudge's tilt rule on the cabinet's owner: keep the slaps of the last 10 s, add
        /// <paramref name="now"/>; TILT_SLAPS of them = TILT (the slap list empties; the caller sets tilt = TILT_TIME,
        /// fever = 0.0, queue = 0). Returns true on a tilt.</summary>
        public static bool Nudge(List<double> slaps, double now)
        {
            throw new NotImplementedException();
        }
    }
}
