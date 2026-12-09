using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.YardSale
{
    /// <summary>An item for sale (a physics prop): its kind, names and price (prop data "kind", "base", "name",
    /// "value"), health, mass, what physics says now (Pos, Vel, Dead = it broke), and its metas: "bank" (whose blanket
    /// it counts for), "raided_from" (0 = none), "snatch_until" (-1 = none), "nograb". Yaw = how it was set down.</summary>
    public sealed class YsItem
    {
        public int Eid;
        public string Kind = "";
        public string Base = "";
        public string Name = "";
        public long Value;
        public double Health = 1.0;
        public double Mass;
        public Vector3 Pos;
        public Vector3 Vel;
        public double Yaw;
        public bool Dead;
        public int Bank;
        public int RaidedFrom;
        public double SnatchUntil = -1.0;
        public bool NoGrab;
    }

    /// <summary>A player as the yard rules see it. Grab = eid of the item in their hands (0 = none); GrabTime = how
    /// long they have held it (player.gd grab_time); GrabLock set when a snatch makes them let go.</summary>
    public sealed class YsBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public double Knocked;
        public double Mass = 1.0;
        public int Grab;
        public double GrabTime;
        public bool GrabLock;
    }

    /// <summary>Bargain Barb (an NPC prop): physics gives Pos, Vel, Yaw (global_basis euler y) and Grabbers (-1 = the
    /// meta is not set); the rules set AngVel and State (1 = shopping for a target).</summary>
    public sealed class YsBarb
    {
        public int Eid;
        public Vector3 Pos;
        public Vector3 Vel;
        public double Mass = 45.0;
        public double Yaw;
        public int Grabbers = -1;
        public Vector3 AngVel;
        public int State;
    }

    /// <summary>The round's people: everyone() in order, bodies (players() order), roster names.</summary>
    public sealed class YsRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, YsBody> Bodies = new GdDict<int, YsBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>When the round's twists happen (seconds of round clock: _ev).</summary>
    public sealed class YsEvents
    {
        public double Barb;
        public double Half;
        public double Flamingo;
        public double Rain;
    }

    /// <summary>One engine call, in order. Kind: "spawn" (A = eid, Text = kind, Name, X = value, V = position: an item
    /// prop, yaw in the item), "blanket" (A = eid, V), "barb" (A = eid, V), "despawn" (A = eid), "release" (A = pid),
    /// "grab" (A = pid, B = eid), "force" (A = pid, V), "barb_force" (V), "respawn" (A = pid, V), "sfx" (Text = sound,
    /// X = volume), "say" (Text, Big), "end" (W).</summary>
    public sealed record YsCall(string Kind, int A = 0, int B = 0, Vector3 V = default, double X = 0.0, string Text = "",
        string Name = "", bool Big = false, List<int>? W = null);

    /// <summary>The mode's server state (game.gd:102-140; client, bots and labs left out). RoundPoints and OtTied are the
    /// round machine's (round_points, _ot_tied).</summary>
    public sealed class YsState
    {
        public List<YsItem> Items = new List<YsItem>();
        public GdDict<int, Vector3> Blankets = new GdDict<int, Vector3>();
        /// <summary>_blanket_of: pid -&gt; its blanket prop's eid.</summary>
        public GdDict<int, int> BlanketOf = new GdDict<int, int>();
        public GdDict<int, long> Stash = new GdDict<int, long>();
        public GdDict<int, double> RoundPoints = new GdDict<int, double>();
        public double Clock;
        public double RestockT;
        public YsEvents Ev = new YsEvents();
        public GdDict<string, bool> EvDone = new GdDict<string, bool>();
        public string HalfKind = "";
        public double RainT = -1.0;
        public double RainWarn = -1.0;
        public double RainFx;
        public YsBarb? Barb;
        /// <summary>_barb_tgt: the item eid Barb is after (0 = none).</summary>
        public int BarbTgt;
        public double BarbBuy;
        public double BarbRest;
        public string BarbState = "away";
        public Vector3 BarbLast;
        public double BarbMoved;
        public bool BarbSkip;
        public GdDict<int, double> Stolen = new GdDict<int, double>();
        public GdDict<int, double> Snatches = new GdDict<int, double>();
        public GdDict<int, long> BestHaul = new GdDict<int, long>();
        public GdDict<int, long> MatchBanked = new GdDict<int, long>();
        public long BankedTotal;
        public List<int> RoundWinners = new List<int>();
        public int BarbBought;
        public int Halved;
        public int Soaked;
        public int Rains;
        public int OtRounds;
        public List<int> OtTied = new List<int>();
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<YsCall> Log = new List<YsCall>();
    }
}
