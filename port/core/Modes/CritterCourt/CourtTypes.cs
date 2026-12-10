using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>One SIZES row (game.gd:92-96): half extents, golden rockets, Pen radius.</summary>
    public sealed record CcSize(double Hx, double Hz, int Gold, double PenR);

    /// <summary>The player-state bits sent to clients (game.gd:2844 _pack, built in _sync).</summary>
    public sealed record CcPack(int Form, int Kind, bool Cone, bool Ticket, int Tube, int Spare, bool Reloading, bool Protected,
        int Gold, bool Beat, bool InPen, int Act, bool Mud, bool Launch, int RefillQ);

    /// <summary>A player's state (game.gd:588-595 _fresh_state; the animal / ball references stay engine side).</summary>
    public sealed class CcPlayer
    {
        public int Form;
        public int Kind = -1;
        public bool Cone;
        public int Tube = 1;
        public int Spare = CourtRules.StartAmmo - 1;
        public int Gold;
        public double Reload;
        public double Prot;
        public double Beat;
        public double GrabT = -9.0;
        public double DiveCd;
        public double DiveT;
        public double Refill;
        public int LastKind = -1;
        public bool InPen;
        public int LastShove;
        public double LastShoveT = -99.0;
        public double MudT;
        public double OutT;
        public bool Ticket;
        public double LaunchT;
        public double LandT;
        public bool Flying;
        public double RootT;
        public double DizzyT;
        public double ChargeT;
        public Vector3 ChargeDir = new Vector3(0, 0, -1);
        public double ChargeV;
        public double ChargeK;
        public double Wind;
        public double DashT;
        public Vector3 DashDir = new Vector3(0, 0, -1);
        public bool Shell;
        public double ShellT;
        public double AtkCd;
        public int Flaps;
        public double Hover;
        public double Cling;
        public bool Flop;
        public int PeckN;
        public double PeckT;
        public double DeniedT = -99.0;
        public int YankBy;
        public double SlimeT;
        /// <summary>"ball": the dung ball's eid (null = none).</summary>
        public int? Ball;
        public double BallT;
    }

    /// <summary>A player body as these rules see it.</summary>
    public sealed class CcBody
    {
        public int Pid;
        public string PName = "";
    }

    /// <summary>The players: bodies (players_by_peer, insertion order), teams (mode.gd teams, insertion order), the
    /// pre-match team plan.</summary>
    public sealed class CcRoster
    {
        public GdDict<int, CcBody> Bodies = new GdDict<int, CcBody>();
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public Dictionary<int, int> TeamPlan = new Dictionary<int, int>();
    }

    /// <summary>The calls a rules call made: announcements and round ends (end_round(winners)).</summary>
    public sealed class CcEvents
    {
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
        public List<List<int>> Ends = new List<List<int>>();
    }

    /// <summary>The mode state these rules use (game.gd:192-215, 1840; rockets, golds, covers, animals, Pete and the
    /// client left out) plus Net.lab.</summary>
    public sealed class CcState
    {
        public int SizeI = 2;
        public string Lab = "";
        public GdDict<int, CcPlayer> Ps = new GdDict<int, CcPlayer>();
        public int[] Turned = { 0, 0 };
        public bool[] LastHumanCalled = { false, false };
        /// <summary>_pen_t: the shrinking ring's clock.</summary>
        public double PenT;
    }
}
