using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.PatioPanic
{
    /// <summary>A player body as the patio rules see it (game.players_by_peer[pid]). Godot space. Vel is read and
    /// written (the bump glide), Knocked is cleared by a bump, Eliminated set on the way to the lounge.</summary>
    public sealed class PpBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 Facing;
        public double Knocked;
        public bool Eliminated;
        public double SlapCd;
    }

    /// <summary>everyone() (round_mode, in order), the bodies (players_by_peer order = players()), the roster names
    /// (Net.players[pid].name).</summary>
    public sealed class PpRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, PpBody> Bodies = new GdDict<int, PpBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>One engine call, in order. Kind: "respawn" (A = pid, V), "say" (Text, Big), "sfx" (the creak's pitch
    /// in X: game.sfx("creak", (0, 0.3, 0), 1.6, X)), "flags" (A = colour shown on the 4 corner flags, -1 = idle:
    /// _set_flags), "reskin" (A = board, B = colour, V = where: a new board entity), "imp" (A = pid, V = impulse per
    /// unit mass: apply_central_impulse(V * mass)), "end" (W = winners: end_round).</summary>
    public sealed record PpCall(string Kind, int A = 0, int B = 0, Vector3 V = default, double X = 0.0,
        string Text = "", bool Big = false, List<int>? W = null);

    /// <summary>The mode's server state (game.gd:93-129; entities and labs left out). Per board: TCol colour,
    /// TState (0 up, 1 shaking, 2 falling, 3 down, 4 rising), TT time in state, Lit = the board entity's net_flags
    /// (1 = blinking idle grey while it shakes; a reskinned board starts at 0).</summary>
    public sealed class PpState
    {
        public int Grid = 6;
        public List<int> TCol = new List<int>();
        public List<int> TState = new List<int>();
        public List<double> TT = new List<double>();
        public List<int> Lit = new List<int>();
        public int CallCol = -1;
        public string Cyc = "calm";
        public double CycT;
        public int Calls;
        public double Clock;
        public GdDict<int, bool> Out = new GdDict<int, bool>();
        public GdDict<int, double> Pending = new GdDict<int, double>();
        public List<int> FellNow = new List<int>();
        /// <summary>last_shove: victim -&gt; (shover, clock).</summary>
        public GdDict<int, (int Shover, double Clock)> LastShove = new GdDict<int, (int Shover, double Clock)>();
        public GdDict<int, double> ShovesIn = new GdDict<int, double>();
        public GdDict<int, long> Survived = new GdDict<int, long>();
        public GdDict<int, double> FirstIn = new GdDict<int, double>();
        /// <summary>_bumps: pid -&gt; (direction, seconds): a light bump gliding.</summary>
        public GdDict<int, (Vector3 Dir, double T)> Bumps = new GdDict<int, (Vector3 Dir, double T)>();
        public int PrevCall = -1;
        public double JudgeT = -1.0;
        public int Repeats;
        public int SqueezeMax;
        public int OtRounds;
        public int OtBoard = -1;
        public int Judged;
        public int CallsTotal;
        public int OutsTotal;
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<PpCall> Log = new List<PpCall>();
    }
}
