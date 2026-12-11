using System;
using System.Numerics;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's layout and the yard games' numbers: scripts/lobby/yard.gd:14-58 (where every toy area sits),
    /// courts.gd:5-11, throws.gd:9-14 and toys.gd:13-34. The rules are <see cref="CourtRules"/>,
    /// <see cref="ThrowRules"/> and <see cref="ToyRules"/>. Golden: port/golden/yard_games
    /// (tools/port_export/yard_games.gd).
    /// </summary>
    public static class YardGames
    {
        // yard.gd
        public const float X0 = -32.0f;
        public const float X1 = 32.0f;
        public const float Z0 = -20.0f;
        public const float Z1 = 28.0f;
        public static readonly Vector3 Center = new Vector3((X0 + X1) * 0.5f, 0, (Z0 + Z1) * 0.5f);
        public static readonly Vector3 Size = new Vector3(X1 - X0, 0, Z1 - Z0);
        public static readonly Vector3 Rack = new Vector3(8, 0, -4);
        public const double BenchH = 0.85;
        public static readonly Vector3 BalloonPost = new Vector3(12.8f, 0, -3.8f);
        public static readonly Vector3 Tramp = new Vector3(10, 0, 9);
        public const double TrampR = 1.5;
        public const double TrampTop = 0.6;
        public static readonly Vector3 Garage = new Vector3(-23, 0, 24.6f);
        public const double GarageW = 15.0;
        public const double GarageD = 6.0;
        public static readonly double[] BayX = { -29.0, -27.0, -25.0, -23.0, -21.0, -19.0, -17.0 };
        public static readonly Vector3 Track = new Vector3(-23, 0, 8);
        public static readonly Vector2 TrackSize = new Vector2(16, 19);
        public static readonly Vector3 Island = new Vector3(9, 0.7f, 4);
        public static readonly Vector3 Court = new Vector3(23, 0, -13);
        public static readonly Vector2 CourtSize = new Vector2(13, 12.5f);
        public static readonly Vector3 Hoop = new Vector3(23, 2.9f, -18.4f);
        public const double RimR = 0.5;
        public const double BackboardZ = -18.95;
        public const double LaneX = 28.0;
        public const double LaneW = 2.0;
        public const double FoulZ = 20.0;
        public const double LaneEndZ = 6.2;
        public const double BackstopZ = 5.0;
        public const double PinZ = 8.2;
        public const double PinGap = 0.46;
        public static readonly Vector3 BallHome = new Vector3(30.2f, 0.62f, 21.5f);
        public const double ThrowLineZ = -6.0;
        public static readonly Vector3 HoleBoard = new Vector3(-27.0f, 0, -13.0f);
        public static readonly Vector2 BoardSize = new Vector2(1.3f, 2.2f);
        public const double BoardH = 0.3;
        public static readonly Vector3 Hole = new Vector3(-27.0f, 0, -13.6f);
        public const double HoleW = 0.42;
        public static readonly Vector3 CanPlank = new Vector3(-20.0f, 1.0f, -13.0f);
        public const int CanN = 5;

        // courts.gd
        public const double BallR = 0.19;
        public const double StreakResetY = 0.4;
        public const double BallIdle = 8.0;
        public const double BowlSettle = 2.2;
        public const double BowlMaxRoll = 8.0;
        public const double PinH = 0.56;
        public const double PinR = 0.11;

        // throws.gd
        public const int HolePts = 3;
        public const int BoardPts = 1;
        public const int WinPts = 21;
        public const double BagBack = 2.0;
        public const double CanReset = 2.5;
        public const double CanIdle = 8.0;

        // toys.gd
        public const double VehFlipT = 3.0;
        public const double VehAbandon = 25.0;
        public const double RackIdle = 15.0;
        public const double BalloonIdle = 4.0;
        public const double BalloonAway = 3.5;
        public const double RespawnT = 3.0;
        public const double MaxH = 8.0;
        public static readonly double[] Rise = { 0.0, 1.0, 1.8, 2.6 };
        public const int MaxBalloons = 3;
        public const double FallV = 2.5;
        public const int PaintMax = 25;
        public const double PaintCd = 0.16;
        public const double PaintRefill = 12.0;
        public const double RpgCd = 2.5;
        public const double RocketSpeed = 15.0;
        public const double RocketLife = 3.0;
        public const double BlastR = 5.0;
        public const double BlowerLen = 6.5;
        public const double BlowerDeg = 32.0;
        public const double TrampV = 9.5;
        public static readonly Vector3 Pool = new Vector3(-11, 0, -1);
        public const double PoolR = 1.6;
    }
}
