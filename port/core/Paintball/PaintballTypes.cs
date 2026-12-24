using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Paintball
{
    // Card P4-PB-01: the shapes the paintball Core cards (PB-02..07) fill. Golden data: port/golden/paintball_rules,
    // paintball_net, pb_bots (tools/port_export/paintball_rules.gd, paintball_net.gd, pb_bots.gd).
    // Decision (PHASE4.md PB-01): Core takes a small body (PbBody) in and writes its edits back into it (mods, button
    // mask, face_aim, angular velocity...); the physics effects (impulses, forces, knock-downs, respawns) go out as
    // PbCall entries in PbState.Log, in order, which the Unity mode applies to the Rigidbody after the tick.
    // _tick_players stays in Core and golden-tested.

    /// <summary>
    /// Anything in game.entities the rules look at (paintball.gd _tick_sprinklers 1418, _tick_storm 1726: rigid bodies
    /// that are not frozen). A player is a <see cref="PbBody"/>; a loose prop, crate or bolt ring is a <see cref="PbProp"/>.
    /// </summary>
    public abstract class PbEnt
    {
        public int Eid;
        public Vector3 Pos;
        public Vector3 Vel;
        public double Mass = 10.0;
        /// <summary>RigidBody3D.freeze.</summary>
        public bool Freeze;
        /// <summary>Despawned (is_instance_valid false).</summary>
        public bool Dead;
        public abstract bool IsPlayer { get; }
    }

    /// <summary>
    /// The player body as the rules see it (paintball.gd 654-831, 1024-1077, 444-477). In: Pos, Vel, AimFlat, Aim,
    /// Knocked, Mass, InVehicle, HasCam (filled by the Unity mode before the tick). Written by the rules and applied by
    /// the mode after it: Mods, ButtonMask, FaceAim, Eliminated, Team, Facing, LastV, AngVel (added to). Impulses,
    /// forces, knock-downs and respawns are PbState.Log calls ("imp", "force", "knock", "respawn", Pid first).
    /// </summary>
    public sealed class PbBody : PbEnt
    {
        public int Pid;
        public string PName = "";
        public int Team;
        public Vector3 AimFlat = new Vector3(0f, 0f, -1f);
        public Vector3 Aim = new Vector3(0f, 0f, -1f);
        public Vector3 Facing = new Vector3(0f, 0f, -1f);
        public Vector3 Up = Vector3.UnitY;
        public double Knocked;
        public bool InVehicle;
        public bool HasCam = true;
        public bool Eliminated;
        /// <summary>player.gd mods: "speed" / "grip" multipliers (an empty dict = none). Order kept (GdDict).</summary>
        public GdDict<string, double> Mods = new GdDict<string, double>();
        public int ButtonMask = -1;
        public bool FaceAim = true;
        public Vector3 LastV;
        /// <summary>angular_velocity: the rules add to it (the dive, _eliminate's spin); the mode applies it.</summary>
        public Vector3 AngVel;
        public override bool IsPlayer => true;
        public PbBody() { Mass = 60.0; }
    }

    /// <summary>A loose prop, crate (Crate = its kind) or bolt ring the problems spawn (game.spawn "prop").</summary>
    public sealed class PbProp : PbEnt
    {
        public string Crate = "";
        public override bool IsPlayer => false;
    }

    /// <summary>
    /// pl[pid] (paintball.gd:430-438 _fresh): one player's loadout and timers. The nullable members are the keys
    /// GDScript adds later with get_or_add / s.x = (they are absent from the golden dict until set).
    /// </summary>
    public sealed class PbPlayer
    {
        public double Hp = Guns.Hp;
        public string W = "marker";
        public int Mag;
        public int Res;
        public double Rl;
        public double Cd;
        public double Bloom;
        public double Bt = -10.0;
        public double Hurt = -10.0;
        public bool Crouch;
        public bool Ads;
        public double Slide;
        public double SlideCd;
        public double DiveCd;
        public bool Sprint;
        public bool Regen;
        public double Rf;
        public int Fired;
        /// <summary>The next ball of a held trigger waits for a new input (PaintballRules.StaleTicks).</summary>
        public bool FireWaits;
        public double? AdsK;
        /// <summary>weapon_feel.gd input buffer: action -> press clock.</summary>
        public GdDict<string, double>? Buf;
        public bool? Run;
        public double? Raise;
        public double? Nosprint;
        public double? RlIn;
        public bool? RlInDone;
        public double? RefT;
    }

    /// <summary>One engine call, in order: Kind plus the same arguments the exporters log (see their headers).</summary>
    public sealed class PbCall
    {
        public string Kind;
        public object?[] Args;
        public PbCall(string kind, params object?[] args) { Kind = kind; Args = args; }
    }

    /// <summary>A pickup spot (paintball.gd:121 _pickups): kind "jug" or a weapon id; Ent null when taken.</summary>
    public sealed class PbPickup
    {
        public string Kind = "";
        public Vector3 Pos;
        public PbEnt? Ent;
        public double T;
    }

    /// <summary>A storm bolt being warned (paintball.gd:1714 _bolts entry [ring, at, warn left, bolt_log index]).</summary>
    public sealed class PbBolt
    {
        public PbProp Ring = null!;
        public Vector3 At;
        public double Left;
        public int LogIndex = -1;
    }

    /// <summary>
    /// One map's data the rules and bots read (scripts/modes/paintball/pb_map.gd fields, set in maps/&lt;id&gt;.gd _init).
    /// Golden: paintball_rules/maps.json. Build geometry stays in Modes/Paintball/Maps (PC PB-10/11).
    /// </summary>
    public sealed class PbMapData
    {
        public string Id = "";
        public string Name = "";
        public Vector2 Half = new Vector2(17f, 13f);
        public List<Vector3> Bases = new List<Vector3> { new Vector3(-15f, 0f, 0f), new Vector3(15f, 0f, 0f) };
        public double BaseR = 3.6;
        public List<Vector3> Buckets = new List<Vector3>();
        public double DeckZ = 16.0;
        public double DeckX = 11.0;
        public double DeckY = 3.2;
        public List<Vector3> Jugs = new List<Vector3>();
        public List<(Vector3 Pos, string Kind)> Weapons = new List<(Vector3, string)>();
        public List<(Vector3 Spot, Vector3 Behind)> Cover = new List<(Vector3, Vector3)>();
        public List<(Vector3 Centre, Vector3 Size)> Hedges = new List<(Vector3, Vector3)>();
        /// <summary>null = Vector3.INF (no pool).</summary>
        public Vector3? Pool;
        public double PoolR = 2.1;
        public List<Vector3> Tramps = new List<Vector3>();
        public double TrampR = 1.5;
        public double TrampTop = 0.7;
        public List<Vector3> Sprinklers = new List<Vector3>();
        public double JetLen = 7.0;
        public List<double> MowerLanes = new List<double>();
        public Rect2 CrateBox = new Rect2(-6f, -7f, 12f, 14f);
        public Vector3 DogStart = new Vector3(0f, 0.6f, -6.5f);
        public double KillY = -8.0;
        public string Size = "medium";
        public double RoundTime = 90.0;
        public int MaxTeam = 6;
        public List<Vector3> Nav = new List<Vector3>();
        /// <summary>pb_bots.gd _links cache: per waypoint [(other, cost)]. Empty until PbNav.Links fills it.</summary>
        public List<List<(int To, double Cost)>> NavLinks = new List<List<(int, double)>>();
        /// <summary>The map's ground is slippery (the storm; pb_map.ground meta "slippery").</summary>
        public bool GroundSlippery;
        public bool HasGround;
    }

    /// <summary>
    /// The server side of one paintball match: every var of paintball.gd the Core cards read or write (91-216), the
    /// mode.gd parts it uses (teams, awards), the bodies (game.players_by_peer) and the entity list (game.entities).
    /// </summary>
    public sealed class PbState
    {
        public PbMapData? Map;
        public string MapId = "";
        public string Lab = "";
        /// <summary>Pre-match settings (setting("rounds"), setting("round_time")).</summary>
        public int RoundsSetting = 3;
        public int RoundTimeSetting = 0;
        public int[] Points = { 0, 0 };
        public int RoundN;
        public double RoundT;
        public double Pause = 0.5;
        public int Winner = -1;
        public int RoundWinner = -1;
        public bool Contested;
        public GdDict<int, PbPlayer> Pl = new GdDict<int, PbPlayer>();
        public GdDict<int, bool> Out = new GdDict<int, bool>();
        public GdDict<int, double> OutT = new GdDict<int, double>();
        public GdDict<int, int> PrevB = new GdDict<int, int>();
        public GdDict<int, List<HistSample>> Hist = new GdDict<int, List<HistSample>>();
        public List<string> ProblemOrder = new List<string>();
        public List<string> Active = new List<string>();
        public double Clock;
        public double SyncT;
        public bool BoardDirty = true;
        public bool Overtime;
        public double OtT;
        public double[] RoundDmg = { 0.0, 0.0 };
        public double[] HeadT = { 0.0, 0.0 };
        public double TimeLeft = -1.0;
        // problems
        public bool SprkOn;
        public double SprkT;
        public double SprkPhase;
        public GdDict<int, double> Soak = new GdDict<int, double>();
        public Vector3 Wind;
        public double WindT = 6.0;
        public bool WindWarn;
        public double BoltT = 4.0;
        public List<PbBolt> Bolts = new List<PbBolt>();
        public int BoltLast;
        public GdDict<int, double> BoltHit = new GdDict<int, double>();
        public List<List<object?>> BoltLog = new List<List<object?>>();
        public double CrateT = 3.0;
        public List<PbProp> Crates = new List<PbProp>();
        public List<PbPickup> Pickups = new List<PbPickup>();
        // stats
        public GdDict<int, long> Tags = new GdDict<int, long>();
        public GdDict<int, long> OutsBy = new GdDict<int, long>();
        public GdDict<int, long> Deaths = new GdDict<int, long>();
        public GdDict<int, double> DmgBy = new GdDict<int, double>();
        public GdDict<int, long> Heads = new GdDict<int, long>();
        public GdDict<int, long> Painted = new GdDict<int, long>();
        public GdDict<int, long> Ff = new GdDict<int, long>();
        public GdDict<int, long> BalloonHits = new GdDict<int, long>();
        public GdDict<int, long> DogVictims = new GdDict<int, long>();
        public GdDict<int, long> DogCatchers = new GdDict<int, long>();
        public GdDict<int, long> Survived = new GdDict<int, long>();
        public GdDict<int, long> Dives = new GdDict<int, long>();
        public int ShotsFired;
        public int HitsLanded;
        public int Reloads;
        public int BigHeads;
        public int BucketFills;
        public int Refusals;
        public long NetBytes;
        // world
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public GdDict<int, int> TeamPlan = new GdDict<int, int>();
        /// <summary>game.players_by_peer (insertion order).</summary>
        public GdDict<int, PbBody> Bodies = new GdDict<int, PbBody>();
        /// <summary>game.entities (insertion order: bodies and props).</summary>
        public GdDict<int, PbEnt> Entities = new GdDict<int, PbEnt>();
        /// <summary>The next eid game.spawn hands out (the exporters start at 1001).</summary>
        public int NextEid = 1001;
        /// <summary>Net.players: the roster's names (people, not filler bots).</summary>
        public GdDict<int, string> Roster = new GdDict<int, string>();
        /// <summary>Net.is_peer / Net.is_bot.</summary>
        public HashSet<int> Peers = new HashSet<int>();
        public HashSet<int> BotClients = new HashSet<int>();
        public ModeScoring? Scoring;
        public GdDict<string, object?> LabM = new GdDict<string, object?>();
        public List<PbCall> Log = new List<PbCall>();
    }

    /// <summary>One player's row of the client's _st (paintball.gd:1972-1974 _c_state).</summary>
    public sealed class PbSt
    {
        public int Hp;
        public int Mag;
        public int Res;
        public int Fl;
        public int W;
        public double Rl;
        public double Ay;
    }

    /// <summary>The client side the Core cards read (paintball.gd 185-216 client vars).</summary>
    public sealed class PbClient
    {
        public GdDict<long, PbSt> St = new GdDict<long, PbSt>();
        public Vector3 ClWind;
        public bool ClRain;
        public double ClSprk = -1.0;
        public bool[] ClHeads = { false, false };
        /// <summary>board: pid -> [outs, deaths, hits, dmg, heads, team].</summary>
        public GdDict<long, int[]> Board = new GdDict<long, int[]>();
        public int PredMag = -1;
        public double ClT;
        public bool Pad;
        public int Me = 1;
        public bool Multiplayer = true;
        public int LocalButtons;
        /// <summary>_g: the predicted marker state ("ads", "bloom" when set).</summary>
        public GdDict<string, double> G = new GdDict<string, double>();
        public int GfLate;
        public int OwnEchoBalls;
        public double LastLocalShot = -10.0;
    }
}
