using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>A Godot Transform3D in Godot space: basis columns X, Y, Z and the origin (neighbor_siege.gd
    /// _arm_xf_y 170, _slot_xf 642).</summary>
    public readonly struct SgXf
    {
        public readonly Vector3 X, Y, Z, Origin;

        public SgXf(Vector3 x, Vector3 y, Vector3 z, Vector3 origin) { X = x; Y = y; Z = z; Origin = origin; }

        /// <summary>xf * v (basis * v + origin), float maths as Godot.</summary>
        public Vector3 Mul(Vector3 v) => X * v.X + Y * v.Y + Z * v.Z + Origin;
    }

    /// <summary>One fort slot round the tower (SLOTS 68): kind ("roof", "front", "side", "back"), x toward the
    /// enemy, z.</summary>
    public sealed record SgSlotDef(string Kind, double X, double Z);

    /// <summary>A SHOP (71) or UPGRADES (79) row: id, name, cost, what, its spot on the counter (yard coordinates)
    /// and colour.</summary>
    public sealed record SgItem(string Id, string Name, int Cost, string What, Vector2 At, Rgba Color);

    /// <summary>A prop's spawn data as the rules read it (prop.gd `data`): only the keys neighbor_siege.gd looks at.
    /// A key that is absent stays null.</summary>
    public sealed class SgData
    {
        /// <summary>"size" (boxes).</summary>
        public Vector3? Size;
        /// <summary>"shape" ("box" when absent).</summary>
        public string? Shape;
        public double? Radius;
        public double? Height;
        /// <summary>"bounce" (the mattress: a 3-HP hut piece, _piece_hp 717).</summary>
        public double Bounce;
        public bool Shield;
        public bool Fort;
        public bool Ammo;
    }

    /// <summary>A server prop the rules look at (fort pieces, junk, specials, things in the bucket or in the air).
    /// Meta keys become fields: SlotTeam/SlotIdx ("slot" [t, k], -1 = no meta), Hp ("hp"), FortTeam ("fort"),
    /// AmmoTeam ("ammo"), Grabbers ("grabbers"), IsPlayer ("is_player"), Boom ("boom"), Shield ("shield").</summary>
    public sealed class SgPiece
    {
        public int Eid;
        public Vector3 Pos;
        public Vector3 Vel;
        public bool Freeze;
        /// <summary>`body is RigidBody3D` (false for kinematics and static colliders).</summary>
        public bool Rigid = true;
        /// <summary>The body's `data` (null: the body has no data property, e.g. not a prop).</summary>
        public SgData? Data = new SgData();
        public int SlotTeam = -1;
        public int SlotIdx = -1;
        public int Hp;
        public int? FortTeam;
        public int? AmmoTeam;
        public int Grabbers;
        public bool IsPlayer;
        public bool Boom;
        public bool ShieldMeta;

        public bool HasSlot => SlotTeam >= 0;
    }

    /// <summary>A player body as the rules see it.</summary>
    public sealed class SgPlayer
    {
        public int Pid;
        public string Name = "";
        /// <summary>p.team (-1 = none yet).</summary>
        public int Team;
        public Vector3 Pos;
        /// <summary>p.net_flags (bit 0 = holding; bits 8+ = the held entity id).</summary>
        public int NetFlags;
        public double Knocked;
        /// <summary>p.grab_target.</summary>
        public SgPiece? Held;
        public Vector3 AimFlat = new Vector3(0, 0, -1);
    }

    /// <summary>One catapult (cats[t] 90): the server-side numbers (its two kinematic entities are engine side; their
    /// synced net_flags are BaseFlags / ArmFlags).</summary>
    public sealed class SgCat
    {
        public double R = SiegeRules.RestR;
        public double Swing;
        public double Cd;
        /// <summary>Degrees off the base yaw.</summary>
        public double Aim;
        public double AimWant;
        public double Dist = SiegeRules.PivotX + 12.0;
        public Vector3 Tgt;
        public int Gunner;
        /// <summary>c["pull"] (absent = 0).</summary>
        public double Pull;
        public int BaseFlags;
        public int ArmFlags;
    }

    /// <summary>One engine call, in order. Kind: "fx" (Text = kind, V, X = scale), "say" (Text, Big: game.announce),
    /// "say_btn" (A = pid, Lid, Text, Big = team, Col: _say), "flash" (A = pid, Tid, Lid, Text, X = secs, Col:
    /// buttons.flash), "led_tick", "ammo" (A = team, Text = kind, Big = from_sky, At (null = none), B = the new eid),
    /// "unslot" (A = eid, V = push), "tower_col_off" (A = team). Written by the test fakes of ISiegeWorld /
    /// ISiegeBrain, not by the rules: "shape" (V = origin, X = radius), "steer" (A = pid, V = to, X = arrive), "aim_at"
    /// (A = pid, Lid = key), "press" (A = pid, Tid, Lid = bid).</summary>
    public sealed record SgCall(string Kind, int A = 0, int B = 0, string Text = "", Vector3 V = default, double X = 0.0,
        bool Big = false, string Tid = "", string Lid = "", Rgba Col = default, Vector3? At = null);

    /// <summary>The mode's server state (neighbor_siege.gd:90-118 + the mode.gd parts the rules read).</summary>
    public sealed class SgState
    {
        public SgCat[] Cats = { new SgCat(), new SgCat() };
        public double[] Hp = { SiegeRules.TowerHp, SiegeRules.TowerHp };
        /// <summary>slots[t][k]: the piece in that slot (null = none).</summary>
        public SgPiece?[][] Slots = { new SgPiece?[8], new SgPiece?[8] };
        /// <summary>owned[t]: upgrade id -&gt; true (1), or the patch count.</summary>
        public GdDict<string, long>[] Owned = { new GdDict<string, long>(), new GdDict<string, long>() };
        public double[] BraceCd = { 0.0, 0.0 };
        public bool[] TowerColOn = { true, true };
        public double[] Money = { 0.0, 0.0 };
        public double BuildT = SiegeRules.BuildTime;
        public double Clock;
        public double[] JunkT = { 3.0, 3.0 };
        public int Winner = -1;
        public double TimeLeft = -1.0;
        /// <summary>_flying: [body, launch time, team].</summary>
        public List<(SgPiece Body, double T, int Team)> Flying = new List<(SgPiece Body, double T, int Team)>();
        public GdDict<int, double> Damage = new GdDict<int, double>();
        public GdDict<int, long> Braces = new GdDict<int, long>();
        public GdDict<int, long> Snaps = new GdDict<int, long>();
        public GdDict<int, long> Wrecks = new GdDict<int, long>();
        public GdDict<int, long> Catches = new GdDict<int, long>();
        public GdDict<int, long> Blocks = new GdDict<int, long>();
        public GdDict<int, long> Shots = new GdDict<int, long>();
        public GdDict<int, long> Spenders = new GdDict<int, long>();
        public GdDict<int, long> SentHome = new GdDict<int, long>();
        /// <summary>mode.gd teams: pid -&gt; team, in join order.</summary>
        public GdDict<int, int> Teams = new GdDict<int, int>();
        /// <summary>game.players_by_peer, in order.</summary>
        public List<SgPlayer> Players = new List<SgPlayer>();
        /// <summary>game.entities (the props the rules count: junk, fort pieces), in order.</summary>
        public List<SgPiece> Entities = new List<SgPiece>();
        /// <summary>The next eid an "ammo" spawn gets (the engine side answers with the real one).</summary>
        public int NextEid = 5001;
        /// <summary>lab_m (only "fell_at" is written here).</summary>
        public GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool InLab;
        public List<SgCall> Log = new List<SgCall>();
    }

    /// <summary>The engine answers the rules need: the bucket's shape query and the world buttons. The rules do not log
    /// these calls; the golden tests' fake logs "shape", "aim_at" and "press" itself (as the exporter's shims do).</summary>
    public interface ISiegeWorld
    {
        /// <summary>intersect_shape of a sphere at origin (max 32), the colliders in the order PhysX returns them.</summary>
        IReadOnlyList<SgPiece> ShapeHits(Vector3 origin, double radius);
        /// <summary>buttons.spot_for(key) (not finite = no such button).</summary>
        Vector3 SpotFor(string key);
        /// <summary>buttons.press(pid, tid, bid): "" when it went through, else why not ("sight", "range", ...).</summary>
        string Press(int pid, string tid, string bid);
        /// <summary>buttons.aim_at(pid, key) ("" = stop aiming): the press is checked against this aim.</summary>
        void AimAt(int pid, string key);
    }

    /// <summary>What the client knows (the client half of neighbor_siege.gd:1691-1729): each team's base / arm
    /// flags (null = that catapult is not found yet), the base's basis x (its turn), the props it sees, and me.</summary>
    public sealed class SgClientView
    {
        public int?[] BaseFlags = { null, null };
        public int?[] ArmFlags = { null, null };
        public Vector3[] BaseX = { Vector3.UnitX, Vector3.UnitX };
        public List<SgPiece> Entities = new List<SgPiece>();
        /// <summary>_cl_me() (null: no peer or no body).</summary>
        public SgPlayer? Me;
    }

    /// <summary>The scripts/bot_brain.gd calls the siege bots make (BotRules in the game; the golden data uses a
    /// recorded shim). Memory is the loose per-bot dictionary (bot_brain.gd:46 mem; keys "_sk", "job", "job_since",
    /// "shop_t", "press_t", "aim_shot", "aim_pt", "aim_wait", "catch&lt;eid&gt;", "_pr&lt;bit&gt;").</summary>
    public interface ISiegeBrain
    {
        GdDict<string, object?> Mem(int pid);
        List<SgPlayer> Driven(List<SgPlayer> bodies);
        /// <summary>{"m", "b"} toward `to`.</summary>
        (Vector2 M, int B) Steer(SgPlayer p, Vector3 to, double arrive);
        int Press(GdDict<string, object?> m, int bit, bool want);
        double Reaction(int pid);
        Vector3 AimError(int pid, double worst);
    }

    /// <summary>A bot's input for a tick: "m", "b" and the optional "a" (null = absent). Empty = {} (Empty true).</summary>
    public sealed class SgBotInput
    {
        public bool Empty;
        public Vector2 M;
        public int B;
        public Vector3? A;

        public static SgBotInput None => new SgBotInput { Empty = true };
    }
}
