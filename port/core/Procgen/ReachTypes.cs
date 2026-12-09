using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// The limits Dictionary of scripts/procgen/reach.gd (safe() :102-118, route() :123-131, best() :136-170), typed.
    /// Field = key. Keys only some sets have are nullable: GDScript <c>L.has("long")</c> is <c>Long != null</c>,
    /// <c>L.get("hop_up", 0.0)</c> is <c>HopUp ?? 0.0</c>, <c>L.get("runup", [])</c> is <c>Runup</c> or empty,
    /// <c>L.has("off")</c> is <c>Off != null</c>. Tables are rows of two numbers <c>{x, y}</c>.
    /// </summary>
    public sealed class ReachLimits
    {
        public string Name = "";
        /// <summary>"step": rise onto a surface (jump + mantle).</summary>
        public double Step;
        public double MantleGap;
        /// <summary>"jump": [[rise up to, gap up to], ...] (rise ascending).</summary>
        public List<double[]> Jump = new List<double[]>();
        public double DropBonus;
        public double GrabNear;
        public double GrabUp;
        public double GrabFar;
        public double GrabFarUp;
        public double OffGap;
        public double OffUp;
        public double Hop;
        public double RimUp;
        public double RimGap;
        public double ClimbGoalGap;
        public double ClimbGoalDy;
        /// <summary>route(): "long" [[rise up to, gap up to], ...]; null in the other sets.</summary>
        public List<double[]>? Long;
        /// <summary>route(): "long_run"; null in the other sets.</summary>
        public double? LongRun;
        /// <summary>route() and best(): "hop_up"; null (= 0.0) in safe().</summary>
        public double? HopUp;
        /// <summary>best(): "runup" [[surface shorter than, gap factor]]; null in the other sets.</summary>
        public List<double[]>? Runup;
        /// <summary>best(): "off" [[rise over the climb's top, gap]]; null in the other sets.</summary>
        public List<double[]>? Off;
    }

    /// <summary>reach.gd:181-182 designed() "short" / "long" (Run only in "long").</summary>
    public sealed class ReachDesignedMove
    {
        public double Gap;
        public double Tol;
        public double Rise;
        public double Catch;
        /// <summary>"run": only the long jump has it.</summary>
        public double? Run;
    }

    /// <summary>reach.gd:183 designed() "lunge".</summary>
    public sealed class ReachDesignedLunge
    {
        public double Up;
        public double Side;
        public double Tol;
    }

    /// <summary>reach.gd:179-185 designed(): the three moves every generated link is built from, and the band.</summary>
    public sealed class ReachDesigned
    {
        public ReachDesignedMove Short = new ReachDesignedMove();
        public ReachDesignedMove Long = new ReachDesignedMove();
        public ReachDesignedLunge Lunge = new ReachDesignedLunge();
        /// <summary>"band": [from, to] (m): no two surfaces of the generated ways sit at a gap in here.</summary>
        public double[] Band = new double[2];
    }

    /// <summary>reach.gd:69-96 theory(): what the movement constants allow on paper. Field = key.</summary>
    public sealed class ReachTheory
    {
        public double Walk;
        public double Sprint;
        public double JumpRise;
        public double SprintRise;
        public double TapRise;
        public double StandReach;
        public double MantleMax;
        public double AirT;
        public double WalkGap;
        public double SprintGap;
        public double CatchOut;
        public double LungeRise;
        public double LungeReach;
        public double SideLeap;
        public double LeapOut;
        public double Climb;
        public double ClimbSprint;
    }

    /// <summary>A surface you stand on (reach.gd:4): {"r": Rect2 (x, z footprint of the top), "y": top, "y0": bottom}.</summary>
    public sealed class ReachSurface
    {
        public Rect2 R;
        public double Y;
        public double Y0;
    }

    /// <summary>A ladder / rope / holds (reach.gd:5): {"r": Rect2, "y0": bottom, "y1": top}.</summary>
    public sealed class ReachClimb
    {
        public Rect2 R;
        public double Y0;
        public double Y1;
    }

    /// <summary>An exit (hatch) (reach.gd:6): {"r": Rect2, "y": rim}.</summary>
    public sealed class ReachGoal
    {
        public Rect2 R;
        public double Y;
    }

    /// <summary>One link of build()'s "adj" (reach.gd:262): [to, kind, move, d]; D = the gap (edge to edge) of the link.</summary>
    public sealed class ReachEdge
    {
        public int To;
        public string Kind = "";
        public string Move = "";
        public double D;

        public ReachEdge() { }
        public ReachEdge(int to, string kind, string move, double d) { To = to; Kind = kind; Move = move; D = d; }
    }

    /// <summary>build()'s result (reach.gd:262-265, 359): nodes are surfaces 0..S-1, climbs S..S+C-1, goals after.</summary>
    public sealed class ReachGraph
    {
        /// <summary>"adj": the links out of each node, in the order build() appended them.</summary>
        public List<List<ReachEdge>> Adj = new List<List<ReachEdge>>();
        /// <summary>"lvl": the height each node stands for (surface top, climb top, goal rim).</summary>
        public List<double> Lvl = new List<double>();
        /// <summary>"lo": surface top, climb bottom, goal rim.</summary>
        public List<double> Lo = new List<double>();
        /// <summary>"pos": surface / climb top centre, goal centre (Godot space, float32 like the Vector3).</summary>
        public List<Vector3> Pos = new List<Vector3>();
        public int S;
        public int C;
        public int G;
    }

    /// <summary>search()'s result (reach.gd:393): "dist" (moves or -1), "prev" (node or -1), "how" (link kind or "").</summary>
    public sealed class ReachSearch
    {
        public List<int> Dist = new List<int>();
        public List<int> Prev = new List<int>();
        public List<string> How = new List<string>();
    }

    /// <summary>fastest()'s result (reach.gd:504): {"t", "nodes", "moves", "goal"}; fastest() returns null for GDScript's {}.</summary>
    public sealed class ReachRoute
    {
        public double T;
        public List<int> Nodes = new List<int>();
        public List<string> Moves = new List<string>();
        public int Goal;
    }
}
