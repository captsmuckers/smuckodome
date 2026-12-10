using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    /// <summary>One FOOD row (game.gd:135-150): name, model, mass, AWAKE damage (the parts are engine side).</summary>
    public sealed record RickFood(string Name, string Model, double Mass, double Dmg);

    /// <summary>A player body as these rules see it: name and position.</summary>
    public sealed class RickBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public double Knocked;
    }

    /// <summary>A player lying DOWN (game.gd:1039 _down[pid]): seconds left, revive slaps so far.</summary>
    public sealed class RickDown
    {
        public double T;
        public int Slaps;
    }

    /// <summary>Who is in the match: everyone() (peer ids in order), the bodies (players_by_peer, insertion order),
    /// roster names (Net.players[pid].name) and who is benched this course (round_mode in_round false).</summary>
    public sealed class RickRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, RickBody> Bodies = new GdDict<int, RickBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public HashSet<int> Benched = new HashSet<int>();
    }

    /// <summary>One aggro entry (game.gd:185 _aggro): when, who, how much.</summary>
    public readonly struct RickAggro
    {
        public readonly double T;
        public readonly int Pid;
        public readonly double Amt;
        public RickAggro(double t, int pid, double amt) { T = t; Pid = pid; Amt = amt; }
    }

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum RickCallKind
    {
        /// <summary>add_points(Pid, F).</summary>
        Points,
        /// <summary>_start(Text, the target Pid): the attack's voice line, windup pose and ground mark.</summary>
        Start,
        /// <summary>p.knock(F) on Pid (the rules already raised RickBody.Knocked).</summary>
        Knock,
        /// <summary>_voice(Text): one of Rick's lines.</summary>
        Voice,
    }

    /// <summary>One engine call (see <see cref="RickCallKind"/>).</summary>
    public sealed record RickCall(RickCallKind Kind, int Pid, double F, string Text);

    /// <summary>The calls a rules call made, in order.</summary>
    public sealed class RickEvents
    {
        public List<RickCall> Calls = new List<RickCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>The match state these rules use (game.gd:160-222; Rick's body, food, kegs' entities, the cake and the
    /// client left out) plus the round_mode bits (round_n, round_time, round_left, Net.lab) and the pre-match
    /// DIFFICULTY setting.</summary>
    public sealed class RickState
    {
        public int RoundN = 1;
        public double RoundTime = RickRules.CourseTime[0];
        public double RoundLeft;
        public string Lab = "";
        public string Difficulty = "normal";
        public double Total = 100.0;
        public double Awake = 100.0;
        public double Now;
        public bool Won;
        public double Yaw;
        /// <summary>Rick's position (his body, engine side).</summary>
        public Vector3 RickPos;
        public int Target;
        public GdDict<int, double> Dealt = new GdDict<int, double>();
        public double Cool = 3.0;
        public string LastAtk = "";
        public string LastAtk2 = "";
        /// <summary>_down: the players lying DOWN.</summary>
        public GdDict<int, RickDown> Down = new GdDict<int, RickDown>();
        /// <summary>_up_t: pid -&gt; the clock until which they can't be put DOWN again.</summary>
        public GdDict<int, double> UpT = new GdDict<int, double>();
        /// <summary>game.inputs[pid]["b"] and last tick's buttons (_prev_b).</summary>
        public Dictionary<int, int> InputB = new Dictionary<int, int>();
        public Dictionary<int, int> PrevB = new Dictionary<int, int>();
        public double LaughCd;
        public bool LaughPending;
        public bool AttacksOn = true;
        public GdDict<int, int> Downs = new GdDict<int, int>();
        public GdDict<int, int> Medic = new GdDict<int, int>();
        public int Wipes;
        public List<RickAggro> Aggro = new List<RickAggro>();
        public int HeldPid;
        public int EatenPid;
        public double SnackCd;
        /// <summary>_hoses.size(): beer hoses out (MAIN COURSE+).</summary>
        public int Hoses;
        public double ChugCd = 10.0;
        public double UnmannedT;
        public bool CannonDone;
    }
}
