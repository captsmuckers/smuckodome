using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BucketBrigade
{
    /// <summary>A player as the bucket rules see it (game.players_by_peer[pid]). Held = index into BbState.Buckets of
    /// the bucket in their hands (p.grab_target), -1 = none. GrabLock is set when a steal makes them let go.</summary>
    public sealed class BbBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public double Knocked;
        public bool Benched;
        public double Mass = 1.0;
        public int Held = -1;
        public bool GrabLock;
    }

    /// <summary>A bucket (a physics prop): entity id, position, velocity, how upright it is (global_basis.y.y), mass,
    /// and the meta "last_toucher".</summary>
    public sealed class BbBucket
    {
        public int Eid;
        public Vector3 Pos;
        public Vector3 Vel;
        public double UpY = 1.0;
        public double Mass = 1.5;
        public int LastToucher;
    }

    /// <summary>Teams (mode.gd teams / team_plan), bodies in players_by_peer order, roster names, filler bots.</summary>
    public sealed class BbRoster
    {
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public GdDict<int, int> TeamPlan = new GdDict<int, int>();
        public GdDict<int, BbBody> Bodies = new GdDict<int, BbBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public List<int> MyBots = new List<int>();

        /// <summary>mode.gd:623 team_of (writes into Teams).</summary>
        public int TeamOf(int pid) => TeamRules.TeamOf(Teams, TeamPlan, pid);

        /// <summary>mode.gd:520-525 team_ids.</summary>
        public List<int> TeamIds(int t)
        {
            var o = new List<int>();
            foreach (var kv in Teams)
                if (kv.Value == t && Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        /// <summary>mode.gd:290 players().</summary>
        public List<BbBody> Players() => Bodies.Values();

        /// <summary>mode.gd:651-656 team_players.</summary>
        public List<BbBody> TeamPlayers(int t)
        {
            var o = new List<BbBody>();
            foreach (var kv in Bodies)
                if (Teams.Get(kv.Key, -1) == t)
                    o.Add(kv.Value);
            return o;
        }
    }

    /// <summary>One bot's plan (_bstate[pid]): when the next raid starts, when this one ends, and whether it's taking
    /// a bucket home (null = not decided yet).</summary>
    public sealed class BbBot
    {
        public double RaidAt;
        public double RaidEnd;
        public bool? Go;
    }

    /// <summary>One engine call, in order. Kind: "release" (A = pid: p._release()), "force" (A = pid, V:
    /// apply_central_force), "imp" (A = pid, V: apply_central_impulse), "knock" (A = pid, X = seconds), "reset" (A =
    /// bucket eid, V: reset_prop), "mass" (A = eid, X: the bucket's new mass; inertia = ONE * X * 0.35), "sfx" (Text =
    /// sound, X = pitch; position and volume are the engine's), "say" (Text, Big), "end" (W: end_round).</summary>
    public sealed record BbCall(string Kind, int A = 0, Vector3 V = default, double X = 0.0, string Text = "",
        bool Big = false, List<int>? W = null);

    /// <summary>The mode's server state (game.gd:94-130 and 559-625; labs and client state left out). Dictionaries
    /// keyed by bucket eid unless noted.</summary>
    public sealed class BbState
    {
        public double[] Pool = { 0.0, 0.0 };
        public double Cap = 120.0;
        public List<BbBucket> Buckets = new List<BbBucket>();
        public GdDict<int, double> Lvl = new GdDict<int, double>();
        public GdDict<int, int> Holder = new GdDict<int, int>();
        public GdDict<int, int> Thrower = new GdDict<int, int>();
        public GdDict<int, double> FlyT = new GdDict<int, double>();
        public GdDict<int, Vector3> Pv = new GdDict<int, Vector3>();
        public GdDict<int, double> RelT = new GdDict<int, double>();
        public GdDict<int, int> RelBy = new GdDict<int, int>();
        public GdDict<int, double> Idle = new GdDict<int, double>();
        public GdDict<int, double> FxAcc = new GdDict<int, double>();
        public GdDict<int, double> FxT = new GdDict<int, double>();
        public double[] Wob = { 0.0, 0.0 };
        /// <summary>_slosh_cd: pid -&gt; seconds.</summary>
        public GdDict<int, double> SloshCd = new GdDict<int, double>();
        public GdDict<int, double> StealT = new GdDict<int, double>();
        /// <summary>_bstate: pid -&gt; plan.</summary>
        public GdDict<int, BbBot> BState = new GdDict<int, BbBot>();
        /// <summary>_bt: the server clock (server_tick adds dt before the round machine runs).</summary>
        public double Bt;
        public GdDict<int, int> PrevB = new GdDict<int, int>();
        public GdDict<int, double> Poured = new GdDict<int, double>();
        public GdDict<int, double> Spilled = new GdDict<int, double>();
        public GdDict<int, long> Stolen = new GdDict<int, long>();
        public GdDict<int, double> Sloshed = new GdDict<int, double>();
        public GdDict<int, long> Splashed = new GdDict<int, long>();
        public double[] Total = { 0.0, 0.0 };
        public GdDict<int, double> FillSnd = new GdDict<int, double>();
        public GdDict<int, double> FillGlug = new GdDict<int, double>();
        public int[] PoolQ = { 0, 0 };
        /// <summary>_held_last: pid -&gt; index into Buckets of what they held at the start of the tick.</summary>
        public GdDict<int, int> HeldLast = new GdDict<int, int>();
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<BbCall> Log = new List<BbCall>();
    }
}
