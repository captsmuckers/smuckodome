using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>A ball vehicle as the match sees it (<c>ball_of[pid]</c>, game.gd:120): its entity id, whether the
    /// node is still valid, and its position (Godot space). The handling state is <c>Balls[eid]</c>.</summary>
    public sealed class BmBall
    {
        public int Eid;
        public bool Valid = true;
        public Vector3 Pos;
    }

    /// <summary>A floor tile's match state (<c>tiles[i]</c> game.gd:126 without node transforms): ring, state
    /// ("solid" / "warn" / "fall" / "gone"), its timer, and the tile entity id (for tint calls). P4-BUM-01 (the crumble
    /// schedule) works on the same list.</summary>
    public sealed class BmTile
    {
        public int Ring;
        public string State = "solid";
        public double T;
        public int Eid;
    }

    /// <summary>A trampoline net panel's state ("up" / "fall" / ...; game.gd:132).</summary>
    public sealed class BmNet
    {
        public string State = "up";
        public double T;
        public int Eid;
    }

    /// <summary>A player body (players_by_peer): peer, pname and eliminated (set by _to_lawn / _give_ball).</summary>
    public sealed class BmPlayer
    {
        public int Pid;
        public string PName = "";
        public bool Eliminated;
    }

    /// <summary>everyone() in order, the bodies (game.players_by_peer) and Net.players' names.</summary>
    public sealed class BmRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, BmPlayer> Bodies = new GdDict<int, BmPlayer>();
        public Dictionary<int, string> NetNames = new Dictionary<int, string>();
    }

    /// <summary>One engine call, in order. Kind: "spawn" (Text = "vehicle" / "kinematic" / "prop", A = eid, V = position),
    /// "despawn" (A = eid), "respawn" (A = pid, V), "fx" (Text = kind, V, S = size), "say" (Text, Big), "points"
    /// (A = pid, S = n: the machine's add_points), "tint" (A = tile eid, Big = on), "end" (W = winners).</summary>
    public sealed record BmCall(string Kind, int A = 0, Vector3 V = default, string Text = "", bool Big = false,
        double S = 0.0, List<int>? W = null);

    /// <summary>The match's server state (game.gd:111-166 minus the floor's crumble schedule, sprinkler motion, junk
    /// motion and labs) plus the round machine fields it reads: Phase, RoundN, KillY, Lab, RoundPoints (the machine's
    /// round_points; add_points also emits a "points" call for match_points).</summary>
    public sealed class BmState
    {
        public string MapId = "pool";
        public List<string> StageOrder = new List<string>();
        public List<string> StagesPlayed = new List<string>();
        public List<string> Banners = new List<string>();
        /// <summary>balls: ball eid -&gt; handling state (BumperBall).</summary>
        public GdDict<int, BallState> Balls = new GdDict<int, BallState>();
        /// <summary>ball_of: pid -&gt; ball.</summary>
        public GdDict<int, BmBall> BallOf = new GdDict<int, BmBall>();
        /// <summary>game.inputs[pid].b, read when a ball is handed out (prev_b).</summary>
        public Dictionary<int, int> Buttons = new Dictionary<int, int>();
        public GdDict<int, BumperHit> LastHit = new GdDict<int, BumperHit>();
        public List<int> OutOrder = new List<int>();
        public List<BmTile> Tiles = new List<BmTile>();
        public List<List<int>> RingsLeft = new List<List<int>>();
        public List<BmNet> Nets = new List<BmNet>();
        /// <summary>arena_basis columns (the tilt); the arena transform is (basis, centre).</summary>
        public Vector3 ArenaBX = new Vector3(1, 0, 0);
        public Vector3 ArenaBY = new Vector3(0, 1, 0);
        public Vector3 ArenaBZ = new Vector3(0, 0, 1);
        /// <summary>The sprinkler entity id (0 = none).</summary>
        public int Sprinkler;
        public bool SprinklerValid;
        public double SprH = -0.7;
        public double SprAng;
        public bool SprOn;
        public List<int> Junk = new List<int>();
        public double JunkT;
        public double PieT;
        public List<Vector3> Tables = new List<Vector3>();
        public List<List<int>> Piles = new List<List<int>>();
        public List<int> AllPies = new List<int>();
        public double Clock;
        public int Outer = 2;
        public GdDict<int, double> Knockoffs = new GdDict<int, double>();
        public GdDict<int, double> Assists = new GdDict<int, double>();
        public GdDict<int, double> PieBallHits = new GdDict<int, double>();
        public GdDict<int, double> SelfFalls = new GdDict<int, double>();
        public int OtRounds;
        public int RespawnedInCountdown;
        // The round machine's fields (round_mode.gd) and Net.lab.
        public string Phase = "play";
        public int RoundN;
        public double KillY = -12.0;
        public string Lab = "";
        public GdDict<int, double> RoundPoints = new GdDict<int, double>();
    }
}
