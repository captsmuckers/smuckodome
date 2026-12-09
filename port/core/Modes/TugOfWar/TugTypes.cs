using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.TugOfWar
{
    /// <summary>A player as the tug rules see it: team (teams[pid]; also p.team), position, mass (for the rope
    /// impulses) and the rope segment they hold (_held_rope: -1 = none).</summary>
    public sealed class TgBody
    {
        public int Pid;
        public int Team;
        public Vector3 Pos;
        public double Mass = 1.0;
        public int HeldSeg = -1;
    }

    /// <summary>The rope as it lies this tick: each segment's position and mass (rope[i] in order; the flag is
    /// segment FLAG_IDX). The segments themselves are engine entities.</summary>
    public sealed class TgRope
    {
        public List<Vector3> Pos = new List<Vector3>();
        public List<double> Mass = new List<double>();
    }

    /// <summary>A taped rope: _tape[t] = {"seg", "anchor", "hp"}. Anchor = the stump's team.</summary>
    public sealed class TgTape
    {
        public int Seg;
        public int Anchor;
        public int Hp;
    }

    /// <summary>One engine call, in order. Kind: "say" (Text, Big: game.announce), "respawn" (A = pid, V),
    /// "freeze" (Big = on: _freeze_round), "rope" (_make_rope: rebuild the rope, untape everything),
    /// "imp" (A = segment index (B = 0) or pid (B = 1), X = the x impulse: apply_central_impulse((X, 0, 0))),
    /// "tape" (A = segment, B = the anchor stump's team, C = by: game.tape), "untape" (A = segment, C = by: game.untape).</summary>
    public sealed record TgCall(string Kind, int A = 0, int B = 0, int C = 0, Vector3 V = default, double X = 0.0,
        string Text = "", bool Big = false);

    /// <summary>The mode's server state (tug_of_war.gd:41-71; entities, the mallet and labs left out).</summary>
    public sealed class TgState
    {
        public int[] Points = { 0, 0 };
        public int RoundN = 1;
        public double Pause;
        public GdDict<int, int> PrevB = new GdDict<int, int>();
        /// <summary>_heaved: pid -&gt; beat index of their last heave.</summary>
        public GdDict<int, long> Heaved = new GdDict<int, long>();
        /// <summary>_crew: team -&gt; {beat index: {pid: weight}}.</summary>
        public GdDict<long, GdDict<int, double>>[] Crew = { new GdDict<long, GdDict<int, double>>(), new GdDict<long, GdDict<int, double>>() };
        public string[] CrewLast = { "", "" };
        public double[] CrewAnn = { 0.0, 0.0 };
        public GdDict<int, long> Beats = new GdDict<int, long>();
        public GdDict<int, long> Crews = new GdDict<int, long>();
        public GdDict<int, long> Rips = new GdDict<int, long>();
        public TgTape?[] Tape = { null, null };
        public double RoundLeft = TugRules.RoundTime;
        public double RoundTimeSetting = TugRules.RoundTime;
        public int WinsNeeded = 2;
        public double Countdown = TugRules.Countdown;
        public int[] RoundBeats = { 0, 0 };
        /// <summary>_yanks: [signed power, time left].</summary>
        public List<(double Power, double Left)> Yanks = new List<(double Power, double Left)>();
        public double Clock;
        public int Winner = -1;
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<TgCall> Log = new List<TgCall>();
    }
}
