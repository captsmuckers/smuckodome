using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's throw games, server side (scripts/lobby/throws.gd): beanbags thrown from one line at the
    /// CORNHOLE board (hole 3, board 1, first to 21: a personal tally) and five TIN CANS on a plank (all down: a
    /// moment, then they stand back up).
    /// </summary>
    public sealed class ThrowRules
    {
        readonly IYardWorld _w;

        public readonly List<int> Bags = new List<int>();
        public readonly GdDict<int, Vector3> Homes = new GdDict<int, Vector3>();
        public readonly GdDict<int, int> HeldBy = new GdDict<int, int>();
        public sealed class Throw
        {
            public int By;
            public double T;
            public int Cans;
        }
        /// <summary>_thrown: bag eid -&gt; {by, t, cans}.</summary>
        public readonly GdDict<int, Throw> Thrown = new GdDict<int, Throw>();
        public readonly GdDict<int, double> Back = new GdDict<int, double>();
        public readonly GdDict<int, double> Idle = new GdDict<int, double>();
        /// <summary>pid -&gt; cornhole points toward 21.</summary>
        public readonly GdDict<int, int> Points = new GdDict<int, int>();
        public int Holes;
        public int OnBoardN;
        public int Wins;
        public readonly List<int> Cans = new List<int>();
        public readonly List<Vector3> CanSpots = new List<Vector3>();
        public double CanT;
        /// <summary>seconds since every can went down (-1 = not all down).</summary>
        public double AllDown = -1.0;
        public int LastBy;
        public double LastT = 99.0;
        public int Clears;
        public int CanResets;
        public double SyncT;
        /// <summary>_sent: pid -&gt; the last {"pts"} sent.</summary>
        public readonly GdDict<int, int> Sent = new GdDict<int, int>();

        public ThrowRules(IYardWorld w) { _w = w; }

        /// <summary>throws.gd:47-58 server_start: four beanbags, five cans.</summary>
        public void ServerStart() => throw new NotImplementedException();

        /// <summary>throws.gd:67-71 tick.</summary>
        public void Tick(double dt) => throw new NotImplementedException();

        /// <summary>throws.gd:76-84 _home.</summary>
        public void Home(int id) => throw new NotImplementedException();

        /// <summary>throws.gd:87-122 _tick_bags.</summary>
        public void TickBags(double dt) => throw new NotImplementedException();

        /// <summary>throws.gd:125-127 _on_board.</summary>
        public static bool OnBoard(Vector3 p) => throw new NotImplementedException();

        /// <summary>throws.gd:130-156 _landed.</summary>
        public void Landed(int by, Vector3 pos, bool inHole, int cansBefore) => throw new NotImplementedException();

        /// <summary>throws.gd:161-163 _can_down (e null = down).</summary>
        public static bool CanDown(YardBody? e, Vector3 spot) => throw new NotImplementedException();

        /// <summary>throws.gd:166-171 _cans_down.</summary>
        public int CansDown() => throw new NotImplementedException();

        /// <summary>throws.gd:174-194 _tick_cans.</summary>
        public void TickCans(double dt) => throw new NotImplementedException();

        /// <summary>throws.gd:197-207 _reset_cans.</summary>
        public void ResetCans() => throw new NotImplementedException();

        /// <summary>throws.gd:212-221 _sync: {"pts"} to each player when it changed (every 0.3 s).</summary>
        public void Sync(double dt) => throw new NotImplementedException();

        /// <summary>throws.gd:229-235 prompt: the CORNHOLE tally while you hold a beanbag at the throw games.
        /// mePts: the last _c_me "pts" (null = none yet).</summary>
        public static string Prompt(string heldToy, Vector3 pos, long? mePts) => throw new NotImplementedException();
    }
}
