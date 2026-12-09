using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.MowYourStripes
{
    /// <summary>A mower (a vehicle): position, velocity, basis z column (its forward is -BZ), whether someone drives
    /// it, and what the rules set: AngVel (a ram's spin), Locked (can't drive), ActionCd.</summary>
    public sealed class MwMower
    {
        public int Pid;
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AngVel;
        public Vector3 BZ = new Vector3(0, 0, 1);
        public bool Driver = true;
        public bool Locked;
        public double ActionCd;
    }

    /// <summary>A person: position, in a vehicle or not, benched.</summary>
    public sealed class MwBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public bool InVehicle;
        public bool Benched;
    }

    /// <summary>Teams (mode.gd teams / team_plan), bodies (players() order), roster names.</summary>
    public sealed class MwRoster
    {
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public GdDict<int, int> TeamPlan = new GdDict<int, int>();
        public GdDict<int, MwBody> Bodies = new GdDict<int, MwBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();

        /// <summary>mode.gd:623 team_of (writes into Teams).</summary>
        public int TeamOf(int pid) => TeamRules.TeamOf(Teams, TeamPlan, pid);

        /// <summary>mode.gd:520-525 team_ids</summary>
        public List<int> TeamIds(int t)
        {
            var o = new List<int>();
            foreach (var kv in Teams)
                if (kv.Value == t && Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }
    }

    /// <summary>One engine call, in order. Kind: "say" (Text, Big), "spawn" (A = eid, V: the sprinkler prop),
    /// "despawn" (A = eid).</summary>
    public sealed record MwCall(string Kind, int A = 0, Vector3 V = default, string Text = "", bool Big = false);

    /// <summary>The mode's server state (game.gd:101-142; entities, bots, labs and the client left out). Grid = one
    /// byte per lawn cell (0 grass; team + 1, + 4 for the cross-stripe shade). CreditT = when each cell last credited
    /// someone (float, like the PackedFloat32Array; null until the first credit). Sprinkler = its prop's eid (0 =
    /// none). DogPos = the dog's position (the engine poses it).</summary>
    public sealed class MwState
    {
        public byte[] Grid = new byte[MowRules.N];
        public int[] Counts = { 0, 0 };
        public GdDict<int, MwMower> Mowers = new GdDict<int, MwMower>();
        public GdDict<int, double> Stall = new GdDict<int, double>();
        public GdDict<int, double> Immune = new GdDict<int, double>();
        public List<Vector3> Gnomes = new List<Vector3>();
        public int Sprinkler;
        public bool HasDog = true;
        public double Clock;
        public bool Dirty = true;
        public GdDict<int, double> GnomeCd = new GdDict<int, double>();
        public string SprinkState = "off";
        public double SprinkT = MowRules.SprinkFirst;
        public Vector3 SprinkPos;
        public double SprinkOnT;
        public string DogState = "off";
        public double DogT = MowRules.DogFirst;
        public Vector3 DogFrom;
        public Vector3 DogTo;
        public double DogS;
        public List<int> DogHit = new List<int>();
        public Vector3 DogPos;
        public GdDict<int, long> CellsBy = new GdDict<int, long>();
        public float[]? CreditT;
        public GdDict<int, long> Rams = new GdDict<int, long>();
        public GdDict<int, long> StalledN = new GdDict<int, long>();
        public GdDict<int, long> GnomeHits = new GdDict<int, long>();
        public GdDict<int, long> DogHits = new GdDict<int, long>();
        public int Sprinkles;
        public int DogRuns;
        public int Regrown;
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<MwCall> Log = new List<MwCall>();
    }
}
