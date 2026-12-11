using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>One pest on the server (line_tower_wars.gd:1170 creeps[id]: the dictionary keys as fields).</summary>
    public sealed class LtwPest
    {
        public int Id;
        public int Lane;
        public int K;           // its CREEPS kind
        public double X;        // lane-local position
        public double Z;
        public double Hp;
        public double Max;
        public double Slow;
        public double SlowT;
        public int From;        // the sending yard (-1 = rush hour)
        public double Hop;
        public double Imm;      // bounce immunity left
        public double Dot;
        public double DotT;
        public int DotBy;
        public double Amp;
        public double AmpT;
        public double StunT;
        public double StunImm;
    }

    /// <summary>One gadget in a yard (L.towers[c]). Bt = null when the dictionary has no "bt" key.</summary>
    public sealed class LtwTower
    {
        public int K;
        public double Cd;
        public double? Bt;      // build / upgrade work left ("bt"; > 0 = busy)
    }

    /// <summary>One yard on the server (line_tower_wars.gd:661-671 _new_lane: the keys the ported rules use).</summary>
    public sealed class LtwLane
    {
        public int I;
        public long Pid;
        public string Name = "";
        public double Gold;
        public double Inc;
        public bool Alive = true;
        public byte[] Kinds = new byte[LtwGrid.Cols * LtwGrid.Rows];
        public byte[] Lvls = new byte[LtwGrid.Cols * LtwGrid.Rows];
        public float[] Dist = new float[LtwGrid.Cols * LtwGrid.Rows];
        public GdDict<int, LtwTower> Towers = new GdDict<int, LtwTower>();
        public GdDict<int, Vector2> Aura = new GdDict<int, Vector2>();   // cell -> (damage x, cooldown x)
        public long Tgold;
        public List<long> Stock = new List<long>();                       // per CREEPS kind
        public List<double> StT = new List<double>();                     // per CREEPS kind: refill timer
        public double Threat;
        public List<(int K, int From)> Queue = new List<(int K, int From)>();   // [k, sender] at the gate
    }

    /// <summary>The server-side match state the econ rules read and write (line_tower_wars.gd:166-185).</summary>
    public sealed class LtwMatch
    {
        public List<LtwLane> Lanes = new List<LtwLane>();
        public int NLanes;
        public double Clock;
        public GdDict<long, long> SentGold = new GdDict<long, long>();   // pid -> gold sent (awards)
        public long[] TierSent = new long[3];                             // sends per tier
    }
}
