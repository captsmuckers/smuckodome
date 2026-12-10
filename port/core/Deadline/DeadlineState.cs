using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>game.gd:175 <c>enum { UP, DOWN, BENCH, OUT, HIRE }</c>: a player's state (s.st).</summary>
    public enum DlSt
    {
        Up = 0, Down = 1, Bench = 2, Out = 3, Hire = 4,
    }

    /// <summary>A carried weapon, game.gd:_weapon 466: {"w": name, "ammo": mag, "res": reserve, "up": a COPY}.
    /// Mutated in place like the Dictionary was; <see cref="Duplicate"/> is GDScript's <c>w.duplicate()</c>.</summary>
    public sealed class DlWeapon
    {
        public string W = "P9 PISTOL";
        public int Ammo;
        public int Res;
        public bool Up;

        public DlWeapon Duplicate() => new DlWeapon { W = W, Ammo = Ammo, Res = Res, Up = Up };
    }

    /// <summary>
    /// SERVER: one player's state, game.gd:_pstate 451-461 (pl[pid]). The keys _pstate sets are plain fields with its
    /// values. Keys set later and read with <c>s.get(key, d)</c> are plain fields holding that default d (every
    /// read site uses the same default). Keys whose presence matters (<c>s.has</c> / <c>s.erase</c>, or read with
    /// two different defaults) are nullable: null = the key is missing.
    /// </summary>
    public sealed class DlPlayer
    {
        /// <summary>"$": money.</summary>
        public long Money = DeadlineTables.StartMoney;
        public int Hp = DeadlineTables.Hits;
        public int Max = DeadlineTables.Hits;
        public DlSt St = DlSt.Up;
        public double Bleed;
        public double HitT = 99.0;
        public List<DlWeapon> Slots = new List<DlWeapon>();
        public int Cur;
        public List<string> Perks = new List<string>();
        public double Cd;
        public int Prev;
        public double Rev;
        public int RevBy;
        public double BoardT;
        public int BoardCash;
        public int Kills;
        public int Downs;
        public int Revives;
        public int Spins;
        public int Blame;
        public string Name = "";
        public long Earn;
        public int SelfRev = 3;
        public int Rounds;
        public int Nades = DeadlineTables.NadeStart;
        public bool Ads;

        // ---- set later (s.get defaults)
        /// <summary>"ads_k": the blend into the sights 0..1. Read with default 0.0 (game.gd:1292) and with
        /// <c>1.0 if ads else 0.0</c> elsewhere: null = missing.</summary>
        public double? AdsK;
        public double Bloom;
        /// <summary>"bt": the last shot time (bloom hold).</summary>
        public double Bt = -9.0;
        public int Chipped;
        public int Copies;
        public int DownShots;
        public double DownT;
        public int Fired;
        public int FreeSpin;
        public int GrabbedBy;
        public double Hb;
        public double Heat;
        public double HeatLock;
        public double HeatAt;
        public double NadeCd;
        public double Nosprint;
        public double Raise;
        public double RefT = -9.0;
        public int Reloads;
        public double RevHeld;
        public double Rl;
        public double RlIn;
        public bool RlInDone = true;
        public double RlMax;
        public bool Sprint;
        public double StinkT = -9.0;
        public int Swaps;
        public int Thrown;
        public int Traps;
        /// <summary>"up_cur": read as <c>s.get("up_cur", s.cur)</c>: null = missing.</summary>
        public int? UpCur;
        /// <summary>"pa_t": read with -9.0 (game.gd:2751, 6846) and 0.0 (lab 8418).</summary>
        public double PaT = -9.0;
        public double SpeakT = -9.0;
        public int RodeAt;
        /// <summary>"workaholic": still standing at midnight / the last one down in an overtime wipe (game.gd:903, 1149).</summary>
        public bool Workaholic;
        /// <summary>"power": this player threw the breaker (game.gd:3695).</summary>
        public bool Power;
        /// <summary>"best": the highest round this player was alive in (game.gd:724).</summary>
        public int Best;
        public int BoardW;
        public double BoardAt;
        /// <summary>"loaner": the last-stand P9 while down (game.gd:3821; s.has / s.erase): null = none.</summary>
        public DlWeapon? Loaner;
        /// <summary>"buf": the input buffer (scripts/feel/weapon_feel.gd buf_*; Feel.WeaponFeel.BufPress).</summary>
        public Dictionary<string, double> Buf = new Dictionary<string, double>();
    }

    /// <summary>game.gd:216 <c>box</c>: the Black Budget crate.</summary>
    public sealed class DlBox
    {
        public int Spot;
        public string State = "idle";
        public double T;
        public int Owner;
        public string Item = "";
        public int Uses;
        public int Limit = 8;
        /// <summary>"paid": only on a BUDGET SURPLUS box (game.gd:2492); null on the real one.</summary>
        public int? Paid;
    }

    /// <summary>game.gd:218 <c>copier</c>: THE AUGMENTOR.</summary>
    public sealed class DlCopier
    {
        public string State = "idle";
        public double T;
        public int Owner;
        /// <summary>"w": the weapon in the tray ({} = none: null).</summary>
        public DlWeapon? W;
        public int Slaps;
        /// <summary>"will_jam" / "jam_at": set when a copy starts (game.gd:2553); null before the first one.</summary>
        public bool? WillJam;
        public double? JamAt;
    }

    /// <summary>game.gd:219 one trap: {"state", "t", "by"}.</summary>
    public sealed class DlTrap
    {
        public string State = "ready";
        public double T;
        public int By;
    }

    /// <summary>game.gd:220 one power-up on the floor: {"k": index into DROPS, "pos": Vector2, "t": life}.</summary>
    public sealed class DlDrop
    {
        public int K;
        public Vector2 Pos;
        public double T;
    }

    /// <summary>game.gd:246 the Easter egg.</summary>
    public sealed class DlEgg
    {
        public int Cards;
        public int Dropped;
        public bool Safe;
        public double Upload;
        public bool Done;
        public bool[] Radios = { false, false, false };
        public double Dance;
    }

    /// <summary>game.gd:394-401 one coworker entry (window / vent / stairs): {"kind", "room", "pos"} (+ "w" for a window).</summary>
    public sealed class DlEntry
    {
        public string Kind = "window";
        public int Room;
        public Vector2 Pos;
        /// <summary>The window index for kind "window" (-1 otherwise).</summary>
        public int Win = -1;
    }

    /// <summary>
    /// SERVER state of the mode, game.gd:178-246 (the vars; nodes, the crowd node, the overlay and labs left out).
    /// Defaults as written there. The level arrays (boards, door_paid, room_open) are sized in build_static (264-294);
    /// <see cref="Reset"/> does that part.
    /// </summary>
    public sealed class DeadlineState
    {
        /// <summary>per window: boards left (0..5).</summary>
        public List<int> Boards = new List<int>();
        /// <summary>per door: $ paid so far, -1 = open.</summary>
        public List<int> DoorPaid = new List<int>();
        /// <summary>per room.</summary>
        public List<bool> RoomOpen = new List<bool>();
        /// <summary>pl: pid -&gt; player state (iterated: GdDict).</summary>
        public GdDict<int, DlPlayer> Pl = new GdDict<int, DlPlayer>();
        /// <summary>break, wave, elevator, wait, over.</summary>
        public string Stage = "break";
        public double StageT = DeadlineTables.FirstBreak;
        public int RoundNo;
        /// <summary>last round of the shift (5 PM after it).</summary>
        public int ShiftEnd = 8;
        /// <summary>coworkers still to spawn this round.</summary>
        public int Queue;
        public int RoundTotal;
        public int SpawnedRound;
        public double SpawnT;
        /// <summary>how long only one coworker has been left.</summary>
        public double LastT;
        public bool LaidOff;
        public double Now;
        public double StT;
        public List<DlEntry> Entries = new List<DlEntry>();
        public int ShotN;
        /// <summary>stats: {"shots", "kills", "downs"}.</summary>
        public int StatShots;
        public int StatKills;
        public int StatDowns;
        /// <summary>stats.ceo (game.gd:4291): PATIENT ZEROs killed; the key exists from the first one.</summary>
        public int StatCeo;
        /// <summary>stats.perks (labs: perks bought).</summary>
        public int StatPerks;
        /// <summary>stats.boards (game.gd:3307): boards put back on windows.</summary>
        public int StatBoards;
        public bool Power;
        /// <summary>_junk: supply-cabinet slots [junk index, entity id].</summary>
        public List<(int Junk, int Eid)> Junk = new List<(int, int)>();
        public double JunkT;
        /// <summary>The shift's seed (-1 on a client until the seed message).</summary>
        public long LevelSeed = -1;
        public bool PerkShuffle;
        /// <summary>the perk name at each Floor.PERKS position.</summary>
        public List<string> Perks = new List<string>();
        public int PerkTries;
        public DlBox Box = new DlBox();
        /// <summary>BUDGET SURPLUS: spot -&gt; an extra box at every other box spot.</summary>
        public GdDict<int, DlBox> Sale = new GdDict<int, DlBox>();
        public DlCopier Copier = new DlCopier();
        public DlTrap[] Traps = { new DlTrap(), new DlTrap(), new DlTrap() };
        public List<DlDrop> Drops = new List<DlDrop>();
        public double DropT = -99.0;
        public double DoubleT;
        public double PinkT;
        public double SurplusT;
        public int DropsRound;
        public bool FireDrill;
        /// <summary>_seen_kinds: coworker kinds announced so far.</summary>
        public GdDict<int, bool> SeenKinds = new GdDict<int, bool>();
        /// <summary>where the last coworker fell (the FIRE DRILL's SUPPLY ORDER).</summary>
        public Vector2 LastKill = new Vector2(9999f, 9999f);
        public double ElevatorT;
        /// <summary>elevators so far (0 = the 5 PM one is next).</summary>
        public int Rides;
        public int CeoId;
        /// <summary>_ceo_props: [entity id, despawn time].</summary>
        public List<(int Eid, double Until)> CeoProps = new List<(int, double)>();
        /// <summary>hits through a window (labs).</summary>
        public int Swipes;
        public bool LunchPaid;
        /// <summary>rode: pid -&gt; clock text of their ride.</summary>
        public GdDict<int, string> Rode = new GdDict<int, string>();
        /// <summary>who was standing at 5 PM and stayed.</summary>
        public List<int> OtCrew = new List<int>();
        /// <summary>last player to go down (WORKAHOLIC in an overtime wipe).</summary>
        public int LastDown;
        public int WorkaholicBot;
        public DlEgg Egg = new DlEgg();
        /// <summary>filler bots (game.gd:590).</summary>
        public List<int> Fillers = new List<int>();
        /// <summary>_marks_out (game.gd:4223): pid -&gt; the best hitmarker kind this tick (MARK_RANK order).</summary>
        public GdDict<int, int> MarksOut = new GdDict<int, int>();
        /// <summary>hit_marks (game.gd:4224, labs).</summary>
        public int HitMarks;
        /// <summary>wet (game.gd:2830): the DECON SHOWERS trap soaked the floor.</summary>
        public bool Wet;
        /// <summary>snd_log (labs): event -&gt; how many times the server sent it (game.gd:4363).</summary>
        public GdDict<string, int> SndLog = new GdDict<string, int>();

        /// <summary>The build_static part (game.gd:271-277): every window fully boarded, every door unpaid, only the
        /// Cubicle Farm open.</summary>
        public void Reset(int windows, int doors, int rooms, int boardsEach, int farm)
        {
            Boards = new List<int>(windows);
            for (int i = 0; i < windows; i++)
                Boards.Add(boardsEach);
            DoorPaid = new List<int>(doors);
            for (int i = 0; i < doors; i++)
                DoorPaid.Add(0);
            RoomOpen = new List<bool>(rooms);
            for (int i = 0; i < rooms; i++)
                RoomOpen.Add(i == farm);
        }
    }
}
