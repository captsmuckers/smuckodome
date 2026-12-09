using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.LawnChairs
{
    /// <summary>A lawn chair (a physics prop): position, basis columns (BX, BY, BZ), velocity, its state (1 = someone
    /// sits in it), grabbers, and Alive (false = it is gone: lost over the fence, freed; it stays in Chairs until a
    /// prune, like a freed object in a GDScript array).</summary>
    public sealed class LcChair
    {
        public int Eid;
        public Vector3 Pos;
        public Vector3 BX = new Vector3(1, 0, 0);
        public Vector3 BY = new Vector3(0, 1, 0);
        public Vector3 BZ = new Vector3(0, 0, 1);
        public Vector3 Vel;
        public Vector3 AngVel;
        public int State;
        public int Grabbers;
        public bool Alive = true;

        /// <summary>c.to_global(v): basis * v + origin (float).</summary>
        public Vector3 ToGlobal(Vector3 v) => BX * v.X + BY * v.Y + BZ * v.Z + Pos;
    }

    /// <summary>A player: position and velocity (sitting moves them onto the seat), eliminated, mass.</summary>
    public sealed class LcBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AngVel;
        public bool Eliminated;
        public double Mass = 1.0;
    }

    /// <summary>everyone() in order, the bodies (players_by_peer), roster names, and Net.players' keys in order (for
    /// _roster: humans who have not spawned yet).</summary>
    public sealed class LcRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, LcBody> Bodies = new GdDict<int, LcBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public List<int> NetPlayers = new List<int>();
    }

    /// <summary>One engine call, in order. Kind: "radio" (A = state: 0 off, 1 music, 2 hush, 3 SIT), "say" (Text, Big),
    /// "spawn" (A = eid, Text = "Radio" / "Chair" / "Biscuit" (the dog), V = position, V2 = velocity; a chair's yaw is in
    /// its basis), "despawn" (A = eid), "imp" (A = pid, V), "end" (W).</summary>
    public sealed record LcCall(string Kind, int A = 0, Vector3 V = default, Vector3 V2 = default, string Text = "",
        bool Big = false, List<int>? W = null);

    /// <summary>The mode's server state (game.gd:118-157; tugs, hecklers, the dog's run and the client left out).
    /// RoundPoints is the round machine's round_points (the caller passes its dictionary); Overtime / RoundN are the
    /// machine's too.</summary>
    public sealed class LcState
    {
        public int Radio;
        public List<LcChair> Chairs = new List<LcChair>();
        public List<int> Alive = new List<int>();
        public bool SmallMode;
        public int ChairsAtStop;
        public int OtRounds;
        /// <summary>seat_of: pid -&gt; chair.</summary>
        public GdDict<int, LcChair> SeatOf = new GdDict<int, LcChair>();
        /// <summary>sitter_of: chair eid -&gt; pid.</summary>
        public GdDict<int, int> SitterOf = new GdDict<int, int>();
        public string Stage = "pre";
        public double StageT;
        public int StopI;
        public int Fakes;
        public bool NextFake;
        public int CfgRound = 1;
        public List<int>? PendingWin;
        public string RevealText = "";
        public GdDict<int, double> HeldSince = new GdDict<int, double>();
        public GdDict<int, int> HolderOf = new GdDict<int, int>();
        public GdDict<int, List<double>> SlapLog = new GdDict<int, List<double>>();
        /// <summary>_sep: (pid, chair) pairs whose collision exception the engine drops once they are apart.</summary>
        public List<(int Pid, LcChair Chair)> Sep = new List<(int Pid, LcChair Chair)>();
        public double Now;
        public bool HandsOffSaid;
        public bool FirstOutDone;
        public int MusicId;
        public List<int> OutsLog = new List<int>();
        public GdDict<int, double> SitTime = new GdDict<int, double>();
        public int Nobody;
        public int DragReplays;
        public int Spared;
        public int Lobs;
        public double LobCd;
        /// <summary>The dog's eid (0 = none), its state, chair, timers, plan and runs.</summary>
        public int Dog;
        public string DogState = "";
        public int DogChair;
        public double DogT = -1.0;
        public double DogLife;
        public List<int> DogPlan = new List<int>();
        public int DogRuns;
        public GdDict<int, long> SeatedTotal = new GdDict<int, long>();
        public GdDict<int, long> Steals = new GdDict<int, long>();
        public GdDict<int, long> HeckleSteals = new GdDict<int, long>();
        public GdDict<int, long> FirstOut = new GdDict<int, long>();
        public GdDict<int, double> RoundPoints = new GdDict<int, double>();
        public bool Overtime;
        public int RoundN = 1;
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<LcCall> Log = new List<LcCall>();
    }
}
