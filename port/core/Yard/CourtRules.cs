using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's courts, server side (scripts/lobby/courts.gd): the basketball half-court (make detector, SWISH,
    /// personal streaks, the best streak on a board) and the 6-pin bowling lane (pins reset by themselves, STRIKE /
    /// SPARE, the fallen pins swept onto a rack for the second ball). The engine side keeps the bodies in
    /// <see cref="IYardWorld"/> and calls <see cref="Tick"/> every physics tick.
    /// </summary>
    public sealed class CourtRules
    {
        readonly IYardWorld _w;

        public readonly List<int> Balls = new List<int>();
        public readonly List<Vector3> BallHome = new List<Vector3>();
        /// <summary>_shot: ball eid -&gt; who shot it (a shot in the air).</summary>
        public readonly GdDict<int, int> Shot = new GdDict<int, int>();
        public readonly GdDict<int, double> PrevY = new GdDict<int, double>();
        public readonly GdDict<int, int> HeldBy = new GdDict<int, int>();
        public readonly GdDict<int, double> BallIdleT = new GdDict<int, double>();
        /// <summary>pid -&gt; makes in a row.</summary>
        public readonly GdDict<int, int> Streak = new GdDict<int, int>();
        /// <summary>best: [n, name].</summary>
        public int BestN;
        public string BestName = "";
        public int Makes;
        public int Swishes;

        public readonly List<int> Pins = new List<int>();
        public readonly List<Vector3> PinSpots = new List<Vector3>();
        public int BowlBall;
        /// <summary>"ready", "rolling", "settle".</summary>
        public string BowlState = "ready";
        public double BowlT;
        public int BowlRoll;
        public int Bowler;
        public double KnockT;
        /// <summary>bowl_log: [what, pins down] per roll (labs).</summary>
        public readonly List<(string What, int Down)> BowlLog = new List<(string, int)>();
        public int Resets;
        public double BoardT;
        public string HoopText = "BEST STREAK\n-";
        public string LaneText = "LAST ROLL\n-";

        public CourtRules(IYardWorld w) { _w = w; }

        /// <summary>courts.gd:60-71 server_start: two basketballs, six pins, the bowling ball.</summary>
        public void ServerStart() => throw new NotImplementedException();

        /// <summary>courts.gd:93-99 tick.</summary>
        public void Tick(double dt) => throw new NotImplementedException();

        /// <summary>courts.gd:104-146 _tick_hoop.</summary>
        public void TickHoop(double dt) => throw new NotImplementedException();

        /// <summary>courts.gd:149-151 _on_court.</summary>
        public static bool OnCourt(Vector3 p) => throw new NotImplementedException();

        /// <summary>courts.gd:154-174 _score.</summary>
        public void Score(int by, bool swish) => throw new NotImplementedException();

        /// <summary>courts.gd:179-181 _pin_down (e null = down).</summary>
        public static bool PinDown(YardBody? e, Vector3 spot) => throw new NotImplementedException();

        /// <summary>courts.gd:184-224 _tick_lane.</summary>
        public void TickLane(double dt) => throw new NotImplementedException();

        /// <summary>courts.gd:227-272 _count.</summary>
        public void Count() => throw new NotImplementedException();

        /// <summary>courts.gd:275-287 _reset_pins.</summary>
        public void ResetPins(bool quiet) => throw new NotImplementedException();

        /// <summary>courts.gd:290-294 _ball_back.</summary>
        public void BallBack(YardBody ball) => throw new NotImplementedException();

        /// <summary>courts.gd:300-307 prompt, for the toy in your hands ("" = nothing).</summary>
        public static string Prompt(string heldToy) => throw new NotImplementedException();
    }
}
