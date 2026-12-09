using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.DrivewayAvalanche
{
    /// <summary>A player as the avalanche rules see it (game.players_by_peer[pid]). Godot space. Aim = p.aim (the
    /// camera direction); GrabJunk = the eid of the junk in their hands (0 = none).</summary>
    public sealed class DaBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AngVel;
        public Vector3 Aim = new Vector3(0, 0, -1);
        public double Knocked;
        public bool InVehicle;
        public double Mass = 1.0;
        public double SlapCd;
        public double SlapAnim;
        public Vector3 Facing;
        public int GrabJunk;
    }

    /// <summary>A piece of rolled junk (a physics prop): its kind and thrower (metas "junk", "by"), who it already
    /// bowled over ("hits"), "caught", and what physics says now (position, velocity, basis x axis, dead, grabbers).
    /// Spin and Colour are what _roll gave it (angular_velocity; the colour index _junk_data drew for bins and balls,
    /// -1 otherwise).</summary>
    public sealed class DaJunk
    {
        public int Eid;
        public string Kind = "";
        public int By;
        public GdDict<int, bool> Hits = new GdDict<int, bool>();
        public bool Caught;
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AxisX = new Vector3(1, 0, 0);
        public bool Dead;
        public int Grabbers;
        public Vector3 Spin;
        public int Colour = -1;
    }

    /// <summary>One JUNK row (game.gd:72-78).</summary>
    public sealed record DaJunkRow(string Label, double Cd, double R, double Ko, double Push, double Speed);

    /// <summary>The IT's input state (_st[pid]): menu pick, cooldowns per kind, shove cooldown, button edges, and the
    /// last fresh input it sent (raw "b" and "a"; null A = no aim in it).</summary>
    public sealed class DaIt
    {
        public int Sel;
        public GdDict<string, double> Cd = new GdDict<string, double>();
        public double Shove;
        public int Prev;
        public int Pressed;
        public int RawB;
        public Vector3? RawA;
    }

    /// <summary>The round's people: the ITs (round_mode _its), everyone in the roster order, who sits this round out
    /// (not in_round), the bodies (players() order) and roster names (Net.players[pid].name).</summary>
    public sealed class DaRoster
    {
        public List<int> Its = new List<int>();
        public List<int> Everyone = new List<int>();
        public HashSet<int> Benched = new HashSet<int>();
        public GdDict<int, DaBody> Bodies = new GdDict<int, DaBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>One engine call, in order. Kind: "spawn" (A = eid, V = position, V2 = velocity: the junk's entity),
    /// "despawn" (A = eid), "sound" (Text = event, X = pitch: _sound), "say" (Text, Big), "knock" (A = pid, X),
    /// "force" (A = pid, V), "imp" (A = pid, V), "respawn" (A = pid, V), "end" (W: round_mode end_round).</summary>
    public sealed record DaCall(string Kind, int A = 0, Vector3 V = default, Vector3 V2 = default, double X = 0.0,
        string Text = "", bool Big = false, List<int>? W = null);

    /// <summary>The mode's server state (game.gd:131-152; labs, demo and client state left out).</summary>
    public sealed class DaState
    {
        public GdDict<int, DaIt> St = new GdDict<int, DaIt>();
        /// <summary>_junk: live junk eids, oldest first.</summary>
        public List<int> Junk = new List<int>();
        /// <summary>The junk entities by eid (game.entities); despawned ones are removed.</summary>
        public GdDict<int, DaJunk> Things = new GdDict<int, DaJunk>();
        public GdDict<int, double> Imm = new GdDict<int, double>();
        public GdDict<int, double> Slide = new GdDict<int, double>();
        public GdDict<int, int> PrevB = new GdDict<int, int>();
        public GdDict<int, long> Bowled = new GdDict<int, long>();
        public GdDict<int, long> Strikes = new GdDict<int, long>();
        public GdDict<int, long> GotBowled = new GdDict<int, long>();
        public GdDict<int, long> Fridged = new GdDict<int, long>();
        public GdDict<int, long> Tags = new GdDict<int, long>();
        public GdDict<int, long> Catches = new GdDict<int, long>();
        public GdDict<int, long> Shoves = new GdDict<int, long>();
        public int TotRolls;
        public int TotHits;
        /// <summary>_side_wins: {"crowd", "it"}.</summary>
        public int[] SideWins = { 0, 0 };
        /// <summary>The round machine's phase (EndRound sets "post").</summary>
        public string Phase = "play";
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<DaCall> Log = new List<DaCall>();
    }
}
