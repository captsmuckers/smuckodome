using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CookoutLine
{
    /// <summary>One order-board slot (game.gd:131 board[i]): an order (Name, Mid = the middle of the burger, Born),
    /// a slot waiting to refill (Wait), or empty (neither).</summary>
    public sealed class CkSlot
    {
        public string? Name;
        public List<string>? Mid;
        public double Born;
        public double? Wait;

        public bool HasName => Name != null;

        public CkSlot Copy() => new CkSlot { Name = Name, Mid = Mid == null ? null : new List<string>(Mid), Born = Born, Wait = Wait };
    }

    /// <summary>One ING row (game.gd:105-113): name, physics height, mass.</summary>
    public sealed record CkIng(string Name, double H, double Mass);

    /// <summary>A tray or an ingredient in game.entities, as the rules see it: kind ("tray" or an ING kind), the
    /// tray's team and slot, the "state" (stage | flags; a tray's layer count), position, velocities, hands on it
    /// ("grabbers"), "last_toucher", "on_tray" / "nograb" metas, "taped" (-1 = never set) and the tray's
    /// "nojudge" time.</summary>
    public sealed class CkEnt
    {
        public int Eid;
        public string Kind = "";
        public int Team;
        public int Slot;
        public int State;
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AngVel;
        public int Grabbers;
        public int LastToucher;
        public bool OnTray;
        public bool NoGrab;
        public int Taped = -1;
        public double NoJudge;
        /// <summary>"held_now" meta: the grill saw this patty in someone's hands.</summary>
        public bool HeldNow;
        /// <summary>"placed_by" meta (0 = not set): who put this patty on the grill.</summary>
        public int PlacedBy;
        /// <summary>"from" meta: the belt (team) it came off, -1 = not from a belt.</summary>
        public int From = -1;
        /// <summary>"born" meta: the clock when it was spawned.</summary>
        public double Born;
        /// <summary>"away_t" meta: seconds a tray has been lying away from its table (counted per tick, 1/60).</summary>
        public double AwayT;
    }

    /// <summary>A player body as these rules see it: the name on the body and what it holds (an entity eid, 0 =
    /// nothing).</summary>
    public sealed class CkBody
    {
        public int Pid;
        public string PName = "";
        public int GrabEnt;
        /// <summary>Where the body is (bots).</summary>
        public Vector3 Pos;
    }

    /// <summary>The players: bodies (players_by_peer, in insertion order), roster names (Net.players[pid].name), the
    /// teams (mode.gd teams: pid -&gt; 0/1, insertion order) and the pre-match plan (team_plan).</summary>
    public sealed class CkRoster
    {
        public GdDict<int, CkBody> Bodies = new GdDict<int, CkBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public Dictionary<int, int> TeamPlan = new Dictionary<int, int>();
    }

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum CkCallKind
    {
        /// <summary>p._release() on Pid (and grab_lock = true): the tray went through the window.</summary>
        Release,
        /// <summary>add_points(Pid, F).</summary>
        Points,
        /// <summary>A tray entity Eid for team Team, slot Slot was spawned (spawn_tray).</summary>
        Tray,
        /// <summary>game.despawn(Eid).</summary>
        Despawn,
        /// <summary>The tape joints on Eid are dropped (_unjoin).</summary>
        Unjoin,
        /// <summary>spawn_ing: ingredient Eid of kind Text, stage Slot, at Pos turned by yaw F about +Y (a belt), or
        /// with the transform of the entity it replaces (Keep: a patty changing stage).</summary>
        SpawnIng,
        /// <summary>game.fx(Text, Pos, F).</summary>
        Fx,
        /// <summary>reset_prop(Eid, Pos): the tray goes home (still, upright); the rules already moved CkEnt.Pos.</summary>
        ResetProp,
    }

    /// <summary>One engine call (see <see cref="CkCallKind"/>).</summary>
    public sealed record CkCall(CkCallKind Kind, int Pid, int Eid, int Team, int Slot, double F, string Text = "",
        Vector3 Pos = default, bool Keep = false);

    /// <summary>The calls and the announcements (game.announce(text, big)) a rules call made, in order.</summary>
    public sealed class CkEvents
    {
        public List<CkCall> Calls = new List<CkCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>A judged tower (judge_kinds): empty / poison / burnt / none / perfect / sloppy, points, board slot.</summary>
    public sealed record CkJudge(string Res, int Pts, int Slot);

    /// <summary>The mode's server state (game.gd:115-158, the vars these rules use; bots, client and labs left out),
    /// the round_mode bits it reads (round_n) and the trays / ingredients (game.entities).</summary>
    public sealed class CkState
    {
        public int RoundN = 1;
        public double Clock;
        public GdDict<int, CkEnt> Ents = new GdDict<int, CkEnt>();
        /// <summary>stacks: tray eid -&gt; layer eids, bottom first.</summary>
        public GdDict<int, List<int>> Stacks = new GdDict<int, List<int>>();
        /// <summary>trays: team -&gt; slot -&gt; tray eid (-1 while respawning).</summary>
        public List<int>[] Trays = { new List<int>(), new List<int>() };
        public List<(double T, int Team, int Slot)> TrayQueue = new List<(double T, int Team, int Slot)>();
        public GdDict<int, double> Cook = new GdDict<int, double>();
        public GdDict<int, double> SteamT = new GdDict<int, double>();
        public GdDict<int, double> Ings = new GdDict<int, double>();
        /// <summary>boards: team -&gt; its own order board.</summary>
        public List<CkSlot>[] Boards = { new List<CkSlot>(), new List<CkSlot>() };
        /// <summary>board: the board being worked on (_use_board).</summary>
        public List<CkSlot> Board = new List<CkSlot>();
        public List<string>[] Decks = { new List<string>(), new List<string>() };
        public double[] BeltT = { 0.0, 0.0 };
        public double[] BeltDt = { 1.7, 1.7 };
        public int[] BeltCap = { 9, 9 };
        public int[] TeamPts = { 0, 0 };
        public int[] Burgers = { 0, 0 };
        public int[] PerfectN = { 0, 0 };
        public double[] TReached = { 0.0, 0.0 };
        public bool LastCall;
        public double FlareT;
        public GdDict<int, double> Lean = new GdDict<int, double>();
        public int[] Topples = { 0, 0 };
        public int[] Rejects = { 0, 0 };
        public GdDict<int, int> Served = new GdDict<int, int>();
        public GdDict<int, int> Cooked = new GdDict<int, int>();
        public GdDict<int, int> Thefts = new GdDict<int, int>();
        public GdDict<int, int> Wrecks = new GdDict<int, int>();
        public GdDict<int, int> Alleyoops = new GdDict<int, int>();
        public GdDict<int, int> Drops = new GdDict<int, int>();
        public GdDict<int, int> Burnt = new GdDict<int, int>();
        public GdDict<int, int> Poisoned = new GdDict<int, int>();
        public bool BoardDirty;
        public double CleanT;
        /// <summary>Bots (cards P4-CL-05/06): _bm (bot pid -&gt; brain; a pid in it is a bot), _tray_order (tray eid -&gt; the
        /// order its crew builds), _tray_starve (tray eid -&gt; seconds its chef had nothing to fetch).</summary>
        public GdDict<int, CookBotBrain> Bm = new GdDict<int, CookBotBrain>();
        public GdDict<int, string> TrayOrder = new GdDict<int, string>();
        public GdDict<int, double> TrayStarve = new GdDict<int, double>();
    }
}
