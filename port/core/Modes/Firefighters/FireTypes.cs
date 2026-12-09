using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Firefighters
{
    /// <summary>A player as FIRE WARS sees it: team, position, mass.</summary>
    public sealed class FfBody
    {
        public int Pid;
        public int Team;
        public Vector3 Pos;
        public double Mass = 1.0;
    }

    /// <summary>Teams (mode.gd teams: pid -&gt; team) and the bodies in players() order.</summary>
    public sealed class FfRoster
    {
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public GdDict<int, FfBody> Bodies = new GdDict<int, FfBody>();
    }

    /// <summary>A puddle of fire (ground_fires[eid]): life left, who lit it, where its entity is (Alive false = the
    /// entity is gone).</summary>
    public sealed class FfGroundFire
    {
        public double T;
        public int By;
        public Vector3 Pos;
        public bool Alive = true;
    }

    /// <summary>One engine call, in order. Kind: "say" (Text, Big), "spawn" (A = eid, Text = name: "" a puddle of
    /// fire at V, "Molotov" thrown from V with velocity V2; B = the molotov's team), "despawn" (A = eid), "imp" (A =
    /// pid, V), "knock" (A = pid, X).</summary>
    public sealed record FfCall(string Kind, int A = 0, int B = 0, Vector3 V = default, Vector3 V2 = default, double X = 0.0,
        string Text = "", bool Big = false);

    /// <summary>The mode's server state (firefighters.gd:41-92: the fire side; tools, hoses, cats and the client left
    /// out). Fire / Soot / Igniter / SpreadT are [team][room]. TimeLeft is mode.gd's match clock.</summary>
    public sealed class FfState
    {
        public double[][] Fire = { new double[6], new double[6] };
        public double[][] Soot = { new double[6], new double[6] };
        public int[][] Igniter = { new int[6], new int[6] };
        public double[][] SpreadT = { new double[6], new double[6] };
        public double[] Hp = { FireRules.HpMax, FireRules.HpMax };
        public GdDict<int, FfGroundFire> GroundFires = new GdDict<int, FfGroundFire>();
        public int Burned = -1;
        public double T;
        public double TimeLeft = FireRules.RoundTime;
        public GdDict<int, double> Soak = new GdDict<int, double>();
        public GdDict<int, double> BurnCd = new GdDict<int, double>();
        public double NeighborT = 10.0;
        public bool NeighborTold;
        public GdDict<string, bool> Told = new GdDict<string, bool>();
        public GdDict<int, double> Arson = new GdDict<int, double>();
        public GdDict<int, long> PutOut = new GdDict<int, long>();
        public GdDict<int, long> Torched = new GdDict<int, long>();
        public GdDict<int, long> OwnGoals = new GdDict<int, long>();
        public int[] Hits = { 0, 0 };
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<FfCall> Log = new List<FfCall>();

        public FfState()
        {
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < 6; i++)
                    SpreadT[t][i] = FireRules.SpreadT0;
        }
    }
}
