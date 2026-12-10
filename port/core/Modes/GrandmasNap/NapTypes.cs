using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.GrandmasNap
{
    /// <summary>A player body as the rules see it (game.players_by_peer[pid]): position, velocity, flat aim, knocked
    /// seconds, mass, whether it stands on something (_grounded: a ray, engine side), its voice level, what it holds
    /// (<see cref="GrabPlayer"/> or <see cref="GrabCookie"/>, both 0 = nothing) and the name on the body.</summary>
    public sealed class NapBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public double Knocked;
        public double Mass = 1.0;
        public bool Grounded = true;
        public double Voice;
        /// <summary>The pid of the player it holds (0 = none).</summary>
        public int GrabPlayer;
        /// <summary>The eid of the cookie it holds (0 = none). Can name a cookie that is already gone.</summary>
        public int GrabCookie;
    }

    /// <summary>Who is in the round: everyone() (round_mode, peer ids in order), the bodies (players_by_peer, in
    /// insertion order: players() iterates them) and the roster names (Net.players[pid].name).</summary>
    public sealed class NapRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, NapBody> Bodies = new GdDict<int, NapBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>The part of an input (game.inputs[pid]) the rules touch: "b", "a" (null when absent) and the mode's
    /// own "gn" mark (game.gd:876-912: Grandma's input was already emptied; m and r are zero then).</summary>
    public sealed class NapInput
    {
        public int B;
        public Vector3? A;
        public bool Gn;
    }

    /// <summary>A noise Grandma heard (game.gd:1196 heard[]).</summary>
    public sealed record NapHeard(double T, Vector3 Pos, string Kind);

    /// <summary>One Grandma (game.gd:729-731 _it[pid]; the recliner "veh" stays engine side).</summary>
    public sealed class NapIt
    {
        public int Idx;
        public string St = "deep";
        public double T = NapRules.DeepSleep;
        public double Yaw;
        public Vector3 Seat;
        public double LookT;
        public double Cane;
        public double Scd;
        public bool Startled;
        public double Spin;
        public double SpinYaw;
        public string ResumeSt = "nap";
        public double ResumeT;
        public NapInput Raw = new NapInput();
        public int Prev;
        public int Pressed;
        public List<NapHeard> Heard = new List<NapHeard>();
        public int Pings;
    }

    /// <summary>A raider's per-round state (game.gd:570-573 _rsd; BedUntil -1 = never set).</summary>
    public sealed class NapRaider
    {
        public double Spot;
        public double Jar;
        public double Jcd;
        public double Air;
        public double Step = 0.3;
        public double Creak;
        public double Hide;
        public int Prev;
        public double BedUntil = -1.0;
        public double Talk;
        public double TalkPeak;
    }

    /// <summary>A loose or held cookie (an entity in game.entities): where it is, how many hands hold it ("grabbers"
    /// meta, engine side) and who touched it last ("last_toucher" meta).</summary>
    public sealed class NapCookie
    {
        public int Eid;
        public Vector3 Pos;
        public int Grabbers;
        public int LastToucher;
    }

    /// <summary>A noisy prop, a cat or a cookie as the props rules see it (game.entities): where, how fast, how upright
    /// (its basis y . UP), hands on it ("grabbers"), "last_toucher", and whether it is a cat or a cookie.</summary>
    public sealed class NapProp
    {
        public int Eid;
        public Vector3 Pos;
        public Vector3 Vel;
        public double Up = 1.0;
        public int Grabbers;
        public int LastToucher;
        public bool IsCat;
        public bool IsCookie;
    }

    /// <summary>A noisy prop's state (game.gd:208 _noisy[eid]).</summary>
    public sealed class NapNoisy
    {
        public bool Tipped;
        public double CrashT = -10.0;
    }

    /// <summary>A cat's state (game.gd:822 _cat_st[eid]; ThrownT null = never thrown).</summary>
    public sealed class NapCat
    {
        public bool Held;
        public bool Thrown;
        public double? ThrownT;
        public double HissT = -10.0;
        public double CreakT;
    }

    /// <summary>One NOISE row (game.gd:181-192): hear range, loud (can startle), ping text, sound event, size, pitch.</summary>
    public sealed record NapNoiseDef(double Hear, bool Loud, string Ping, string Event, double Size, double Pitch);

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum NapCallKind
    {
        /// <summary>respawn(p, Pos).</summary>
        Respawn,
        /// <summary>end_round(Winners).</summary>
        End,
        /// <summary>_sound(Text, Pos, F (size), F2 (pitch)).</summary>
        Sound,
        /// <summary>_send_to(Pid, Text (method), Args).</summary>
        Send,
        /// <summary>p.knock(F) on Pid (the rules already raised NapBody.Knocked).</summary>
        Knock,
        /// <summary>p.apply_central_impulse(Pos) on Pid.</summary>
        Impulse,
        /// <summary>p._release() on Pid (the rules already cleared the grab).</summary>
        Release,
        /// <summary>p._grab(cookie Eid) on Pid (straight into their hands).</summary>
        Grab,
        /// <summary>add_points(Pid, F).</summary>
        Points,
        /// <summary>round_mode credit_helper(Pid).</summary>
        Helper,
        /// <summary>spawn the cookie Eid at Pos (the eid came from the engine).</summary>
        Spawn,
        /// <summary>game.despawn(Eid).</summary>
        Despawn,
        /// <summary>game.fx(Text, Pos, F).</summary>
        Fx,
    }

    /// <summary>One engine call (see <see cref="NapCallKind"/>).</summary>
    public sealed record NapCall(NapCallKind Kind, int Pid, int Eid, Vector3 Pos, double F, double F2, string Text,
        object[]? Args, List<int>? Winners);

    /// <summary>The calls and the announcements (game.announce(text, big)) a rules call made, in order.</summary>
    public sealed class NapEvents
    {
        public List<NapCall> Calls = new List<NapCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>The mode's server state (game.gd:203-246, the vars these rules use; recliners, props, cats, bots and
    /// the client left out) plus the round_mode bits it reads (_its, phase, round_left, Net.lab), game.inputs and the
    /// cookie entities.</summary>
    public sealed class NapState
    {
        public List<int> Its = new List<int>();
        public string Phase = "play";
        public double RoundLeft;
        public string Lab = "";
        public GdDict<int, NapInput> Inputs = new GdDict<int, NapInput>();
        public GdDict<int, NapIt> It = new GdDict<int, NapIt>();
        public GdDict<int, NapRaider> Rs = new GdDict<int, NapRaider>();
        /// <summary>_cookies: loose cookie eids (oldest first).</summary>
        public List<int> Cookies = new List<int>();
        /// <summary>The cookie entities alive (game.entities).</summary>
        public GdDict<int, NapCookie> CookieEnts = new GdDict<int, NapCookie>();
        /// <summary>_slapped_by: victim pid -&gt; (slapper pid, time).</summary>
        public GdDict<int, (int By, double T)> SlappedBy = new GdDict<int, (int By, double T)>();
        public GdDict<int, double> Shoved = new GdDict<int, double>();
        public int Jar2 = -1;
        public int CookiesN;
        public int Target = 3;
        public bool Restless;
        public double Now;
        public int BedI;
        public GdDict<int, int> Delivered = new GdDict<int, int>();
        public GdDict<int, int> Catches = new GdDict<int, int>();
        public GdDict<int, double> HiddenS = new GdDict<int, double>();
        public GdDict<int, int> Busted = new GdDict<int, int>();
        public GdDict<int, int> Snitch = new GdDict<int, int>();
        public GdDict<int, int> Eaten = new GdDict<int, int>();
        public int TotCookies;
        public int TotBusts;
        /// <summary>This house's hallway silent path (procgen) and the kitchen's silent column.</summary>
        public List<int> PathRows = new List<int>(NapRules.PathRows);
        public int KitchenSafe = 1;
        /// <summary>The noisy props and cats (game.entities), the noisy props' state, the cats, their state, the last
        /// clatter per prop, and the awards these rules count.</summary>
        public GdDict<int, NapProp> Props = new GdDict<int, NapProp>();
        public GdDict<int, NapNoisy> Noisy = new GdDict<int, NapNoisy>();
        public List<int> Cats = new List<int>();
        public GdDict<int, NapCat> CatSt = new GdDict<int, NapCat>();
        public GdDict<int, double> JoltT = new GdDict<int, double>();
        public GdDict<int, int> Wrangler = new GdDict<int, int>();
        public GdDict<int, int> Clumsy = new GdDict<int, int>();
        /// <summary>_creaks: this house's creaky boards (creak_rects(PathRows, KitchenSafe)).</summary>
        public List<Rect2> Creaks = NapRules.CreakRects(NapRules.PathRows, 1);
        /// <summary>routes: this house's bot routes (route 0 follows this house's living room; procgen).</summary>
        public Vector3[][] Routes = NapRules.Routes;
        /// <summary>_bs: bot pid -&gt; bot brain (game.gd:199).</summary>
        public GdDict<int, NapBotBrain> Bs = new GdDict<int, NapBotBrain>();
    }

    /// <summary>A bot brain (game.gd:1529 raider: route, i, dir, last, stk_t, detour_t, detour, seen_t, lapse;
    /// game.gd:1672 Grandma: next, watch_t, watch_i). HasRoute / HasNext = which kind it is (a dict key in GDScript);
    /// the other fields hold the GDScript .get() defaults until set.</summary>
    public sealed class NapBotBrain
    {
        public bool HasRoute;
        public int Route = -1;
        public int I;
        public int Dir;
        public Vector3 Last;
        public double StkT;
        public double DetourT;
        public Vector3 Detour;
        public double SeenT = -1.0;
        public double Lapse;
        public bool HasNext;
        public double Next = -1.0;
        public double WatchT = -1.0;
        public int WatchI;
    }
}
