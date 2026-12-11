using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Kart
{
    /// <summary>A kart as the rules see it (the Unity vehicle body): where it is, how it moves, which way it faces.</summary>
    public interface IKartBody
    {
        Vector3 Position { get; }
        Vector3 Velocity { get; set; }
        /// <summary>global_basis.z: the kart's back (-Z is forward).</summary>
        Vector3 BasisZ { get; }
    }

    /// <summary>The part of kart_drive.gd's handling state the race rules touch (new_state: boost_t, boost_pow,
    /// bog_t, drift / lvl / dir, gnd, top / base_top).</summary>
    public sealed class KartBoostState
    {
        public const double BoostPowDefault = 1.3;   // kart_drive.gd:39 BOOST_POW
        public double BoostT, BoostPow = BoostPowDefault, BogT, Dir, Top, BaseTop;
        public bool Drift, Gnd;
        public int Lvl;
        public KartBoostState(double top) { Top = top; BaseTop = top; }
    }

    /// <summary>One racer (kart_race.gd:752-761 _new_racer, the fields the rules read and write).</summary>
    public sealed class KartRacer
    {
        public int Pid;
        public string Name = "";
        public bool Cpu;
        public IKartBody? Kart;
        public int Laps, NextCp = 1, LastCp, Rank;
        public double S, Prog, FinT, LapT0, BestLap = -1.0;
        public bool Fin;
        public string Item = "";
        public double RollT, SpinT, JetT, ShieldT, SlickT, FinedT, Draft, PadCd, GasT = -1.0, BotGas;
        public int Spun, PiesHit, Drifts, Items, Respawns, Shortcuts;
        public List<double> LapTimes = new List<double>();
        public KartBoostState C = new KartBoostState(KartRace.BaseSpeed);
        /// <summary>The human's last kart input (raw stick, buttons) and when it came (kin_last / kin_t).</summary>
        public Vector2 KinRaw;
        public int KinB;
        public double KinT = -9.0;
        public bool Rocket;
    }

    /// <summary>What the race needs from the mode around it (the sounds, the announcements, the roster).</summary>
    public interface IKartRaceHost
    {
        void Announce(string text, bool big);
        /// <summary>kart_race.gd snd: a 3D one-shot heard by everyone.</summary>
        void Snd(string ev, Vector3 pos, double size, double pitch);
        /// <summary>snd_to: one player's 2D sound.</summary>
        void SndTo(int pid, string ev, double vol);
        /// <summary>snd_x: everyone but `skip` (who played it already).</summary>
        void SndX(string ev, Vector3 pos, double size, double pitch, int skip);
        void Fx(string kind, Vector3 pos, double size);
        void LogLine(string line);
        /// <summary>Net.is_bot: a --bot test client.</summary>
        bool IsBot(int pid);
        /// <summary>Net.players.has(pid): a person in the roster.</summary>
        bool InRoster(int pid);
        /// <summary>Net.lab ("" in a real game).</summary>
        string Lab { get; }
        /// <summary>game.players_by_peer.has(pid): a body in the game (labs count stand-in people by it).</summary>
        bool HasBody(int pid);
        /// <summary>Records.record_stats(game, mode): a cup race's records go in before the next race.</summary>
        void RecordStats();
    }

    /// <summary>
    /// P4-KART-06, CUL-DE-SAC CUP's race rules (scripts/modes/kart_race.gd, the rule parts): progress round the lap
    /// and the checkpoint gates (:1137-1163), laps, lap times and the finish (:1166-1201) with who wins the race,
    /// ranks (:1215-1224), the CPU rubber band (:1117-1132), stick-and-buttons to controls (:1326-1339), the snapshot
    /// flags (:1371-1385), boosts (:1433-1443), pads (:1447-1456), the slipstream (:1460-1480), soft bumps
    /// (:1486-1520), the grid start: rocket starts and floods (:1525-1572). Items, the cup and the results are the
    /// other partials. The engine side (karts, physics, sound) comes through <see cref="IKartRaceHost"/> and
    /// <see cref="IKartBody"/>.
    /// </summary>
    public partial class KartRace
    {
        public const int LapsDefault = 3;
        public const double BaseSpeed = 13.5, FinishWindow = 30.0;
        public const int DriftBtn = 1 | 16;
        public const double PadBoost = 1.0, PadPow = 1.38, DraftT = 1.6, Flood = 2.2;
        public static readonly double[] Rocket = { 0.15, 1.15 };

        public readonly IKartRaceHost H;
        public KartTrack T;
        public string TrackId = "";
        public long BoxSeed;
        public string Title = "CUL-DE-SAC CUP";
        public int Laps = LapsDefault;
        public List<KartRacer> Racers = new List<KartRacer>();
        public GdDict<int, KartRacer> ByPid = new GdDict<int, KartRacer>();
        public string State = "race";
        public double RaceT, GridT, FirstFinT = -1.0, Clock, TimeLeft = 330.0, StandT;
        public bool AnyFin, TimedOut, Practicing;
        public int WinnerPid;
        public List<KartRacer> FinOrder = new List<KartRacer>();
        /// <summary>mode.gd lab_m: the labs' counters (pads, drafts, bumps, spinouts, rockets...).</summary>
        public GdDict<string, object?> LabM = new GdDict<string, object?>();
        public GdDict<string, long> SndLog = new GdDict<string, long>();
        public GdDict<string, double> BumpCd = new GdDict<string, double>();
        /// <summary>mode.gd awarded: [peer, title, kind].</summary>
        public List<Award> Awarded = new List<Award>();
        public GdDict<int, double> PlayTime = new GdDict<int, double>();

        public KartRace(IKartRaceHost host, KartTrack track, string trackId = "")
        {
            throw new System.NotImplementedException();
        }

        public KartRacer Add(KartRacer r)
        {
            throw new System.NotImplementedException();
        }

        void Count(string k) => throw new System.NotImplementedException();

        static Vector3 KartPos(KartRacer r) => throw new System.NotImplementedException();

        /// <summary>:1773-1774 _ai: a CPU, or a bot in a seat.</summary>
        public bool Ai(KartRacer r) => throw new System.NotImplementedException();

        /// <summary>:1117-1132 _cpu_band: ahead of every human = ease off; behind every human = push.</summary>
        public double CpuBand(KartRacer r)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1135-1163 _progress: the arc length inside the window between the last and next checkpoint, and
        /// the next checkpoint's gate (within range, past its line).</summary>
        public void Progress(KartRacer r, Vector2 pos)
        {
            throw new System.NotImplementedException();
        }

        bool TrackLab() => throw new System.NotImplementedException();

        /// <summary>:1166-1201 _lap_done: lap time and best lap; the chime; the finish, the first CPU / human home.</summary>
        public void LapDone(KartRacer r)
        {
            throw new System.NotImplementedException();
        }

        public List<KartRacer> Humans() => throw new System.NotImplementedException();

        /// <summary>:1209-1213 _clear_effects: finished, out of the race's way.</summary>
        public static void ClearEffects(KartRacer r)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1216-1224 _rank: finished first (by time), then by progress.</summary>
        public void Rank()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1326-1339 _ctl_from: stick + buttons -&gt; kart controls. The circle-clamped stick is stretched back
        /// to the square (gas + full lock is both), a touch of stick curve; RT / LMB gas, LT brake.</summary>
        public static (double Steer, double Thr, bool Drift, bool DriftP) CtlFrom(Vector2 raw, int b, int pressed)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1371-1385 _flags: bits 1-3 drift (1 + tier), 16 drifting right, 32 boosting, 64 airborne, 128
        /// drafting, 256 grass (bit 0: a driver).</summary>
        public static int Flags(KartBoostState c, bool driven, bool drafting)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1433-1436 _give_boost: longest wins, strongest wins.</summary>
        public static void GiveBoost(KartRacer r, double t, double pw)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1439-1442 _boost: a boost with its sound.</summary>
        public void Boost(KartRacer r, double t, double size = 1.0, double pw = KartBoostState.BoostPowDefault)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1446-1456 _pads: drive over a boost pad for a shove (0.6 s between two).</summary>
        public void Pads(KartRacer r, Vector2 pos, double dt)
        {
            throw new System.NotImplementedException();
        }

        static Vector3 Flat(Vector3 v) => throw new System.NotImplementedException();

        /// <summary>:1460-1480 _draft: tucked in close behind another kart at speed charges a draft; DRAFT_T of it
        /// is a boost.</summary>
        public void Draft(KartRacer r, double dt)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1486-1520 _bumps: overlapping karts pushed apart, sharing the closing speed; a boosting kart (or
        /// the jetpack) is the heavier one; the bump sound at most every 0.4 s per pair.</summary>
        public void Bumps()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1525-1546 _grid_gas: when did you floor it? CPUs at their bot_gas; a human from the last input their
        /// client sent (a human with no recent input: the input the server read, `serverInput`).</summary>
        public void GridGas(KartRacer r, (Vector2 Raw, int B)? serverInput = null)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1549-1561 _start_boosts: at GO, a rocket start (gas pressed as the 1 showed, held) or a flooded engine.</summary>
        public void StartBoosts()
        {
            throw new System.NotImplementedException();
        }
    }
}
