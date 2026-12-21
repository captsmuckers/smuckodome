// games/floor_is_lava/game.gd match rules (cards P4-FIL-09..12; exporter + stubs: P4-FIL-02).
//   LavaRules.cs        state, constants, the engine-call recorders (done), the lava machine                     (FIL-09)
//   LavaRules.Lurk.cs   touch, hot-foot, toast, lurkers (drag, splash, swap), dry spots, the lurker bot            (FIL-10)
//   LavaRules.Round.cs  round_tick's real path, floors, parkour sounds, perches, bounds, the end, results, unstuck (FIL-11)
//   LavaFurniture.cs    KINDS / RAFT / FURN tables, which piece where, the float / sink / burn maths, lava_amb_db    (FIL-12)
// The tower (fixtures, climbs, routes, holes, order, surge_k) is a built LavaBuild (FIL-04..07). Engine calls are
// LavaCalls in Log (the game's), EnLog (the critters'), each LavaPlayer.Log and each LavaBody.Log: the test drains them
// in that order, as tools/port_export/lava_rules.gd does. Global randf/randi go through G (GodotGlobalRandom).
// Not here: server_tick's wiring, the state message, the client (PC FIL-16/17), the labs, on_player_spawned.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>The Floor Is Lava match rules (game.gd 126-162, 244-300, 1468-2600, 4966-4982).</summary>
    public sealed partial class LavaRules
    {
        // ------------------------------------------------------------------ constants (game.gd 126-162)

        /// <summary>game.gd:126 where it starts (under the garage floor).</summary>
        public const double Lava0 = -1.6;
        /// <summary>game.gd:127 seconds before it moves.</summary>
        public const double Grace = 5.0;
        /// <summary>game.gd:128 m/s up to the garage's creep zone.</summary>
        public const double StartRise = 0.3;
        /// <summary>game.gd:129</summary>
        public const double OpenH = -0.15;
        /// <summary>game.gd:130</summary>
        public const double CreepZone = 1.0;
        /// <summary>game.gd:131</summary>
        public const double Creep = 0.2;
        /// <summary>game.gd:134</summary>
        public static readonly double[] Pauses = { 5.0, 5.0, 5.0, 5.0, 5.0, 5.0, 5.0 };
        /// <summary>game.gd:135</summary>
        public const double Surge0 = 0.4;
        /// <summary>game.gd:136</summary>
        public const double SurgeStep = 0.03;
        /// <summary>game.gd:143 m/s when nobody dry is still below the next floor.</summary>
        public const double Fast = 1.2;
        /// <summary>game.gd:144</summary>
        public const double RoofRise = 0.12;
        /// <summary>game.gd:145</summary>
        public const double LavaTop = LavaBuild.RoofY + 10.0;
        /// <summary>game.gd:146</summary>
        public const double RoundSecs = 360.0;
        /// <summary>game.gd:147</summary>
        public const double TouchT = 0.15;
        /// <summary>game.gd:148</summary>
        public const double Immune = 1.5;
        /// <summary>game.gd:149</summary>
        public const double Ramp = 0.4;
        /// <summary>game.gd:150</summary>
        public const double SinkK = 0.08;
        /// <summary>game.gd:151</summary>
        public const double Current = 0.3;
        /// <summary>game.gd:152</summary>
        public const int FurnLayer = 32;
        /// <summary>game.gd:153</summary>
        public const int LurkLayer = 16;
        /// <summary>game.gd:154</summary>
        public const double LurkDepth = 0.45;
        /// <summary>game.gd:155</summary>
        public const double LurkSpeed = 3.5;
        /// <summary>game.gd:156</summary>
        public const double DragF = 1500.0;
        /// <summary>game.gd:157</summary>
        public const double DragT = 4.0;
        /// <summary>game.gd:158</summary>
        public const double DragCd = 4.0;
        /// <summary>game.gd:159</summary>
        public const double SplashCd = 3.0;
        /// <summary>game.gd:160</summary>
        public const double SwapWindow = 3.0;
        /// <summary>game.gd:161 floaters whose top gets this high on their floor go.</summary>
        public const double Squeeze = LavaBuild.Topp - 0.1;
        /// <summary>game.gd:162 labs park people here.</summary>
        public static readonly Vector3 Bench = new Vector3(40.0f, 0.0f, 0.0f);

        // ------------------------------------------------------------------ state (game.gd 244-300, 2838)

        public readonly LavaBuild Tower;
        public readonly ModeScoring Scoring;
        public readonly GodotGlobalRandom G;
        /// <summary>Net.lab ("" in play; the lab branches are not ported here).</summary>
        public string Lab = "";
        /// <summary>Net.players.size() (_headcount takes the larger of this and players()).</summary>
        public int NetPlayers;
        public string Phase = "play";
        public int RoundN = 1;
        public double RoundTime = RoundSecs;
        public double LavaY = Lava0;
        public double Speed = 1.0;
        public double Clock;                                    // _clock
        public readonly List<int> Lk = new List<int> { 0, 0, 0, 0, 0, 0, 0 };
        public double Pause;                                    // _pause
        public readonly GdDict<int, bool> FurnDone = new GdDict<int, bool>();
        public readonly List<LavaPiece> Pieces = new List<LavaPiece>();
        public readonly GdDict<int, bool> Fire = new GdDict<int, bool>();
        public readonly GdDict<int, bool> Toast = new GdDict<int, bool>();
        public readonly GdDict<int, double> Touch = new GdDict<int, double>();
        public readonly GdDict<int, double> ImmuneT = new GdDict<int, double>();   // _immune
        public readonly List<int> FellNow = new List<int>();
        public readonly GdDict<int, double> FellY = new GdDict<int, double>();
        public readonly GdDict<int, (int By, double T)> LastShove = new GdDict<int, (int By, double T)>();
        public readonly GdDict<int, (int By, double T)> LastHit = new GdDict<int, (int By, double T)>();
        public readonly GdDict<int, bool> SwapUsed = new GdDict<int, bool>();
        /// <summary>_drag: pid -> {"t", "cd"}.</summary>
        public readonly GdDict<int, double[]> Drag = new GdDict<int, double[]>();
        public readonly GdDict<int, double> SplashCdT = new GdDict<int, double>();   // _splash_cd
        public readonly GdDict<int, int> LprevB = new GdDict<int, int>();
        public readonly GdDict<int, Vector3> LastPerch = new GdDict<int, Vector3>();
        public readonly GdDict<int, long> Swaps = new GdDict<int, long>();
        public readonly GdDict<int, long> LurkerToasts = new GdDict<int, long>();
        public readonly GdDict<int, long> Splashes = new GdDict<int, long>();
        public readonly GdDict<int, long> SplashHits = new GdDict<int, long>();
        public readonly GdDict<int, int> Best = new GdDict<int, int>();
        public readonly GdDict<int, double> BestT = new GdDict<int, double>();
        public readonly GdDict<int, int> RecHi = new GdDict<int, int>();
        public readonly GdDict<int, double> RecRoof = new GdDict<int, double>();
        public readonly GdDict<int, long> Firsts = new GdDict<int, long>();
        public readonly GdDict<int, int> FirstOn = new GdDict<int, int>();
        public readonly GdDict<int, long> Hotfoots = new GdDict<int, long>();
        public readonly GdDict<int, long> FirstIn = new GdDict<int, long>();
        public readonly GdDict<int, long> PushedIn = new GdDict<int, long>();
        public double RoundLen = -1.0;
        public int ToastsTotal;
        public int WallBad;
        public readonly GdDict<int, double> OpenT = new GdDict<int, double>();
        public int PeakPieces;
        public readonly GdDict<int, List<double>> Arr = new GdDict<int, List<double>>();
        public readonly GdDict<int, int> ToastOn = new GdDict<int, int>();
        public bool Rising;
        /// <summary>_pk_snd: pid -> {"air", "vy", "m", "clb", "ct"}.</summary>
        public readonly GdDict<int, LavaPkSnd> PkSnd = new GdDict<int, LavaPkSnd>();
        public readonly GdDict<int, bool> LabSafe = new GdDict<int, bool>();
        /// <summary>The client state the prompt reads (_cl: "o" lurkers, "sw" swaps used, "f" on fire).</summary>
        public readonly List<int> ClO = new List<int>(), ClSw = new List<int>(), ClF = new List<int>();
        /// <summary>_send_t (the 10 Hz state timer; _send_state sets it to 0.1).</summary>
        public double SendT;

        // ------------------------------------------------------------------ the engine side as recorded calls (done)

        public readonly GdDict<int, LavaPlayer> PlayersByPeer = new GdDict<int, LavaPlayer>();
        public readonly Dictionary<int, LavaInput> Inputs = new Dictionary<int, LavaInput>();
        /// <summary>Every body game.spawn made, in order (despawn marks it Dead).</summary>
        public readonly List<LavaBody> Made = new List<LavaBody>();
        public int NextEid = 5000;
        /// <summary>game's calls, then EnLog (enemies.gd), then each player's, then each body's.</summary>
        public readonly List<LavaCall> Log = new List<LavaCall>();
        public readonly List<LavaCall> EnLog = new List<LavaCall>();
        /// <summary>Forces are recorded only while this is set (the exporter's snapshot ticks).</summary>
        public bool LogForces = true;
        /// <summary>round_mode end_round's winners once it was called (Phase becomes "post").</summary>
        public List<int>? Ended;

        public readonly IRosterView Roster;

        /// <param name="scoring">the mode's own (the awards go on its results card); null = a new one (tests).</param>
        public LavaRules(LavaBuild tower, IRosterView roster, GodotGlobalRandom g, ModeScoring? scoring = null)
        {
            Tower = tower;
            Roster = roster;
            Scoring = scoring ?? new ModeScoring(roster);
            G = g;
        }

        /// <summary>mode.gd:290-295 players(): every body, in players_by_peer order.</summary>
        public List<LavaPlayer> Players() => PlayersByPeer.Values();

        /// <summary>mode.gd:283-287 pname_of.</summary>
        public string PNameOf(int pid) => Roster.NameOf(pid);

        public void Sfx(string kind, Vector3 pos, double vol = 1.0, double pitch = 1.0) => Log.Add(new LavaCall("sfx", kind, pos, vol, pitch));
        public void Fx(string kind, Vector3 pos, double s = 1.0) => Log.Add(new LavaCall("fx", kind, pos, s));
        public void Announce(string text, bool big = false) => Log.Add(new LavaCall("say", text, big));

        public void Despawn(int eid)
        {
            Log.Add(new LavaCall("despawn", eid));
            foreach (var o in Made)
                if (o.Eid == eid)
                    o.Dead = true;
        }

        /// <summary>game.spawn("prop", at, d): a new body (yaw = the Transform3D's euler y, null for a position).</summary>
        public LavaBody Spawn(string name, Vector3 pos, double mass, Vector3 vel, double? yaw = null, Vector3? bx = null, Vector3? bz = null)
        {
            var o = new LavaBody { Eid = NextEid++, Pos = pos, Mass = mass, LinearVelocity = vel, LastV = vel };
            if (bx.HasValue) o.BX = bx.Value;
            if (bz.HasValue) o.BZ = bz.Value;
            Made.Add(o);
            Log.Add(new LavaCall("spawn", o.Eid, name, pos, yaw, vel));
            return o;
        }

        /// <summary>mode.gd:207-215 respawn (where given): the body to `where`, still.</summary>
        public void ModeRespawn(LavaPlayer p, Vector3 where)
        {
            p.Pos = where;
            p.LinearVelocity = Vector3.Zero;
            p.AngularVelocity = Vector3.Zero;
            p.LastV = Vector3.Zero;
            Log.Add(new LavaCall("respawn", p.PeerId, where));
        }

        /// <summary>round_mode end_round.</summary>
        public void EndRound(List<int> winners)
        {
            Log.Add(new LavaCall("end", new List<int>(winners)));
            Ended = new List<int>(winners);
            Phase = "post";
        }

        /// <summary>_send_state (the message itself is PC FIL-17).</summary>
        public void SendState()
        {
            SendT = 0.1;
            Log.Add(new LavaCall("state"));
        }

        /// <summary>_apply_lids (the colliders are PC FIL-16).</summary>
        public void ApplyLids() => Log.Add(new LavaCall("lids", new List<int>(Lk)));

        /// <summary>enemies.floor_opened(f) (FIL-19b).</summary>
        public void EnFloorOpened(int f) => EnLog.Add(new LavaCall("en_open", f));

        public void PkOff(LavaPlayer p) => p.Log.Add(new LavaCall("pk_off", p.PeerId));
        public void Release(LavaPlayer p) => p.Log.Add(new LavaCall("release", p.PeerId));
        public void Impulse(LavaPlayer p, Vector3 v) => p.Log.Add(new LavaCall("imp", p.PeerId, v));
        public void Force(LavaBody e, Vector3 f, Vector3 r) { if (LogForces) e.Log.Add(new LavaCall("force", e.Eid, f, r)); }
        public void CentralForce(LavaBody e, Vector3 f) { if (LogForces) e.Log.Add(new LavaCall("cforce", e.Eid, f)); }
        public void TorqueImpulse(LavaBody e, Vector3 v) => e.Log.Add(new LavaCall("torque", e.Eid, v));
        public void Shatter(LavaBody e) { e.Dead = true; e.Log.Add(new LavaCall("shatter", e.Eid)); }

        // ------------------------------------------------------------------ FIL-09: the lava machine

        /// <summary>game.gd:1468-1469 _headcount</summary>
        public int Headcount() => Math.Max(Players().Count, NetPlayers);

        /// <summary>game.gd:1472-1479 _tier</summary>
        public static int Tier(int n)
        {
            if (n <= 3)
                return 0;
            if (n <= 7)
                return 1;
            if (n <= 11)
                return 2;
            return 3;
        }

        /// <summary>game.gd:1482-1495 round_spawn (the lava_shot branches are labs: not ported).</summary>
        public Vector3 RoundSpawn(int pid, int i)
        {
            int row = i / 8;
            int col = i % 8;
            return new Vector3((float)(-7.0 + col * 1.6 + row * 0.8), 1.0f, (float)(4.2 + row * 0.9));
        }

        /// <summary>game.gd:1506-1507 _match_decided: one climb is the match.</summary>
        public bool MatchDecided() => true;

        /// <summary>game.gd:1510-1513 respawn: mode.gd's, then the parkour off (ModeRespawn + PkOff).</summary>
        public void Respawn(LavaPlayer p, Vector3 where)
        {
            ModeRespawn(p, where);
            PkOff(p);
        }

        /// <summary>game.gd:1516-1577 setup_round, the play path (no lab: the bots and lab set-ups are not ported):
        /// everything cleared, the lids shut, players reset, speed by head count, floor 0's furniture, the state sent.
        /// enemies.reset is FIL-19b's.</summary>
        public void SetupRound(int n)
        {
            ClearPieces();
            Fire.Clear();
            Toast.Clear();
            Touch.Clear();
            ImmuneT.Clear();
            // (_said: no field)
            LastShove.Clear();
            Best.Clear();
            BestT.Clear();
            FirstOn.Clear();
            Clock = 0.0;
            Pause = 0.0;
            Rising = false;
            PkSnd.Clear();
            LavaY = Lava0;
            for (int k = 0; k < LavaBuild.NF; k++)
                Lk[k] = 0;
            ApplyLids();
            FurnDone.Clear();
            LastHit.Clear();
            SwapUsed.Clear();
            Drag.Clear();
            SplashCdT.Clear();
            LastPerch.Clear();
            BotPlan.Clear();
            foreach (var p in Players())
                ResetPlayer(p);
            int hc = Headcount();
            Speed = hc <= 4 ? 1.0 : (hc <= 8 ? 1.04 : (hc <= 12 ? 1.08 : 1.12));
            SpawnFloor(0);
            SendState();
        }

        /// <summary>game.gd:1580-1585 _reset_player</summary>
        public void ResetPlayer(LavaPlayer p)
        {
            if (p.CollisionLayer == LurkLayer)
                Unlurk(p);
            p.Eliminated = false;
            p.GravityScale = 1.0;
            p.Parkour = Lab != "lava_moves";
        }

        /// <summary>game.gd:1703-1715 lava_rate: how fast the lava rises at y (below = someone dry is still under the next floor).</summary>
        public double LavaRate(double y, bool below)
        {
            if (y >= LavaBuild.NF * LavaBuild.FH + OpenH)
                return RoofRise * Speed;
            int n = NextOpen(y);
            if (y >= n * LavaBuild.FH + OpenH - CreepZone)
                return Creep * Speed;
            if (n == 0)
                return StartRise;
            double r = SurgeOf(n - 1) * Speed;
            if (!below)
                r = Math.Max(r, Fast);
            return r;
        }

        /// <summary>game.gd:1718-1721 surge_of</summary>
        public double SurgeOf(int k)
        {
            if (k >= 0 && k < Tower.SurgeK.Count && Tower.SurgeK[k] > 0.0)
                return Tower.SurgeK[k];
            return Surge0 + SurgeStep * k;
        }

        /// <summary>game.gd:1735-1736 deadline</summary>
        public double Deadline(int k, double h) => Pauses[k] + (h - OpenH) / SurgeOf(k);

        /// <summary>game.gd:1740-1741 next_open</summary>
        public static int NextOpen(double y) => Math.Clamp((int)Math.Floor((y - OpenH) / LavaBuild.FH) + 1, 0, LavaBuild.NF);

        /// <summary>game.gd:1744-1767 _lava_tick</summary>
        public void LavaTick(double dt)
        {
            if (Clock < Grace)
            {
                LavaY = Lava0;
                Rising = false;
                return;
            }
            int n = NextOpen(LavaY);
            bool below = false;
            foreach (var p in Players())
            {
                if (!Toast.Has(p.PeerId) && p.Pos.Y - 0.85 < n * LavaBuild.FH - 0.3)
                {
                    below = true;
                    break;
                }
            }
            if (Pause > 0.0)
            {
                Pause -= dt;
                if (below)
                {
                    Rising = false;
                    return;
                }
                Pause = 0.0;
            }
            if (!Rising && LavaY < LavaTop)
                Surge();
            Rising = true;
            LavaY = Math.Min(LavaTop, LavaY + LavaRate(LavaY, below) * dt);
            // hatches open when the lava gets OPEN_H deep on their floor
            for (int f = 0; f < LavaBuild.NF; f++)
                if (Lk[f] == 0 && LavaY >= f * LavaBuild.FH + OpenH)
                    Open(f);
        }

        /// <summary>game.gd:1772-1774 _surge: the fil_surge sound.</summary>
        public void Surge()
        {
            int k = Math.Clamp(LavaBuild.FloorOf(LavaY + 0.5), 0, LavaBuild.NF);
            Sfx("fil_surge", new Vector3(0f, (float)(Math.Max(LavaY, LavaBuild.B(k)) + 0.3), 0f), 2.0);
        }

        /// <summary>game.gd:1778-1788 _open: floor f's hatches open.</summary>
        public void Open(int f)
        {
            Lk[f] = 1;
            OpenT[f] = Clock;
            Pause = Pauses[f];
            ApplyLids();
            SpawnFloor(f + 1);
            EnFloorOpened(f);
            foreach (var h in Tower.Holes[f])
                Fx("poof", new Vector3((float)h[0], (float)(f * LavaBuild.FH + LavaBuild.Clear - 0.3), (float)h[1]), 0.8);
            SendState();
        }
    }

    /// <summary>game.gd _pk_snd[pid]: {"air", "vy", "m", "clb", "ct"}.</summary>
    public sealed class LavaPkSnd
    {
        public bool Air;
        public double Vy;
        public int M;
        public bool Clb;
        public double Ct;
    }
}
