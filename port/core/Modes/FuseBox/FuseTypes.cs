using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.FuseBox
{
    /// <summary>game.gd:131 enum St: a panel's stage.</summary>
    public enum FbStage
    {
        Off = 0,
        Wait = 1,
        Turn = 2,
        Resolve = 3,
        Zap = 4,
    }

    /// <summary>One breaker panel (game.gd:136 panels[k]): on, switch count, the bad switch, which are flipped, whose
    /// turn, turn time left (T) and its full length (Tt, -1 = never set), stage and stage timer, the flipped lever,
    /// who flipped it, and the message on its card.</summary>
    public sealed class FbPanel
    {
        public bool On;
        public int N = 3;
        public int Bad;
        public List<bool> Flipped = new List<bool>();
        public int Pid;
        public double T;
        public double Tt = -1.0;
        public FbStage Stage;
        public double St;
        public int Lever = -1;
        public int By;
        public string Msg = "";
    }

    /// <summary>A player as the fuse box sees it: position (respawns move it), eliminated, facing, mass.</summary>
    public sealed class FbBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public bool Eliminated;
        public Vector3 Facing;
        public double Mass = 1.0;
    }

    /// <summary>everyone() in order, the bodies (players() order) and roster names.</summary>
    public sealed class FbRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, FbBody> Bodies = new GdDict<int, FbBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>The round machine's values the rules read (phase, round_left, overtime, round_n); EndRound sets
    /// Phase to "post".</summary>
    public sealed class FbMachine
    {
        public string Phase = "play";
        public double RoundLeft = 75.0;
        public bool Overtime;
        public int RoundN = 1;
    }

    /// <summary>One engine call, in order. Kind: "respawn" (A = pid, V; the body is moved there), "knock" (A = pid,
    /// X), "imp" (A = pid, V), "end" (W: end_round).</summary>
    public sealed record FbCall(string Kind, int A = 0, Vector3 V = default, double X = 0.0, List<int>? W = null);

    /// <summary>The mode's server state (game.gd:136-170; clients, bots' aim and labs left out).</summary>
    public sealed class FbState
    {
        public FbMachine M = new FbMachine();
        public List<FbPanel> Panels = new List<FbPanel>();
        public List<int> Queue = new List<int>();
        public GdDict<int, bool> Out = new GdDict<int, bool>();
        public GdDict<int, double> LastTurn = new GdDict<int, double>();
        public GdDict<int, double> Hold = new GdDict<int, double>();
        /// <summary>bot_think: pid -&gt; seconds a bot waits before clicking (drawn when its turn starts).</summary>
        public GdDict<int, double> BotThink = new GdDict<int, double>();
        public double Clock;
        public bool FirstZapDone;
        public GdDict<int, double> SafeFlips = new GdDict<int, double>();
        public GdDict<int, long> Fried = new GdDict<int, long>();
        public GdDict<int, long> FirstOut = new GdDict<int, long>();
        public GdDict<int, long> TooSlow = new GdDict<int, long>();
        public List<double> RoundLens = new List<double>();
        public int Turns;
        public int Fenced;
        public int Zaps;
        public GdDict<int, long> RoundSafe = new GdDict<int, long>();
        public List<int> ZappedTick = new List<int>();
        public int Doubles;
        public int OtRounds;
        public int Presses;
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<FbCall> Log = new List<FbCall>();
    }
}
